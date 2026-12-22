/*
 * Copyright (c) 2026, Sjofn LLC.
 * All rights reserved.
 *
 * - Redistribution and use in source and binary forms, with or without
 *   modification, are permitted provided that the following conditions are met:
 *
 * - Redistributions of source code must retain the above copyright notice, this
 *   list of conditions and the following disclaimer.
 * - Neither the name of the openmetaverse.co nor the names
 *   of its contributors may be used to endorse or promote products derived from
 *   this software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
 * AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
 * IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE
 * LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
 * CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
 * SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
 * CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
 * POSSIBILITY OF SUCH DAMAGE.
 */

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;

namespace LibreMetaverse
{
    /// <summary>
    /// Broad categories for caps request rate limiting.
    /// Each category maps to an independently tuned token bucket.
    /// Add new categories here as new subsystems are integrated.
    /// </summary>
    /// <remarks>
    /// Default limits are derived from the Second Life viewer's HTTP policy classes
    /// (llappcorehttp.cpp) and observed server-side throttle behaviour:
    /// <list type="bullet">
    ///   <item>AP_MATERIALS  – concurrency 2 default, max 8; PUT throttle 1 s</item>
    ///   <item>AP_AGENT      – concurrency 2 default, max 32 (name/profile requests)</item>
    ///   <item>AP_INVENTORY  – concurrency 4 default, hard max 4</item>
    ///   <item>AP_UPLOADS    – concurrency 2 default, max 8</item>
    ///   <item>AP_TEXTURE    – concurrency 8 default, max 12</item>
    ///   <item>AP_MESH1/2    – concurrency 8–32</item>
    /// </list>
    /// </remarks>
    public enum CapsCategory
    {
        /// <summary>General or uncategorized caps endpoints</summary>
        Default,
        /// <summary>RenderMaterials endpoint — AP_MATERIALS in the SL viewer (concurrency 2, max 8)</summary>
        RenderMaterials,
        /// <summary>Asset download endpoints: GetTexture, ViewerAsset, GetMesh, GetMesh2</summary>
        AssetFetch,
        /// <summary>Asset upload endpoints: NewFileAgentInventory, UploadBakedTexture</summary>
        AssetUpload,
        /// <summary>Inventory fetch endpoints: FetchInventory2, FetchInventoryDescendents2, InventoryAPIv3, etc.</summary>
        Inventory,
        /// <summary>EventQueueGet long-poll endpoint — already time-gated by the EQ client itself</summary>
        EventQueue,
        /// <summary>
        /// Avatar name and profile lookups: GetDisplayNames, AvatarPickerSearch, AgentProfile.
        /// Maps to AP_AGENT in the SL viewer (concurrency 2 default, max 32).
        /// </summary>
        DisplayName,
        /// <summary>
        /// WebRTC voice provisioning/signaling: ProvisionVoiceAccountRequest, VoiceSignalingRequest,
        /// ParcelVoiceInfoRequest. Isolated from Default so an unrelated caps storm elsewhere
        /// (e.g. inventory fetch retries) can't starve voice's own low-volume traffic out of its
        /// token bucket — observed live as voice's single provisioning POST queuing indefinitely
        /// behind a flood of hundreds of Default-category requests with no bound on how long it
        /// would wait its turn.
        /// </summary>
        Voice,
        /// <summary>
        /// Time-sensitive work that should not wait behind bulk traffic: <c>UpdateAvatarAppearance</c>, which the
        /// Second Life viewer sends on its own agent policy class (llagent.cpp, AP_AGENT) rather than behind uploads,
        /// and any <see cref="Default"/>, <see cref="Inventory"/> or <see cref="AssetUpload"/> request made inside a
        /// <see cref="CapsRateLimiter.PriorityScope"/>, such as an outfit change or the inventory work of login and logout.
        /// </summary>
        Priority,
    }

