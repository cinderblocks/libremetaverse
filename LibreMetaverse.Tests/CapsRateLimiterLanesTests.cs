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
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// Caps rate limiter lanes: capability lookup by path prefix, the event queue concurrency lane, the priority
    /// lane and <see cref="CapsRateLimiter.PriorityScope"/>, and the per-lane numbers in the queue-full warning.
    /// </summary>
    [TestFixture]
    public class CapsRateLimiterLanesTests
    {
        private const string Sim = "https://simhost-0a1b2c.agni.secondlife.io:12043/cap/";
        private const string AssetCdn = "https://asset-cdn.glb.agni.lindenlab.com";

        private static CapsRateLimiter Registered(
            IReadOnlyDictionary<CapsCategory, CapsRateLimiterOptions> overrides = null, Func<DateTime> now = null)
        {
            var limiter = new CapsRateLimiter(overrides, now);
            limiter.RegisterCapUri("InventoryAPIv3", new Uri(Sim + "1111"));
            limiter.RegisterCapUri("ViewerAsset", new Uri(AssetCdn));
            limiter.RegisterCapUri("EventQueueGet", new Uri(Sim + "2222"));
            limiter.RegisterCapUri("UpdateAvatarAppearance", new Uri(Sim + "3333"));
            limiter.RegisterCapUri("InterestList", new Uri(Sim + "4444"));
            return limiter;
        }

        private static readonly Uri AisChildren =
            new Uri(Sim + "1111/category/5b1e0c1a-0000-0000-0000-000000000009/children");

        // ---- Classification by longest registered path prefix ----

        [Test]
        public void RequestsThatExtendACapabilityUri_TakeThatCapabilitysLane_NotDefault()
        {
            using (var limiter = Registered())
            {
                Assert.That(limiter.Classify(new Uri(Sim + "1111/category/5b1e0c1a-0000-0000-0000-000000000001/links?depth=0")),
                    Is.EqualTo((CapsCategory.Inventory, "InventoryAPIv3")));
                Assert.That(limiter.Classify(new Uri(Sim + "1111/item/5b1e0c1a-0000-0000-0000-000000000002")).Category,
                    Is.EqualTo(CapsCategory.Inventory));
                Assert.That(limiter.Classify(new Uri(AssetCdn + "/?texture_id=5b1e0c1a-0000-0000-0000-000000000003")),
                    Is.EqualTo((CapsCategory.AssetFetch, "ViewerAsset")));
                Assert.That(limiter.Classify(new Uri(Sim + "2222")).Category, Is.EqualTo(CapsCategory.EventQueue));
                Assert.That(limiter.Classify(new Uri(Sim + "4444/")).Category, Is.EqualTo(CapsCategory.Default));
                Assert.That(limiter.Classify(new Uri(Sim + "4444")).CapName, Is.EqualTo("InterestList"));
            }
        }

        [Test]
        public void APathThatOnlySharesCharactersWithACapability_IsNotTakenForIt()
        {
            using (var limiter = Registered())
            {
                // "11112" starts with "1111" as text, but it is a different path segment
                Assert.That(limiter.Classify(new Uri(Sim + "11112")), Is.EqualTo((CapsCategory.Default, (string)null)));
                Assert.That(limiter.Classify(new Uri(Sim + "9999/item/1")).Category, Is.EqualTo(CapsCategory.Default));
                Assert.That(limiter.Describe(new Uri(Sim + "9999")).CapName, Does.StartWith("(unregistered "));
            }
        }

        [Test]
        public void TheLongestRegisteredPrefix_Decides_AndANewRegistrationIsSeen()
        {
            using (var limiter = Registered())
            {
                Assert.That(limiter.Classify(AisChildren).Category, Is.EqualTo(CapsCategory.Inventory));

                // A capability registered below an existing one takes over its own subtree
                limiter.RegisterCapUri("EventQueueGet", new Uri(Sim + "1111/category"));
                Assert.That(limiter.Classify(AisChildren).Category, Is.EqualTo(CapsCategory.EventQueue));
                Assert.That(limiter.Classify(new Uri(Sim + "1111/item/1")).Category, Is.EqualTo(CapsCategory.Inventory));
            }
        }

        // ---- Priority lane ----

        [Test]
        public void UpdateAvatarAppearance_UsesThePriorityLane()
        {
            using (var limiter = Registered())
            {
                Assert.That(limiter.Classify(new Uri(Sim + "3333")).Category, Is.EqualTo(CapsCategory.Priority));
            }
        }

        [Test]
        public void PriorityWork_MovesDefaultInventoryAndUploadRequests_AndLeavesTheOtherLanesAlone()
        {
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.Default, true), Is.EqualTo(CapsCategory.Priority));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.Inventory, true), Is.EqualTo(CapsCategory.Priority));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.AssetUpload, true), Is.EqualTo(CapsCategory.Priority));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.EventQueue, true), Is.EqualTo(CapsCategory.EventQueue));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.AssetFetch, true), Is.EqualTo(CapsCategory.AssetFetch));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.Voice, true), Is.EqualTo(CapsCategory.Voice));
            Assert.That(CapsRateLimiter.LaneFor(CapsCategory.Inventory, false), Is.EqualTo(CapsCategory.Inventory));
        }

        [Test]
        public async Task APriorityRequest_IsNotHeldBehindAFloodedInventoryLane()
        {
            var tight = new Dictionary<CapsCategory, CapsRateLimiterOptions>
            {
                [CapsCategory.Inventory] = new CapsRateLimiterOptions
                {
                    TokenLimit = 1, TokensPerPeriod = 1, ReplenishmentPeriod = TimeSpan.FromMinutes(5), QueueLimit = 5,
                },
            };
            using (var limiter = Registered(tight))
            {
                using (var first = await limiter.AcquireAsync(AisChildren, false))
                {
                    Assert.That(first.IsAcquired, Is.True);
                }

                // The bulk fetch now waits minutes for its next token
                var queued = Enumerable.Range(0, 5).Select(_ => limiter.AcquireAsync(AisChildren, false).AsTask()).ToList();
                await WaitUntil(() => limiter.Stats(CapsCategory.Inventory).Queued == 5);
                Assert.That(queued.Any(t => t.IsCompleted), Is.False);
                Assert.That(limiter.Stats(CapsCategory.Inventory).Queued, Is.EqualTo(5));

                var priority = limiter.AcquireAsync(AisChildren, true);
                Assert.That(await CompletesWithin(priority.AsTask(), TimeSpan.FromSeconds(5)), Is.True,
                    "a priority request waited behind the flooded inventory lane");
                using (var lease = await priority) { Assert.That(lease.IsAcquired, Is.True); }

                using (CapsRateLimiter.PriorityScope())
                {
                    Assert.That(limiter.Describe(AisChildren).Lane, Is.EqualTo(CapsCategory.Priority));
                }
                Assert.That(limiter.Describe(AisChildren).Lane, Is.EqualTo(CapsCategory.Inventory));
            }
        }

        [Test]
        public async Task ThePriorityScope_FlowsIntoAwaitsAndTasks_Nests_AndIsRestoredAfterwards()
        {
            Assert.That(CapsRateLimiter.InPriorityScope, Is.False);
            bool afterAwait, inTask;
            using (CapsRateLimiter.PriorityScope())
            {
                await Task.Yield();
                afterAwait = CapsRateLimiter.InPriorityScope;
                inTask = await Task.Run(async () =>
                {
                    await Task.Yield();
                    return CapsRateLimiter.InPriorityScope;
                });
                using (CapsRateLimiter.PriorityScope())
                {
                    Assert.That(CapsRateLimiter.InPriorityScope, Is.True);
                }
                Assert.That(CapsRateLimiter.InPriorityScope, Is.True, "leaving a nested scope dropped the outer one");
            }
            Assert.That(afterAwait, Is.True);
            Assert.That(inTask, Is.True);
            Assert.That(CapsRateLimiter.InPriorityScope, Is.False);
            Assert.That(await Task.Run(() => CapsRateLimiter.InPriorityScope), Is.False);
        }

        [Test]
        public void DisposingAPriorityScopeTwice_DoesNotEndAnOuterScope()
        {
            using (CapsRateLimiter.PriorityScope())
            {
                var inner = CapsRateLimiter.PriorityScope();
                inner.Dispose();
                inner.Dispose();
                Assert.That(CapsRateLimiter.InPriorityScope, Is.True);
            }
            Assert.That(CapsRateLimiter.InPriorityScope, Is.False);
        }

        // ---- Event queue concurrency lane ----

        [Test]
        public async Task TheEventQueueLane_HoldsEveryConnectedRegionsLongPoll_AtOnce()
        {
            using (var limiter = Registered())
            {
                var leases = new List<RateLimitLease>();
                try
                {
                    // Twelve regions connected, each with its long poll open
                    for (int i = 0; i < 12; i++)
                        leases.Add(await limiter.AcquireAsync(new Uri(Sim + "2222"), false));
                    Assert.That(leases.All(l => l.IsAcquired), Is.True,
                        "a region's event queue poll found the lane full");
                }
                finally
                {
                    foreach (var lease in leases) lease.Dispose();
                }
            }
        }

        [Test]
        public async Task TheEventQueueLane_CountsPollsInFlight_AndFreesThemWhenTheyEnd()
        {
            using (var limiter = Registered())
            {
                var eq = new Uri(Sim + "2222");
                var leases = new List<RateLimitLease>();
                for (int i = 0; i < 32; i++) leases.Add(await limiter.AcquireAsync(eq, false));
                Assert.That(leases.All(l => l.IsAcquired), Is.True);
                Assert.That(limiter.Stats(CapsCategory.EventQueue).Available, Is.EqualTo(0));

                // The 33rd waits for a poll to end; once one does, it goes
                var waiting = limiter.AcquireAsync(eq, false).AsTask();
                await WaitUntil(() => limiter.Stats(CapsCategory.EventQueue).Queued == 1);
                Assert.That(waiting.IsCompleted, Is.False);

                leases[0].Dispose();
                Assert.That(await CompletesWithin(waiting, TimeSpan.FromSeconds(5)), Is.True);
                using (var lease = await waiting) { Assert.That(lease.IsAcquired, Is.True); lease.Dispose(); }
                foreach (var lease in leases.Skip(1)) lease.Dispose();
            }
        }

        // ---- Per-lane statistics ----

        [Test]
        public void LaneStats_NameTheLaneItsTopCapabilitiesAndItsOverflows_InTheLastWindow()
        {
            var clock = new DateTime(2026, 11, 30, 23, 51, 17, DateTimeKind.Utc);
            using (var limiter = Registered(now: () => clock))
            {
                for (int i = 0; i < 7; i++) limiter.Record(CapsCategory.EventQueue, "EventQueueGet", i >= 4);
                limiter.Record(CapsCategory.Default, "InterestList", false);

                var stats = limiter.Stats(CapsCategory.EventQueue);
                Assert.That(stats.WindowRequests, Is.EqualTo(7));
                Assert.That(stats.WindowQueueFull, Is.EqualTo(3));
                Assert.That(stats.TotalRequests, Is.EqualTo(7));
                Assert.That(stats.ToString(), Does.Contain("EventQueue:"));
                Assert.That(stats.ToString(), Does.Contain("EventQueueGet 7"));
                Assert.That(stats.ToString(), Does.Contain("3 over the queue"));
                Assert.That(limiter.Stats(CapsCategory.Default).WindowRequests, Is.EqualTo(1));

                clock = clock.AddSeconds(11);
                stats = limiter.Stats(CapsCategory.EventQueue);
                Assert.That(stats.WindowRequests, Is.EqualTo(0), "the window moves on");
                Assert.That(stats.TotalRequests, Is.EqualTo(7), "totals stay");
                Assert.That(stats.TotalQueueFull, Is.EqualTo(3));
                Assert.That(limiter.AllStats().Select(s => s.Lane), Is.EquivalentTo(Enum.GetValues(typeof(CapsCategory))));
            }
        }

        // ---- The queue-full warning ----

        private sealed class StubHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }

        [Test]
        public async Task TheQueueFullWarning_NamesTheLaneTheCapabilityAndTheLanesNumbers_AndIsSuppressedPerLane()
        {
            var closed = new CapsRateLimiterOptions
            {
                TokenLimit = 1, TokensPerPeriod = 1, ReplenishmentPeriod = TimeSpan.FromMinutes(5), QueueLimit = 0,
            };
            var overrides = new Dictionary<CapsCategory, CapsRateLimiterOptions>
            {
                [CapsCategory.Inventory] = closed,
                [CapsCategory.Default] = closed,
            };
            var host = "warn-" + Guid.NewGuid().ToString("N") + ".example";
            var ais = new Uri("https://" + host + "/cap/1111");
            var other = new Uri("https://" + host + "/cap/4444");

            var warnings = new ConcurrentQueue<string>();
            void OnLog(object message, LogLevel level)
            {
                var text = message?.ToString() ?? string.Empty;
                if (level == LogLevel.Warning && text.Contains(host)) warnings.Enqueue(text);
            }

            using (var limiter = new CapsRateLimiter(overrides))
            {
                limiter.RegisterCapUri("InventoryAPIv3", ais);
                limiter.RegisterCapUri("InterestList", other);
                using (var handler = new RateLimitingCapsHandler(limiter, new StubHandler()))
                using (var http = new HttpClient(handler))
                {
                    Logger.OnLogMessage += OnLog;
                    try
                    {
                        // Use up the inventory lane's single token, then send requests that find its queue full
                        (await http.GetAsync(new Uri(ais + "/category/1"))).Dispose();
                        for (int i = 0; i < 3; i++) (await http.GetAsync(new Uri(ais + "/item/" + i))).Dispose();

                        await WaitUntil(() => warnings.Any(w => w.Contains("lane Inventory")));
                        var inventory = warnings.Where(w => w.Contains("lane Inventory")).ToList();
                        Assert.That(inventory, Has.Count.EqualTo(1), "repeats for the same lane are suppressed");
                        Assert.That(inventory[0], Does.Contain("this request InventoryAPIv3"));
                        Assert.That(inventory[0], Does.Contain("Inventory: "));
                        Assert.That(inventory[0], Does.Contain("InventoryAPIv3 2"));
                        Assert.That(inventory[0], Does.Contain("1 over the queue"));

                        // Another lane on the same host still gets its own warning
                        (await http.GetAsync(other)).Dispose();
                        (await http.GetAsync(other)).Dispose();
                        await WaitUntil(() => warnings.Any(w => w.Contains("lane Default")));
                        var fallback = warnings.Where(w => w.Contains("lane Default")).ToList();
                        Assert.That(fallback, Has.Count.EqualTo(1));
                        Assert.That(fallback[0], Does.Contain("this request InterestList"));
                    }
                    finally
                    {
                        Logger.OnLogMessage -= OnLog;
                    }
                }
            }
        }

        private static async Task WaitUntil(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(10);
        }

        private static async Task<bool> CompletesWithin(Task task, TimeSpan timeout)
            => await Task.WhenAny(task, Task.Delay(timeout)) == task;
    }
}
