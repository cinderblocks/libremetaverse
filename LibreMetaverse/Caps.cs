/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * Copyright (c) 2019-2026, Sjofn LLC.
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
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse.Packets;
using LibreMetaverse.StructuredData;
using LibreMetaverse.Interfaces;
using LibreMetaverse.Http;
using System.Net.Http;

namespace LibreMetaverse
{
    /// <summary>
    /// Capabilities is the name of the bidirectional HTTP REST protocol
    /// used to communicate non-real-time transactions such as teleporting or
    /// group messaging
    /// </summary>
    public partial class Caps
    {
        /// <summary>
        /// Triggered when an event is received via the EventQueueGet
        /// capability
        /// </summary>
        /// <param name="capsKey">Event name</param>
        /// <param name="message">Decoded event data</param>
        /// <param name="simulator">The simulator that generated the event</param>
        //public delegate void EventQueueCallback(string message, StructuredData.OSD body, Simulator simulator);

        public delegate void EventQueueCallback(string capsKey, IMessage message, Simulator simulator);

        /// <summary>Reference to the simulator this system is connected to</summary>
        public Simulator Simulator;

        internal Uri _SeedCapsURI;
        internal Dictionary<string, Uri> _Caps = new Dictionary<string, Uri>();

        private readonly CancellationTokenSource _HttpCts = new CancellationTokenSource();
        private EventQueueClient? _EventQueueClient = null;
        private readonly object _EventQueueLock = new object();

        /// <summary>Capabilities URI this system was initialized with</summary>
        public Uri SeedCapsURI => _SeedCapsURI;

        /// <summary>Whether the capabilities event queue is connected and
        /// listening for incoming events</summary>
        public bool IsEventQueueRunning => _EventQueueClient != null && _EventQueueClient.Running;

        public EventQueueClient? EventQueue => _EventQueueClient;

        /// <summary>
        /// Default constructor
        /// </summary>
        /// <param name="simulator"></param>
        /// <param name="seedcaps"></param>
        internal Caps(Simulator simulator, Uri seedcaps)
        {
            Simulator = simulator;
            _SeedCapsURI = seedcaps;

            _ = MakeSeedRequestAsync();
        }

        public void Disconnect(bool immediate)
        {
            Logger.Info($"Caps system for {Simulator} is {(immediate ? "aborting" : "disconnecting")}", Simulator.Client);

            DisposalHelper.SafeCancelAndDispose(_HttpCts, (m, e) => { if (e != null) Logger.Debug(m, e); else Logger.Debug(m); });

            // Read under the lock after the cancellation: a seed answer has either started its queue
            // already, and it is disposed here, or will see the cancellation and start none
            EventQueueClient? eventQueue;
            lock (_EventQueueLock) { eventQueue = _EventQueueClient; }
            eventQueue?.Dispose();
        }

        /// <summary>
        /// Request the URI of a named capability
        /// </summary>
        /// <param name="capability">Name of the capability to request</param>
        /// <returns>The URI of the requested capability, or null if not found</returns>
        public Uri? CapabilityURI(string capability)
        {
            return _Caps.TryGetValue(capability, out var cap) ? cap : null;
        }

        /// <summary>
        /// Return the cap names.
        /// </summary>
        public Dictionary<string, Uri>.KeyCollection Capabilities()
        {
            return _Caps.Keys;
        }

        /// <summary>
        /// Useful for debugging, but not particularly a good idea
        /// </summary>
        /// <param name="cap">Capability address</param>
        /// <returns>Name of capability if it exists</returns>
        public string CapabilityNameFromURI(Uri cap)
        {
            return _Caps.First(x => x.Value == cap).Key;
        }

        /// <summary>
        /// Request preferred URI for texture fetch capability
        /// </summary>
        /// <returns>URI of preferred capability or null, or null if not found</returns>
        public Uri? GetTextureCapURI()
        {
            if (_Caps.TryGetValue("ViewerAsset", out var cap)) { return cap; }
            return _Caps.TryGetValue("GetTexture", out cap) ? cap : null;
        }