    /// <summary>
    /// Token bucket configuration for one caps rate limit category.
    /// </summary>
    public sealed class CapsRateLimiterOptions
    {
        /// <summary>Maximum burst size; the bucket starts full at this value</summary>
        public int TokenLimit { get; set; }
        /// <summary>Tokens added per <see cref="ReplenishmentPeriod"/></summary>
        public int TokensPerPeriod { get; set; }
        /// <summary>How often tokens are replenished</summary>
        public TimeSpan ReplenishmentPeriod { get; set; }
        /// <summary>
        /// Maximum requests that may queue waiting for tokens.
        /// Requests beyond this limit are issued a non-acquired lease immediately.
        /// </summary>
        public int QueueLimit { get; set; }
        /// <summary>
        /// When greater than 0, the category is limited by concurrency (requests in flight at once) instead of by a
        /// token bucket, and <see cref="TokenLimit"/>, <see cref="TokensPerPeriod"/> and
        /// <see cref="ReplenishmentPeriod"/> are not used. Used by the <see cref="CapsCategory.EventQueue"/>
        /// long-poll lane, as the Second Life viewer's AP_LONG_POLL policy class is.
        /// </summary>
        public int ConcurrencyLimit { get; set; }
    }

    /// <summary>
    /// A snapshot of one <see cref="CapsCategory"/> lane: how many requests are queued and how many permits are free
    /// now, and the requests it saw in the last <see cref="CapsRateLimiter.StatsWindow"/>, by capability name.
    /// </summary>
    public sealed class CapsLaneStats
    {
        /// <summary>The lane these numbers describe</summary>
        public CapsCategory Lane { get; internal set; }
        /// <summary>Requests waiting for a permit in this lane now</summary>
        public long Queued { get; internal set; }
        /// <summary>Permits (tokens, or concurrency slots) free in this lane now</summary>
        public long Available { get; internal set; }
        /// <summary>Requests this lane saw in the last <see cref="CapsRateLimiter.StatsWindow"/></summary>
        public int WindowRequests { get; internal set; }
        /// <summary>Requests in the last <see cref="CapsRateLimiter.StatsWindow"/> that found this lane's queue full</summary>
        public int WindowQueueFull { get; internal set; }
        /// <summary>Requests this lane has seen since the limiter was created</summary>
        public long TotalRequests { get; internal set; }
        /// <summary>Requests that found this lane's queue full since the limiter was created</summary>
        public long TotalQueueFull { get; internal set; }
        /// <summary>The capability names seen most often in the last <see cref="CapsRateLimiter.StatsWindow"/>, most frequent first</summary>
        public IReadOnlyList<KeyValuePair<string, int>> TopCaps { get; internal set; } = Array.Empty<KeyValuePair<string, int>>();

        /// <summary>One line naming the lane, its queue, and its recent requests by capability.</summary>
        public override string ToString()
        {
            var top = TopCaps.Count == 0 ? "-" : string.Join(", ", TopCaps.Select(kv => $"{kv.Key} {kv.Value}"));
            return $"{Lane}: {Queued} queued, {Available} free; last {CapsRateLimiter.StatsWindow.TotalSeconds:0} s " +
                   $"{WindowRequests} req ({top}), {WindowQueueFull} over the queue";
        }
    }

    /// <summary>
    /// Rate limiter for caps HTTP requests. Maintains per-<see cref="CapsCategory"/> token buckets
    /// and a URI-to-category map populated as capabilities are discovered during the seed request.
    /// Integrated into the <see cref="HttpCapsClient"/> handler pipeline via
    /// <see cref="RateLimitingCapsHandler"/>; callers do not need to interact with this class directly.
    /// </summary>
    public sealed class CapsRateLimiter : IDisposable
    {
        // Maps well-known cap names to their rate limit category.
        // Derived from SL viewer HTTP policy class assignments; extend as needed.
        private static readonly FrozenDictionary<string, CapsCategory> CapNameToCategory =
            new Dictionary<string, CapsCategory>(StringComparer.OrdinalIgnoreCase)
            {
                // AP_MATERIALS
                ["RenderMaterials"]                    = CapsCategory.RenderMaterials,
                ["ModifyMaterialParams"]                = CapsCategory.RenderMaterials,
                ["ModifyRegion"]                        = CapsCategory.RenderMaterials,

                // AP_TEXTURE / AP_MESH
                ["GetTexture"]                         = CapsCategory.AssetFetch,
                ["ViewerAsset"]                        = CapsCategory.AssetFetch,
                ["GetMesh"]                            = CapsCategory.AssetFetch,
                ["GetMesh2"]                           = CapsCategory.AssetFetch,
                ["GetMetadata"]                        = CapsCategory.AssetFetch,
                ["RequestTextureDownload"]             = CapsCategory.AssetFetch,

                // EventQueue long-poll
                ["EventQueueGet"]                      = CapsCategory.EventQueue,

                // AP_INVENTORY
                ["FetchInventory2"]                    = CapsCategory.Inventory,
                ["FetchInventoryDescendents2"]         = CapsCategory.Inventory,
                ["FetchLib2"]                          = CapsCategory.Inventory,
                ["FetchLibDescendents2"]               = CapsCategory.Inventory,
                ["InventoryAPIv3"]                     = CapsCategory.Inventory,
                ["LibraryAPIv3"]                       = CapsCategory.Inventory,
                ["RequestTaskInventory"]               = CapsCategory.Inventory,
                ["CreateTaskInventoryItem"]            = CapsCategory.Inventory,

                // AP_UPLOADS
                ["NewFileAgentInventory"]              = CapsCategory.AssetUpload,
                ["NewFileAgentInventoryVariablePrice"] = CapsCategory.AssetUpload,
                ["UploadBakedTexture"]                 = CapsCategory.AssetUpload,
                // The SL viewer sends appearance updates on its agent policy class (llagent.cpp AP_AGENT),
                // never behind uploads
                ["UpdateAvatarAppearance"]             = CapsCategory.Priority,
                ["InventoryThumbnailUpload"]           = CapsCategory.AssetUpload,
                ["UpdateMaterialAgentInventory"]       = CapsCategory.AssetUpload,
                ["UpdateMaterialTaskInventory"]        = CapsCategory.AssetUpload,

                // AP_AGENT — name/profile lookups
                ["GetDisplayNames"]                    = CapsCategory.DisplayName,
                ["SetDisplayName"]                     = CapsCategory.DisplayName,
                ["AvatarPickerSearch"]                 = CapsCategory.DisplayName,
                ["AgentProfile"]                       = CapsCategory.DisplayName,

                // WebRTC voice — see CapsCategory.Voice
                ["ProvisionVoiceAccountRequest"]       = CapsCategory.Voice,
                ["VoiceSignalingRequest"]              = CapsCategory.Voice,
                ["ParcelVoiceInfoRequest"]             = CapsCategory.Voice,
                ["SpatialVoiceModerationRequest"]      = CapsCategory.Voice,
            }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

        /// <summary>The window of the per-lane request counts in <see cref="Stats"/> and in the queue-full warning.</summary>
        public static readonly TimeSpan StatsWindow = TimeSpan.FromSeconds(10);

        // How many resolved request paths the classification memo keeps before it is cleared. AIS paths carry
        // item and folder IDs, so the memo would otherwise grow with every inventory item ever fetched.
        private const int ResolvedCacheLimit = 4096;

        private static readonly AsyncLocal<bool> _priority = new();

        private readonly IReadOnlyDictionary<CapsCategory, RateLimiter> _limiters;

        // Populated by RegisterCapUri as each simulator's seed response is parsed: the registered path
        // (without query or trailing slash) to its category and capability name.
        private readonly ConcurrentDictionary<string, (CapsCategory Category, string Name)> _uriToCategory = new();

        // Request paths already classified, so a repeated request does not walk its path prefixes again.
        private readonly ConcurrentDictionary<string, (CapsCategory Category, string? Name)> _resolved = new();

        private sealed class LaneCounters
        {
            public readonly ConcurrentQueue<(long Ticks, string Cap, bool QueueFull)> Recent = new();
            public long Total;
            public long Full;
        }
        private readonly ConcurrentDictionary<CapsCategory, LaneCounters> _counters = new();
        private readonly Func<DateTime> _now;

        private bool _disposed;

        /// <summary>
        /// Creates a <see cref="CapsRateLimiter"/> with conservative default limits
        /// tuned for observed Second Life server behaviour.
        /// </summary>
        public CapsRateLimiter() : this(null) { }

        /// <summary>
        /// Creates a <see cref="CapsRateLimiter"/> with custom per-category overrides.
        /// Any category not present in <paramref name="overrides"/> uses the built-in defaults.
        /// </summary>
        public CapsRateLimiter(IReadOnlyDictionary<CapsCategory, CapsRateLimiterOptions>? overrides)
            : this(overrides, null) { }