        /// <summary>
        /// Request preferred URI for object mesh fetch capability
        /// </summary>
        /// <returns>URI of preferred capability or null, or null if not found</returns>
        public Uri? GetMeshCapURI()
        {
            if (_Caps.TryGetValue("ViewerAsset", out var cap)) { return cap; }
            if (_Caps.TryGetValue("GetMesh2", out cap)) { return cap; }
            return _Caps.TryGetValue("GetMesh", out cap) ? cap : null;
        }
        public static OSDArray AllCapabilities = new OSDArray
        {
            "AbuseCategories",
            "AcceptFriendship",
            "AcceptGroupInvite",
            "AgentPreferences",
            "AgentProfile",
            "AgentState",
            "AttachmentResources",
            "AvatarPickerSearch",
            "AvatarRenderInfo",
            "CharacterProperties",
            "ChatSessionRequest",
            "CopyInventoryFromNotecard",
            "CreateInventoryCategory",
            "DeclineFriendship",
            "DeclineGroupInvite",
            "DispatchRegionInfo",
            "DirectDelivery",
            "EnvironmentSettings",
            "EstateAccess",
            "EstateChangeInfo",
            "EventQueueGet",
            "ExtEnvironment",
            "FetchLib2",
            "FetchLibDescendents2",
            "FetchInventory2",
            "FetchInventoryDescendents2",
            "IncrementCOFVersion",
            "CreateTaskInventoryItem",
            "RequestTaskInventory",
            "InterestList",
            "InventoryThumbnailUpload",
            "GetDisplayNames",
            "GetExperiences",
            "AgentExperiences",
            "FindExperienceByName",
            "GetExperienceInfo",
            "GetAdminExperiences",
            "GetCreatorExperiences",
            "ExperiencePreferences",
            "GroupExperiences",
            "UpdateExperience",
            "IsExperienceAdmin",
            "IsExperienceContributor",
            "RegionExperiences",
            "ExperienceQuery",
            "GetMesh",
            "GetMesh2",
            "GetMetadata",
            "GetObjectCost",
            "GetObjectPhysicsData",
            "GetTexture",
            "GroupAPIv1",
            "GroupMemberData",
            "GroupProposalBallot",
            "HomeLocation",
            "LandResources",
            "LSLSyntax",
            "MapLayer",
            "MapLayerGod",
            "MeshUploadFlag",
            "ModifyMaterialParams",
            "ModifyRegion",
            "NavMeshGenerationStatus",
            "NewFileAgentInventory",
            "NewFileAgentInventoryVariablePrice",
            "ObjectAnimation",
            "ObjectMedia",
            "ObjectMediaNavigate",
            "ObjectNavMeshProperties",
            "ParcelPropertiesUpdate",
            "ParcelVoiceInfoRequest",
            "ProductInfoRequest",
            "ProvisionVoiceAccountRequest",
            "ReadOfflineMsgs",
            "RegionObjects",
            "RegionSchedule",
            "RemoteParcelRequest",
            "RenderMaterials",
            "RequestTextureDownload",
            "ResourceCostSelected",
            "RetrieveNavMeshSrc",
            "ScriptDefinitions",
            "SearchStatRequest",
            "SearchStatTracking",
            "SendPostcard",
            "SendUserReport",
            "SendUserReportWithScreenshot",
            "ServerReleaseNotes",
            "SetDisplayName",
            "SimConsoleAsync",
            "SimulatorFeatures",
            "SpatialVoiceModerationRequest",
            "StartGroupProposal",
            "TerrainNavMeshProperties",
            "TextureStats",
            "UntrustedSimulatorMessage",
            "UpdateAgentInformation",
            "UpdateAgentLanguage",
            "UpdateAvatarAppearance",
            "UpdateGestureAgentInventory",
            "UpdateGestureTaskInventory",
            "UpdateNotecardAgentInventory",
            "UpdateNotecardTaskInventory",
            "UpdateScriptAgent",
            "UpdateScriptTask",
            "UpdateSettingsAgentInventory",
            "UpdateSettingsTaskInventory",
            "UploadAgentProfileImage",
            "UpdateMaterialAgentInventory",
            "UpdateMaterialTaskInventory",
            "UploadBakedTexture",
            "UserInfo",
            "ViewerAsset",
            "ViewerBenefits",
            "ViewerMetrics",
            "ViewerStartAuction",
            "ViewerStats",
            "VoiceSignalingRequest",
            // AIS3
            "InventoryAPIv3",
            "LibraryAPIv3"
        };
        private async Task MakeSeedRequestAsync()
        {
            if (Simulator == null || !Simulator.Client.Network.Connected) { return; }

            try
            {
                var (response, data) = await Simulator.Client.HttpCapsClient.PostAsync(_SeedCapsURI, OSDFormat.Xml, Caps.AllCapabilities, _HttpCts.Token);
                SeedRequestCompleteHandler(response, data, null);
            }
            catch (Exception ex)
            {
                SeedRequestCompleteHandler(null, null, ex);
            }
        }