        /// <summary>Creates a limiter whose per-lane statistics read the current time from <paramref name="now"/> (for tests).</summary>
        internal CapsRateLimiter(IReadOnlyDictionary<CapsCategory, CapsRateLimiterOptions>? overrides, Func<DateTime>? now)
        {
            _now = now ?? (() => DateTime.UtcNow);
            var opts = BuildDefaults();
            if (overrides != null)
                foreach (var kv in overrides)
                    opts[kv.Key] = kv.Value;

            var limiters = new Dictionary<CapsCategory, RateLimiter>();
            var defaultOpts = opts[CapsCategory.Default];
#if NET5_0_OR_GREATER
            foreach (CapsCategory cat in Enum.GetValues<CapsCategory>())
#else
            foreach (CapsCategory cat in Enum.GetValues(typeof(CapsCategory)))
#endif
                limiters[cat] = CreateLimiter(opts.TryGetValue(cat, out var o) ? o : defaultOpts);

            _limiters = limiters;
        }

        private static RateLimiter CreateLimiter(CapsRateLimiterOptions o) =>
            o.ConcurrencyLimit > 0
                ? new ConcurrencyLimiter(new ConcurrencyLimiterOptions
                {
                    PermitLimit          = o.ConcurrencyLimit,
                    QueueLimit           = o.QueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                })
                : new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                TokenLimit           = o.TokenLimit,
                TokensPerPeriod      = o.TokensPerPeriod,
                ReplenishmentPeriod  = o.ReplenishmentPeriod,
                QueueLimit           = o.QueueLimit,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment    = true,
            });

        private static Dictionary<CapsCategory, CapsRateLimiterOptions> BuildDefaults() =>
            new Dictionary<CapsCategory, CapsRateLimiterOptions>
            {
                [CapsCategory.Default] = new CapsRateLimiterOptions
                {
                    // Uncategorized caps: moderate burst, steady drain
                    TokenLimit = 20, TokensPerPeriod = 10,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 30,
                },
                [CapsCategory.RenderMaterials] = new CapsRateLimiterOptions
                {
                    // AP_MATERIALS: concurrency 2 default, max 8. Server-enforced PUT throttle
                    // of 1 s in llmaterialmgr.cpp; keep both GET and POST equally conservative.
                    TokenLimit = 4, TokensPerPeriod = 2,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 20,
                },
                [CapsCategory.AssetFetch] = new CapsRateLimiterOptions
                {
                    // AP_TEXTURE concurrency 8 (max 12); AP_MESH1 concurrency 32.
                    // ViewerAsset serves both, so allow generous throughput.
                    TokenLimit = 24, TokensPerPeriod = 12,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 60,
                },
                [CapsCategory.AssetUpload] = new CapsRateLimiterOptions
                {
                    // AP_UPLOADS: concurrency 2 default, max 8. Uploads are expensive.
                    TokenLimit = 4, TokensPerPeriod = 2,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 10,
                },
                [CapsCategory.Inventory] = new CapsRateLimiterOptions
                {
                    // AP_INVENTORY: concurrency 4, hard max 4. The viewer's AIS background fetch, though, keeps up
                    // to PoolSizeAIS - 1 = 19 requests out at once (llinventorymodelbackgroundfetch.cpp,
                    // bulkFetchViaAis), so the lane allows a burst of that size.
                    TokenLimit = 19, TokensPerPeriod = 8,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 60,
                },
                [CapsCategory.EventQueue] = new CapsRateLimiterOptions
                {
                    // EQ long-polls are already time-gated by the event queue client itself; what matters is how
                    // many can be in flight at once. Every connected region keeps one poll open and they tend to
                    // time out and re-poll together, so this is a concurrency lane of 32 like the viewer's
                    // AP_LONG_POLL (llappcorehttp.cpp), not a token bucket.
                    ConcurrencyLimit = 32, QueueLimit = 32,
                },
                [CapsCategory.DisplayName] = new CapsRateLimiterOptions
                {
                    // AP_AGENT: concurrency 2 default, max 32. GetDisplayNames batches up to
                    // 90 IDs per request, so individual request rate matters more than volume.
                    TokenLimit = 5, TokensPerPeriod = 2,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 15,
                },
                [CapsCategory.Voice] = new CapsRateLimiterOptions
                {
                    // Low, bursty volume (one provisioning POST per connect/reprovision, a
                    // handful of signaling POSTs during ICE trickle) — generous headroom so
                    // voice's own traffic is never the thing waiting, and isolated in its own
                    // bucket so it can't be starved by an unrelated storm in another category.
                    TokenLimit = 10, TokensPerPeriod = 5,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 20,
                },
                [CapsCategory.Priority] = new CapsRateLimiterOptions
                {
                    // Same shape as Default, with a much longer queue: this lane carries little traffic, and it is
                    // separate from every bulk lane so that traffic never waits behind a bulk fetch.
                    TokenLimit = 20, TokensPerPeriod = 10,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1), QueueLimit = 200,
                },
            };

        /// <summary>
        /// Marks every caps request made in this async flow, and in the tasks it starts, as priority:
        /// <see cref="CapsCategory.Default"/>, <see cref="CapsCategory.Inventory"/> and
        /// <see cref="CapsCategory.AssetUpload"/> requests use the <see cref="CapsCategory.Priority"/> lane, so
        /// interactive work such as an outfit change, or the inventory work of login and logout, does not queue
        /// behind a bulk fetch. The Second Life viewer reserves capacity the same way: its AIS background fetch
        /// keeps one of its slots for actions outside the fetch (llinventorymodelbackgroundfetch.cpp).
        /// Dispose the returned object to restore the previous state. Scopes may be nested.
        /// </summary>
        /// <example>
        /// <code>
        /// using (CapsRateLimiter.PriorityScope())
        /// {
        ///     await WearOutfitAsync(cancellationToken);
        /// }
        /// </code>
        /// </example>
        public static IDisposable PriorityScope()
        {
            var previous = _priority.Value;
            _priority.Value = true;
            return new RestorePriority(previous);
        }

        /// <summary>True when the current async flow is inside a <see cref="PriorityScope"/>.</summary>
        public static bool InPriorityScope => _priority.Value;

        private sealed class RestorePriority : IDisposable
        {
            private readonly bool _previous;
            private bool _disposed;

            public RestorePriority(bool previous) { _previous = previous; }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _priority.Value = _previous;
            }
        }

        /// <summary>
        /// The lane a request of <paramref name="category"/> uses, inside (<paramref name="priority"/> true) or
        /// outside a priority scope. Only Default, Inventory and AssetUpload move to the priority lane; the other
        /// categories keep their own lanes.
        /// </summary>
        public static CapsCategory LaneFor(CapsCategory category, bool priority)
            => priority && (category == CapsCategory.Default || category == CapsCategory.Inventory
                            || category == CapsCategory.AssetUpload)
                ? CapsCategory.Priority
                : category;

        /// <summary>
        /// Associates a capability URI with its rate limit category so that requests
        /// to that URI are throttled appropriately. Called automatically when cap URIs
        /// are discovered from a simulator's seed response.
        /// </summary>
        public void RegisterCapUri(string capName, Uri uri)
        {
            var category = CapNameToCategory.TryGetValue(capName, out var cat)
                ? cat : CapsCategory.Default;
            _uriToCategory[Key(uri)] = (category, capName);
            _resolved.Clear();
        }

        private static string Key(Uri uri) => uri.GetLeftPart(UriPartial.Path).TrimEnd('/');

        /// <summary>
        /// The category and capability name of a request URI. Requests often extend the registered capability URI:
        /// the inventory API (AIS) adds <c>/category/&lt;id&gt;</c> or <c>/item/&lt;id&gt;</c>, and ViewerAsset and GetMesh2
        /// add a query string. The longest registered capability path that is a prefix of the request path decides;
        /// a URI under no registered capability is <see cref="CapsCategory.Default"/> with a null name.
        /// </summary>
        public (CapsCategory Category, string? CapName) Classify(Uri uri)
        {
            var key = Key(uri);
            if (_resolved.TryGetValue(key, out var hit)) return hit;
            if (_resolved.Count > ResolvedCacheLimit) _resolved.Clear();

            var probe = key;
            var hostEnd = probe.IndexOf("//", StringComparison.Ordinal) + 1;
            while (true)
            {
                if (_uriToCategory.TryGetValue(probe, out var found))
                {
                    _resolved[key] = found;
                    return found;
                }
                int cut = probe.LastIndexOf('/');
                if (cut <= hostEnd) break;
                probe = probe.Substring(0, cut);
            }

            var none = (CapsCategory.Default, (string?)null);
            _resolved[key] = none;
            return none;
        }

        /// <summary>
        /// Asynchronously acquires a rate limit lease for a request to <paramref name="uri"/>.
        /// Waits if the appropriate bucket is empty and the queue has space.
        /// The caller must dispose the returned lease. Inside a <see cref="PriorityScope"/> the request uses
        /// the priority lane where <see cref="LaneFor"/> says so.
        /// </summary>
        public ValueTask<RateLimitLease> AcquireAsync(Uri uri, CancellationToken cancellationToken = default)
            => AcquireAsync(uri, InPriorityScope, cancellationToken);

        /// <summary>
        /// Asynchronously acquires a rate limit lease for a request to <paramref name="uri"/>, choosing the lane as
        /// if the request were (<paramref name="priority"/> true) or were not inside a <see cref="PriorityScope"/>.
        /// The caller must dispose the returned lease.
        /// </summary>
        public ValueTask<RateLimitLease> AcquireAsync(Uri uri, bool priority, CancellationToken cancellationToken = default)
        {
            var (category, _) = Classify(uri);
            return _limiters[LaneFor(category, priority)].AcquireAsync(1, cancellationToken);
        }

        /// <summary>
        /// The lane a request to <paramref name="uri"/> would use now, and its capability name (or
        /// "(unregistered &lt;host&gt;)" when the URI is under no registered capability).
        /// </summary>
        /// <param name="uri">The request URI</param>
        /// <param name="priority">Whether to treat the request as inside a <see cref="PriorityScope"/>;
        /// null uses the current flow's state</param>
        public (CapsCategory Lane, string CapName) Describe(Uri uri, bool? priority = null)
        {
            var (category, name) = Classify(uri);
            return (LaneFor(category, priority ?? InPriorityScope), name ?? "(unregistered " + uri.Host + ")");
        }

        /// <summary>Counts one request, and whether it found its lane's queue full, for <see cref="Stats"/>.</summary>
        /// <param name="lane">The lane the request used</param>
        /// <param name="capName">The capability name, as returned by <see cref="Describe"/></param>
        /// <param name="queueFull">True if the request found the lane's queue full</param>
        public void Record(CapsCategory lane, string capName, bool queueFull)
        {
            var c = _counters.GetOrAdd(lane, _ => new LaneCounters());
            Interlocked.Increment(ref c.Total);
            if (queueFull) Interlocked.Increment(ref c.Full);
            var now = _now().Ticks;
            c.Recent.Enqueue((now, capName, queueFull));
            Trim(c, now);
        }

        private static void Trim(LaneCounters c, long nowTicks)
        {
            long cutoff = nowTicks - StatsWindow.Ticks;
            while (c.Recent.TryPeek(out var head) && (head.Ticks < cutoff || c.Recent.Count > 5000))
                c.Recent.TryDequeue(out _);
        }

        /// <summary>
        /// A lane's numbers now: queued requests and free permits from its limiter, and the requests of the last
        /// <see cref="StatsWindow"/> by capability name.
        /// </summary>
        public CapsLaneStats Stats(CapsCategory lane)
        {
            var st = new CapsLaneStats { Lane = lane };
            try
            {
                var s = _limiters[lane].GetStatistics();
                if (s != null)
                {
                    st.Queued = s.CurrentQueuedCount;
                    st.Available = s.CurrentAvailablePermits;
                }
            }
            catch (ObjectDisposedException)
            {
                // Disposed while reading: leave the queued and free counts at 0
            }

            if (_counters.TryGetValue(lane, out var c))
            {
                Trim(c, _now().Ticks);
                var recent = c.Recent.ToArray();
                st.WindowRequests = recent.Length;
                st.WindowQueueFull = recent.Count(r => r.QueueFull);
                st.TopCaps = recent.GroupBy(r => r.Cap)
                    .Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
                    .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Take(4).ToList();
                st.TotalRequests = Interlocked.Read(ref c.Total);
                st.TotalQueueFull = Interlocked.Read(ref c.Full);
            }
            return st;
        }

        /// <summary>Every lane's numbers, for a status line or diagnostics.</summary>
        public IReadOnlyList<CapsLaneStats> AllStats()
        {
            var list = new List<CapsLaneStats>();
#if NET5_0_OR_GREATER
            foreach (CapsCategory cat in Enum.GetValues<CapsCategory>())
#else
            foreach (CapsCategory cat in Enum.GetValues(typeof(CapsCategory)))
#endif
                list.Add(Stats(cat));
            return list;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var limiter in _limiters.Values)
                limiter.Dispose();
        }
    }
}