        /// <summary>How many times the seed capability is asked for before the system gives up</summary>
        private const int MaxSeedAttempts = 6;
        private int _seedAttempts;

        /// <summary>
        /// Asks for the seed capability again after a pause that doubles each time. The retry used to be made at once, and
        /// from inside the handler of the failure, so a seed that could not be reached made the handler call itself until the
        /// stack was full.
        /// </summary>
        private void ScheduleSeedRetry()
        {
            // A failure that arrives after the system was disconnected is the cancellation, not a reason to ask again
            if (_HttpCts.IsCancellationRequested) return;

            int attempt = Interlocked.Increment(ref _seedAttempts);
            if (attempt >= MaxSeedAttempts)
            {
                Logger.Error($"The seed capability could not be reached after {attempt} attempts, capability system is giving up");
                return;
            }

            Logger.Info($"Trying the seed capability again (attempt {attempt + 1} of {MaxSeedAttempts})");
            _ = RetrySeedRequestAsync(TimeSpan.FromSeconds(Math.Min(30, 1 << (attempt - 1))));
        }

        private async Task RetrySeedRequestAsync(TimeSpan delay)
        {
            try
            {
                await Task.Delay(delay, _HttpCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { return; }   // the caps system was disconnected
            catch (ObjectDisposedException) { return; }

            await MakeSeedRequestAsync().ConfigureAwait(false);
        }

        private void SeedRequestCompleteHandler(HttpResponseMessage? response, byte[]? responseData, Exception? error)
        {
            if (error != null)
            {
                if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                {
                    Logger.Error("Seed capability returned a 404, capability system is aborting");
                }
                else
                {
                    Logger.Warn($"Seed capability returned {(response == null ? "no response" : response.StatusCode.ToString())}.");
                    ScheduleSeedRetry();
                }
                return;
            }

            try
            {
                if (responseData == null) return;
                OSD result = OSDParser.Deserialize(responseData);
                if (result is OSDMap respMap)
                {
                    foreach (var cap in respMap.Keys)
                    {
                        var maybeUri = respMap[cap]?.AsUri();
                        if (maybeUri != null)
                        {
                            _Caps[cap] = maybeUri;
                            Simulator.Client.CapsRateLimiter.RegisterCapUri(cap, maybeUri);
                        }
                    }

                    if (_Caps.TryGetValue("EventQueueGet", out var eventQueueGetCap))
                    {
                        lock (_EventQueueLock)
                        {
                            // The system may have been disconnected after this answer was read: a queue started
                            // now would never be stopped
                            if (_HttpCts.IsCancellationRequested)
                            {
                                Logger.Debug($"Not starting the event queue for {Simulator}: its capabilities were disconnected", Simulator.Client);
                            }
                            else
                            {
                                Logger.Trace($"Starting event queue for {Simulator}", Simulator.Client);

                                _EventQueueClient = new EventQueueClient(eventQueueGetCap, Simulator);
                                _EventQueueClient.OnConnected += EventQueueConnectedHandler;
                                _EventQueueClient.OnEvent += EventQueueEventHandler;
                                _EventQueueClient.Start();
                            }
                        }
                    }

                    if (_Caps.TryGetValue("SimulatorFeatures", out var simFeaturesCap))
                    {
                        Logger.Trace($"Retrieving Simulator Features for {Simulator}", Simulator.Client);
                        Simulator.Features = new SimulatorFeatures(Simulator);
                        _ = FetchSimulatorFeaturesAsync(simFeaturesCap);
                    }

                    OnCapabilitiesReceived(Simulator);
                }
            }
            catch (System.Text.Json.JsonException)
            {
                var respText = responseData != null ? System.Text.Encoding.UTF8.GetString(responseData) : string.Empty;
                Logger.Warn($"Invalid caps response; '{respText}' for seed request.", Simulator.Client);
            }
        }

        private async Task FetchSimulatorFeaturesAsync(Uri cap)
        {
            try
            {
                var (response, data) = await Simulator.Client.HttpCapsClient.GetAsync(cap, _HttpCts.Token);
                Simulator.Features.SetFeatures(response, data, null);
            }
            catch (Exception ex)
            {
                Simulator.Features.SetFeatures(null, null, ex);
            }
        }

        private void EventQueueConnectedHandler()
        {
            Simulator.Client.Network.RaiseConnectedEvent(Simulator);
        }

        /// <summary>
        /// Process any incoming events, check to see if we have a message created for the event,
        /// </summary>
        /// <param name="eventName"></param>
        /// <param name="body"></param>
        private void EventQueueEventHandler(string eventName, OSDMap body)
        {
            IMessage? message = Messages.MessageUtils.DecodeEvent(eventName, body);
            if (message != null)
            {
                Simulator.Client.Network.CapsEvents.BeginRaiseEvent(eventName, message, Simulator);

                #region Stats Tracking
                if (Simulator.Client.Settings.Packets.TrackUtilization)
                {
                    Simulator.Client.Stats.Update(eventName, LibreMetaverse.Stats.Type.Message, 0, body.ToString().Length);
                }
                #endregion
            }
            else
            {
                Logger.Warn($"No Message handler exists for event {eventName}. Unable to decode. Will try Generic Handler next");
                Logger.Debug("Please report this information at https://github.com/cinderblocks/libremetaverse/issues: " + Environment.NewLine + body);

                // try generic decoder next which takes a caps event and tries to match it to an existing packet
                if (body.Type == OSDType.Map)
                {
                    OSDMap map = body;
                    Packet? packet = Packet.BuildPacket(eventName, map);
                    if (packet != null)
                    {
                        var incomingPacket = new NetworkManager.IncomingPacket
                        {
                            Simulator = Simulator,
                            Packet = packet
                        };

                        Logger.DebugLog($"Serializing {packet.Type} capability with generic handler",
                            Simulator.Client);

                        Simulator.Client.Network.EnqueueIncoming(incomingPacket);
                    }
                    else
                    {
                        Logger.Warn($"No Packet or Message handler exists for {eventName}");
                    }
                }
            }
        }

        /// <summary>Raised whenever the capabilities have been received from a simulator</summary>
        public event EventHandler<CapabilitiesReceivedEventArgs>? CapabilitiesReceived;

        /// <summary>
        /// Raises the CapabilitiesReceived event
        /// </summary>
        /// <param name="simulator">Simulator we received the capabilities from</param>
        private void OnCapabilitiesReceived(Simulator simulator)
        {
            CapabilitiesReceived?.Invoke(this, new CapabilitiesReceivedEventArgs(simulator));
        }
    }

    #region EventArgs

    public class CapabilitiesReceivedEventArgs : EventArgs
    {
        /// <summary>The simulator that received a capabilities</summary>
        public Simulator Simulator { get; }

        public CapabilitiesReceivedEventArgs(Simulator simulator)
        {
            Simulator = simulator;
        }
    }

    #endregion
}

