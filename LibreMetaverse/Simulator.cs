/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * Copyright (c) 2022-2025, Sjofn LLC.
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
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using LibreMetaverse.Threading;
using LibreMetaverse.Packets;

namespace LibreMetaverse
{
    
    /// <summary>
    /// Simulator class encapsulates the idea of what Linden Lab calls a "Region" not a "Simulator", per se.
    /// </summary>
    public class Simulator : UDPBase, IDisposable, ILogContext
    {
        #region Structs
        /// <summary>
        /// Simulator Statistics (thread-safe)
        /// </summary>
        public class SimStats
        {
            // Backing fields for commonly updated counters (use Interlocked)
            private long _sentPackets;
            private long _recvPackets;
            private long _sentBytes;
            private long _recvBytes;

            private int _connectTime;
            private int _resentPackets;
            private int _receivedResends;
            private int _droppedPackets;
            private int _sentPings;
            private int _receivedPongs;
            private int _incomingBPS;
            private int _outgoingBPS;
            private int _lastPingSent;
            private int _lastPingID;

            // Less frequently updated fields — volatile provides memory visibility without lock overhead
            private volatile int _lastLag;
            /// <summary>The round-trip time of the most recent ping, in milliseconds</summary>
            public int LastLag { get => _lastLag; set => _lastLag = value; }
            private volatile int _missedPings;
            /// <summary>The number of pings sent without receiving a pong; not currently updated</summary>
            public int MissedPings { get => _missedPings; set => _missedPings = value; }
            private volatile float _dilation;
            /// <summary>The region's time dilation (1.0 = full speed)</summary>
            public float Dilation { get => _dilation; set => _dilation = value; }
            private volatile int _fps;
            /// <summary>The region's frames per second</summary>
            public int FPS { get => _fps; set => _fps = value; }
            private volatile float _physicsFPS;
            /// <summary>The region's physics frames per second</summary>
            public float PhysicsFPS { get => _physicsFPS; set => _physicsFPS = value; }
            private volatile float _agentUpdates;
            /// <summary>Agent updates processed per second</summary>
            public float AgentUpdates { get => _agentUpdates; set => _agentUpdates = value; }
            private volatile float _frameTime;
            /// <summary>Milliseconds spent per frame</summary>
            public float FrameTime { get => _frameTime; set => _frameTime = value; }
            private volatile float _netTime;
            /// <summary>Milliseconds spent on networking per frame</summary>
            public float NetTime { get => _netTime; set => _netTime = value; }
            private volatile float _physicsTime;
            /// <summary>Milliseconds spent on physics per frame</summary>
            public float PhysicsTime { get => _physicsTime; set => _physicsTime = value; }
            private volatile float _imageTime;
            /// <summary>Milliseconds spent on texture processing per frame</summary>
            public float ImageTime { get => _imageTime; set => _imageTime = value; }
            private volatile float _scriptTime;
            /// <summary>Milliseconds spent running scripts per frame</summary>
            public float ScriptTime { get => _scriptTime; set => _scriptTime = value; }
            private volatile float _agentTime;
            /// <summary>Milliseconds spent updating agents per frame</summary>
            public float AgentTime { get => _agentTime; set => _agentTime = value; }
            private volatile float _otherTime;
            /// <summary>Milliseconds spent on other simulator tasks per frame</summary>
            public float OtherTime { get => _otherTime; set => _otherTime = value; }
            private volatile int _objects;
            /// <summary>The number of objects (tasks) in the region</summary>
            public int Objects { get => _objects; set => _objects = value; }
            private volatile int _scriptedObjects;
            /// <summary>The number of active objects (tasks) in the region</summary>
            public int ScriptedObjects { get => _scriptedObjects; set => _scriptedObjects = value; }
            private volatile int _agents;
            /// <summary>The number of agents (avatars) in the region</summary>
            public int Agents { get => _agents; set => _agents = value; }
            private volatile int _childAgents;
            /// <summary>The number of child agents (avatars with a presence here, but whose main
            /// agent is in a neighboring region) in the region</summary>
            public int ChildAgents { get => _childAgents; set => _childAgents = value; }
            private volatile int _activeScripts;
            /// <summary>The number of active scripts in the region</summary>
            public int ActiveScripts { get => _activeScripts; set => _activeScripts = value; }
            private volatile int _lslips;
            /// <summary>LSL instructions executed per second</summary>
            public int LSLIPS { get => _lslips; set => _lslips = value; }
            private volatile int _inpps;
            /// <summary>Incoming packets per second</summary>
            public int INPPS { get => _inpps; set => _inpps = value; }
            private volatile int _outpps;
            /// <summary>Outgoing packets per second</summary>
            public int OUTPPS { get => _outpps; set => _outpps = value; }
            private volatile int _pendingDownloads;
            /// <summary>The number of asset downloads waiting to complete</summary>
            public int PendingDownloads { get => _pendingDownloads; set => _pendingDownloads = value; }
            private volatile int _pendingUploads;
            /// <summary>The number of asset uploads waiting to complete</summary>
            public int PendingUploads { get => _pendingUploads; set => _pendingUploads = value; }
            private volatile int _virtualSize;
            /// <summary>The simulator process's virtual memory size, in KB</summary>
            public int VirtualSize { get => _virtualSize; set => _virtualSize = value; }
            private volatile int _residentSize;
            /// <summary>The simulator process's resident memory size, in KB</summary>
            public int ResidentSize { get => _residentSize; set => _residentSize = value; }
            private volatile int _pendingLocalUploads;
            /// <summary>The number of local (same-simulator) asset uploads waiting to complete</summary>
            public int PendingLocalUploads { get => _pendingLocalUploads; set => _pendingLocalUploads = value; }
            private volatile int _unackedBytes;
            /// <summary>The total bytes of reliable data sent to this simulator that have not yet
            /// been acknowledged</summary>
            public int UnackedBytes { get => _unackedBytes; set => _unackedBytes = value; }

            // Atomic operations
            public void AddRecvBytes(long v) => Interlocked.Add(ref _recvBytes, v);
            public long GetRecvBytes() => Interlocked.Read(ref _recvBytes);

            public void AddSentBytes(long v) => Interlocked.Add(ref _sentBytes, v);
            public long GetSentBytes() => Interlocked.Read(ref _sentBytes);

            public void IncrementRecvPackets() => Interlocked.Increment(ref _recvPackets);
            public long GetRecvPackets() => Interlocked.Read(ref _recvPackets);

            public void IncrementSentPackets() => Interlocked.Increment(ref _sentPackets);
            public long GetSentPackets() => Interlocked.Read(ref _sentPackets);

            public void IncrementReceivedResends() => Interlocked.Increment(ref _receivedResends);
            public int GetReceivedResends() => Interlocked.Add(ref _receivedResends, 0);

            public void IncrementResentPackets() => Interlocked.Increment(ref _resentPackets);
            public int GetResentPackets() => Interlocked.Add(ref _resentPackets, 0);

            public void IncrementDroppedPackets() => Interlocked.Increment(ref _droppedPackets);
            public int GetDroppedPackets() => Interlocked.Add(ref _droppedPackets, 0);

            public void IncrementSentPings() => Interlocked.Increment(ref _sentPings);
            public int GetSentPings() => Interlocked.Add(ref _sentPings, 0);

            public void IncrementReceivedPongs() => Interlocked.Increment(ref _receivedPongs);
            public int GetReceivedPongs() => Interlocked.Add(ref _receivedPongs, 0);

            public int GetAndIncrementLastPingID()
            {
                int newVal = Interlocked.Increment(ref _lastPingID);
                return newVal - 1; // return previous value to preserve legacy ++ semantics
            }

            public void SetLastPingSent(int v) => Interlocked.Exchange(ref _lastPingSent, v);
            public int GetLastPingSent() => Interlocked.Add(ref _lastPingSent, 0);

            public void SetConnectTime(int v) => Interlocked.Exchange(ref _connectTime, v);
            public int GetConnectTime() => Interlocked.Add(ref _connectTime, 0);

            public void SetIncomingBPS(int v) => Interlocked.Exchange(ref _incomingBPS, v);
            public int GetIncomingBPS() => Interlocked.Add(ref _incomingBPS, 0);

            public void SetOutgoingBPS(int v) => Interlocked.Exchange(ref _outgoingBPS, v);
            public int GetOutgoingBPS() => Interlocked.Add(ref _outgoingBPS, 0);
        }

        #endregion Structs

        #region Public Members        

        // Default legacy simulator/region size
        public const uint DefaultRegionSizeX = RegionDefaults.SizeX;
        public const uint DefaultRegionSizeY = RegionDefaults.SizeY;

        /// <summary>A public reference to the client that this Simulator object is attached to</summary>
        public GridClient Client;
        /// <summary>A Unique Cache identifier for this simulator</summary>
        public UUID ID = UUID.Zero;
        /// <summary>The capabilities for this simulator</summary>
        public Caps? Caps;
        /// <summary>Simulator Features available for this simulator</summary>
        public SimulatorFeatures Features;
        /// <summary>Unique identified for this region generated via it's coordinates on the world map</summary>
        public ulong Handle;
        /// <summary>Simulator land size in X direction in meters</summary>
        public uint SizeX;
        /// <summary>Simulator land size in Y direction in meters</summary>
        public uint SizeY;
        /// <summary>The current version of software this simulator is running</summary>
        public string SimVersion = string.Empty;
        /// <summary>Human-readable name given to the simulator</summary>
        public string Name = string.Empty;
        /// <summary>A 64x64 grid of parcel coloring values. The values stored 
        /// in this array are of the <see cref="ParcelArrayType"/> type</summary>
        public byte[] ParcelOverlay = new byte[4096];
        /// <summary>The number of parcel overlay packets received so far, out of the total needed
        /// to fully populate <see cref="ParcelOverlay"/></summary>
        public int ParcelOverlaysReceived;
        /// <summary>The high elevation threshold for terrain texture blending at the region's
        /// southwest corner</summary>
        public float TerrainHeightRange00;
        /// <summary>The high elevation threshold for terrain texture blending at the region's
        /// northwest corner</summary>
        public float TerrainHeightRange01;
        /// <summary>The high elevation threshold for terrain texture blending at the region's
        /// southeast corner</summary>
        public float TerrainHeightRange10;
        /// <summary>The high elevation threshold for terrain texture blending at the region's
        /// northeast corner</summary>
        public float TerrainHeightRange11;
        /// <summary>The low elevation threshold for terrain texture blending at the region's
        /// southwest corner</summary>
        public float TerrainStartHeight00;
        /// <summary>The low elevation threshold for terrain texture blending at the region's
        /// northwest corner</summary>
        public float TerrainStartHeight01;
        /// <summary>The low elevation threshold for terrain texture blending at the region's
        /// southeast corner</summary>
        public float TerrainStartHeight10;
        /// <summary>The low elevation threshold for terrain texture blending at the region's
        /// northeast corner</summary>
        public float TerrainStartHeight11;
        /// <summary>The height of the water surface, in meters</summary>
        public float WaterHeight;
        /// <summary>UUID identifier of the owner of this Region</summary>
        public UUID SimOwner = UUID.Zero;
        /// <summary>The lower-detail ground texture used at a distance for the lowest elevation band</summary>
        public UUID TerrainBase0 = UUID.Zero;
        /// <summary>The lower-detail ground texture used at a distance for the low-middle elevation band</summary>
        public UUID TerrainBase1 = UUID.Zero;
        /// <summary>The lower-detail ground texture used at a distance for the high-middle elevation band</summary>
        public UUID TerrainBase2 = UUID.Zero;
        /// <summary>The lower-detail ground texture used at a distance for the highest elevation band</summary>
        public UUID TerrainBase3 = UUID.Zero;
        /// <summary>The detailed ground texture used at close range for the lowest elevation band</summary>
        public UUID TerrainDetail0 = UUID.Zero;
        /// <summary>The detailed ground texture used at close range for the low-middle elevation band</summary>
        public UUID TerrainDetail1 = UUID.Zero;
        /// <summary>The detailed ground texture used at close range for the high-middle elevation band</summary>
        public UUID TerrainDetail2 = UUID.Zero;
        /// <summary>The detailed ground texture used at close range for the highest elevation band</summary>
        public UUID TerrainDetail3 = UUID.Zero;
        /// <summary>true if your agent has Estate Manager rights on this region</summary>
        public bool IsEstateManager;
        /// <summary>The region's flags, for example AllowDamage, AllowLandmark, or ExternallyVisible</summary>
        public RegionFlags Flags;
        /// <summary>Access level</summary>
        public SimAccess Access;
        /// <summary>A multiplier applied to land-use fees for this region</summary>
        public float BillableFactor;
        /// <summary>Statistics information for this simulator and the
        /// connection to the simulator, calculated by the simulator itself
        /// and the library</summary>
        public SimStats Stats;
        /// <summary>The regions Unique ID</summary>
        public UUID RegionID = UUID.Zero;
        /// <summary>The physical data center the simulator is located</summary>
        /// <remarks>Known values are:
        /// <list type="table">
        /// <item>Dallas</item>
        /// <item>Chandler</item>
        /// <item>SF</item>
        /// </list>
        /// </remarks>
        public string ColoLocation = string.Empty;
        /// <summary>The CPU Class of the simulator</summary>
        /// <remarks>Most full mainland/estate sims appear to be 5,
        /// Homesteads and Openspace appear to be 501</remarks>
        public int CPUClass;
        /// <summary>The number of regions sharing the same CPU as this one</summary>
        /// <remarks>"Full Sims" appear to be 1, Homesteads appear to be 4</remarks>
        public int CPURatio;
        /// <summary>The billing product name</summary>
        /// <remarks>Known values are:
        /// <list type="table">
        /// <item>Mainland / Full Region (Sku: 023)</item>
        /// <item>Estate / Full Region (Sku: 024)</item>
        /// <item>Estate / Openspace (Sku: 027)</item>
        /// <item>Estate / Homestead (Sku: 029)</item>
        /// <item>Mainland / Homestead (Sku: 129) (Linden Owned)</item>
        /// <item>Mainland / Linden Homes (Sku: 131)</item>
        /// </list>
        /// </remarks>
        public string ProductName = string.Empty;
        /// <summary>The billing product SKU</summary>
        /// <remarks>Known values are:
        /// <list type="table">
        /// <item>023 Mainland / Full Region</item>
        /// <item>024 Estate / Full Region</item>
        /// <item>027 Estate / Openspace</item>
        /// <item>029 Estate / Homestead</item>
        /// <item>129 Mainland / Homestead (Linden Owned)</item>
        /// <item>131 Linden Homes / Full Region</item>
        /// </list>
        /// </remarks>
        public string ProductSku = string.Empty;

        /// <summary>
        /// Flags indicating which protocols this region supports
        /// </summary>
        public RegionProtocols Protocols;
      

        /// <summary>The current sequence number for packets sent to this
        /// simulator. Must be Interlocked before modifying. Only
        /// useful for applications manipulating sequence numbers</summary>
        public int Sequence;
        
        /// <summary>
        /// A thread-safe dictionary containing avatars in a simulator        
        /// </summary>
        public ConcurrentDictionary<uint, Avatar> ObjectsAvatars = new ConcurrentDictionary<uint, Avatar>();

        /// <summary>
        /// A thread-safe dictionary containing primitives in a simulator
        /// </summary>
        public ConcurrentDictionary<uint, Primitive> ObjectsPrimitives = new ConcurrentDictionary<uint, Primitive>();

        /// <summary>
        /// A thread-safe dictionary which can be used to find the local ID of a specified UUID.
        /// </summary>
        public ConcurrentDictionary<UUID, uint> GlobalToLocalID = new ConcurrentDictionary<UUID, uint>();

        /// <summary>
        /// A thread-safe cache of the most recently received GLTF material override for each
        /// object local ID in this simulator, keyed by local ID. Populated from
        /// <see cref="GenericStreamingMethod.GltfMaterialOverride"/> messages regardless of whether
        /// the object is currently tracked, so an override that arrives before the object's own
        /// update can still be applied once <see cref="ObjectsPrimitives"/> catches up. Mirrors
        /// LLViewerRegion's per-region GLTF override cache in the reference viewer.
        /// </summary>
        public ConcurrentDictionary<uint, GLTFMaterialOverrideCacheEntry> GLTFMaterialOverrides =
            new ConcurrentDictionary<uint, GLTFMaterialOverrideCacheEntry>();

        public readonly TerrainPatch[] Terrain = Array.Empty<TerrainPatch>();

        public readonly Vector2[]? WindSpeeds;

        // Number of terrain patches in X and Y directions (patch size = 16m)
        private readonly int _patchesX;
        private readonly int _patchesY;

        /// <summary>Number of 16m terrain patches across this region's X axis. Only 16 for the
        /// default 256m region size - use this (not a hardcoded 16) to index <see cref="Terrain"/>.</summary>
        public int PatchesX => _patchesX;

        /// <summary>Number of 16m terrain patches across this region's Y axis. Only 16 for the
        /// default 256m region size - use this (not a hardcoded 16) to index <see cref="Terrain"/>.</summary>
        public int PatchesY => _patchesY;

        /// <summary>
        /// Provides access to an internal thread-safe dictionary containing parcel
        /// information found in this simulator
        /// </summary>
        public ConcurrentDictionary<int, Parcel> Parcels
        {
            get
            {
                if (Client?.Settings.Parcel.PoolParcelData == true)
                {
                    var poolParcels = DataPool?.Parcels;
                    if (poolParcels != null) return poolParcels;
                }
                return _Parcels ?? (_Parcels = new ConcurrentDictionary<int, Parcel>());
            }
        }
        private ConcurrentDictionary<int, Parcel>? _Parcels;

        /// <summary>
        /// Provides access to an internal thread-safe multidimensional array containing a x,y grid mapped
        /// to each 64x64 parcel's LocalID.
        /// </summary>
        public int[,] ParcelMap
        {
            get
            {
                lock (_parcelMapLock)
                {
                    if (Client?.Settings.Parcel.PoolParcelData == true)
                    {
                        var pm = DataPool?.ParcelMap;
                        if (pm != null) return pm;
                    }
                    return _parcelMap ?? (_parcelMap = new int[64, 64]);
                }
            }
        }

        /// <summary>
        /// Checks simulator parcel map to make sure it has downloaded all data successfully
        /// </summary>
        /// <returns>true if map is full (contains no 0's)</returns>
        public bool IsParcelMapFull()
        {
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    if (ParcelMap[y, x] == 0)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Is it safe to send agent updates to this sim
        /// AgentMovementComplete message received
        /// </summary>
        public bool AgentMovementComplete;

        #endregion Public Members

        #region Properties

        /// <summary>The IP address and port of the server</summary>
        public IPEndPoint IPEndPoint => remoteEndPoint!;

        /// <summary>Whether there is a working connection to the simulator or 
        /// not</summary>
        public bool Connected => connected;

        /// <summary>AvatarPositions key representing TrackAgent target</summary>
        public UUID PreyID => preyID;

        /// <summary>Indicates if UDP connection to the sim is fully established</summary>
        public bool HandshakeComplete => handshakeComplete;

        /// <summary>
        /// True for the duration of NetworkManager.Connect's "already connected" move-in branch
        /// for this simulator - while a crossing, teleport or login is actively re-verifying and
        /// adopting an existing circuit. ConnectAsync's own handshake-timeout cleanup checks this
        /// (and whether this simulator is CurrentSim) before disconnecting, so a concurrent
        /// move-in that just claimed this circuit is never torn out from under it.
        /// </summary>
        public bool IsBeingMovedInto => isBeingMovedInto;

        #endregion Properties

        #region ILogContext

        string? ILogContext.LogClientName => ((ILogContext?)Client)?.LogClientName;

        /// <summary>The region's name, or its handle until the name is known</summary>
        string? ILogContext.LogRegionName => !string.IsNullOrEmpty(Name) ? Name : Handle.ToString();

        #endregion ILogContext

        #region Internal/Private Members
        /// <summary>Used internally to track sim disconnections</summary>
        internal bool DisconnectCandidate = false;
        /// <summary>Event that is triggered when the simulator successfully
        /// establishes a connection</summary>
        internal ManualResetEventSlim ConnectedEvent = new ManualResetEventSlim(false);
        /// <summary>Whether this sim is currently connected or not. Hooked up
        /// to the property Connected</summary>
        internal bool connected;
        /// <summary>AvatarPositions key representing TrackAgent target</summary>
        internal UUID preyID = UUID.Zero;
        /// <summary>The reliable half of the UDP circuit: sequence numbers, acknowledgements, resends and duplicates</summary>
        private readonly SimulatorCircuit _circuit;
        /// <summary>The reliable half of the UDP circuit to this simulator</summary>
        internal ReliableCircuit Circuit => _circuit;
        /// <summary>Sequence number for pause/resume</summary>
        internal int pauseSerial;
        /// <summary>Indicates if UDP connection to the sim is fully established</summary>
        internal bool handshakeComplete;
        /// <summary>Set by NetworkManager.Connect for the duration of its move-in branch.
        /// Hooked up to the property IsBeingMovedInto</summary>
        internal volatile bool isBeingMovedInto;

        private readonly NetworkManager Network;
        private readonly Queue<long> InBytes;
        private readonly Queue<long> OutBytes;

        
        private CancellationTokenSource? _timerCts;
        private Task? _ackLoopTask;
        private Task? _statsLoopTask;
        private Task? _pingLoopTask;

         // simulator <> parcel LocalID Map
         private int[,]? _parcelMap;
         private readonly object _parcelMapLock = new object();
         public readonly SimulatorDataPool? DataPool;
        internal bool DownloadingParcelMap
        {
            get => Client.Settings.Parcel.PoolParcelData ? (DataPool?.DownloadingParcelMap ?? _DownloadingParcelMap) : _DownloadingParcelMap;
            set
            {
                if (Client.Settings.Parcel.PoolParcelData)
                {
                    if (DataPool != null) DataPool.DownloadingParcelMap = value; else _DownloadingParcelMap = value;
                }
                else
                {
                    _DownloadingParcelMap = value;
                }
            }
        }

        public bool IsEventQueueRunning(bool blockUntilRunning = false)
        {
            if (Caps != null && Caps.IsEventQueueRunning)
                return true;

            if (blockUntilRunning)
            {
                AutoResetEvent queueEvent = new AutoResetEvent(false);
                EventHandler<EventQueueRunningEventArgs> queueCallback =
                    delegate(object? sender, EventQueueRunningEventArgs e)
                    {
                        // Accept notifications for this simulator or the client's current sim
                        if (e?.Simulator == this || e?.Simulator == Client?.Network?.CurrentSim)
                            queueEvent.Set();
                    };

                if (Client?.Network != null)
                    Client.Network.EventQueueRunning += queueCallback;

                try
                {
                    // Exponential backoff: try a few times to start/wait for the event queue
                    int maxAttempts = 4; // 1s, 2s, 4s, 8s = ~15s total max wait
                    int delayMs = 1000;

                    for (int attempt = 0; attempt < maxAttempts; attempt++)
                    {
                        // If either this sim or the current sim already reports running, we're done
                        if ((Caps != null && Caps.IsEventQueueRunning) ||
                            (Client?.Network?.CurrentSim?.Caps != null && Client.Network.CurrentSim.Caps.IsEventQueueRunning))
                        {
                            return true;
                        }

                        // Try to start the event queue on the client's current sim if available
                        try
                        {
                            var curCaps = Client?.Network?.CurrentSim?.Caps;
                            if (curCaps != null)
                            {
                                Logger.Info($"Event queue start requested (attempt {attempt + 1}/{maxAttempts}).", Client);
                                curCaps.EventQueue?.Start();
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Warn("Failed to request EventQueue start: " + ex.Message, ex, Client);
                        }

                        // Wait for the notification or timeout
                        bool signaled = queueEvent.WaitOne(delayMs);
                        if (signaled)
                        {
                            // Event arrived, break out and re-check
                            break;
                        }

                        // Increase delay for next attempt
                        delayMs *= 2;
                    }
                }
                finally
                {
                    try
                    {
                        if (Client?.Network != null)
                            Client.Network.EventQueueRunning -= queueCallback;
                    }
                    catch { }

                    try { queueEvent.Dispose(); } catch { }
                }
            }

            // Final check of both this simulator and the client's current simulator
            if (Caps != null && Caps.IsEventQueueRunning)
                return true;

            if (Client?.Network?.CurrentSim?.Caps != null && Client.Network.CurrentSim.Caps.IsEventQueueRunning)
                return true;

            return false;
        }

        internal bool _DownloadingParcelMap = false;

        private readonly ManualResetEventSlim GotUseCircuitCodeAck = new ManualResetEventSlim(false);
        
        #endregion Internal/Private Members

        // Start periodic background timer tasks (ack, stats, ping)
        private void StartTimerTasks()
        {
            if (_timerCts != null) return;

            _timerCts = new CancellationTokenSource();
            var token = _timerCts.Token;

            // ACK handling loop
            _ackLoopTask = Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        try
                        {
                            using (Logger.BeginClientScope(Client))
                            using (Logger.BeginRegionScope(this))
                            {
                                SendAcks();
                                ResendUnacked();
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error("Error in Ack loop: " + ex.Message, ex, Client);
                        }

                        await Task.Delay(Settings.NetworkTickInterval, token).ConfigureAwait(false);
                    }
                }
                catch (TaskCanceledException) { }
            }, token);

            // Stats loop
            _statsLoopTask = Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        try
                        {
                            using (Logger.BeginClientScope(Client))
                            using (Logger.BeginRegionScope(this))
                            {
                                StatsTimer_Elapsed(null);
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error("Error in Stats loop: " + ex.Message, ex, Client);
                        }

                        await Task.Delay(1000, token).ConfigureAwait(false);
                    }
                }
                catch (TaskCanceledException) { }
            }, token);

            // Ping loop (only if SEND_PINGS enabled)
            if (Client?.Settings?.Packets.SendPings ?? false)
            {
                _pingLoopTask = Task.Run(async () =>
                {
                    try
                    {
                        while (!token.IsCancellationRequested)
                        {
                            try
                            {
                                using (Logger.BeginClientScope(Client))
                                using (Logger.BeginRegionScope(this))
                                {
                                    PingTimer_Elapsed(null);
                                }
                            }
                            catch (Exception ex)
                            {
                                Logger.Error("Error in Ping loop: " + ex.Message, ex, Client);
                            }

                            await Task.Delay(Settings.PingInterval, token).ConfigureAwait(false);
                        }
                    }
                    catch (TaskCanceledException) { }
                }, token);
            }
        }

        private void StopTimerTasks()
        {
            // Backward-compatible synchronous wrapper for the async implementation
            StopTimerTasksAsync().GetAwaiter().GetResult();
        }

        // Async variant that cancels timer token and waits for background tasks to finish with a timeout
        private async Task StopTimerTasksAsync(int timeoutMs = 2000)
        {
            if (_timerCts == null) return;

            try
            {
                _timerCts.Cancel();
            }
            catch (Exception) { }

            var tasksToWait = new List<Task>();
            if (_ackLoopTask != null) tasksToWait.Add(_ackLoopTask);
            if (_statsLoopTask != null) tasksToWait.Add(_statsLoopTask);
            if (_pingLoopTask != null) tasksToWait.Add(_pingLoopTask);

            if (tasksToWait.Count > 0)
            {
                try
                {
                    var all = Task.WhenAll(tasksToWait);
                    var delay = Task.Delay(timeoutMs);

                    var completed = await Task.WhenAny(all, delay).ConfigureAwait(false);
                    if (completed != all)
                    {
                        Logger.Debug($"One or more Simulator timer tasks did not stop within {timeoutMs}ms for {this}", Client);
                    }

                    // Await all to observe exceptions if completed
                    try
                    {
                        await all.ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Exception while awaiting Simulator timer tasks: {ex}", ex, Client);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"Exception while waiting for Simulator timer tasks: {ex}", ex, Client);
                }

                // Observe and log any task exceptions to avoid unobserved exceptions
                foreach (var t in tasksToWait)
                {
                    if (t.IsFaulted && t.Exception != null)
                    {
                        try { Logger.Error($"Simulator timer task faulted: {t.Exception}", t.Exception, Client); } catch { }
                    }
                }
            }

            _ackLoopTask = null;
            _statsLoopTask = null;
            _pingLoopTask = null;

            try { _timerCts.Dispose(); } catch { }
            _timerCts = null;
        }

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="client">Reference to the <see cref="GridClient"/> object</param>
        /// <param name="address">IPEndPoint of the simulator</param>
        /// <param name="handle">Region handle for the simulator</param>
        /// <param name="sizeX">Region size X</param>
        /// <param name="sizeY">Region size Y</param>
        public Simulator(GridClient client, IPEndPoint address, ulong handle, uint sizeX = DefaultRegionSizeX, uint sizeY = DefaultRegionSizeY)
            : base(address)
        {
            Client = client;            
            if (Client.Settings.Parcel.PoolParcelData || Client.Settings.World.CachePrimitives)
            {
                SimulatorDataPool.SimulatorAdd(this);
                DataPool = SimulatorDataPool.GetSimulatorData(Handle);
            }

            Handle = handle;
            Network = Client.Network;
            SizeX = sizeX;
            SizeY = sizeY;
            Stats = new SimStats();
            _circuit = new SimulatorCircuit(this, address, () => (uint)Interlocked.Increment(ref Sequence), Settings.PacketArchiveSize);
            InBytes = new Queue<long>(Client.Settings.Packets.StatsQueueSize);
            OutBytes = new Queue<long>(Client.Settings.Packets.StatsQueueSize);

            if (client.Settings.World.StoreLandPatches)
            {
                _patchesX = Math.Max(1, (int)(sizeX / 16));
                _patchesY = Math.Max(1, (int)(sizeY / 16));
                Terrain = new TerrainPatch[_patchesX * _patchesY];
                WindSpeeds = new Vector2[_patchesX * _patchesY];
            }
            else
            {
                _patchesX = Math.Max(1, (int)(sizeX / 16));
                _patchesY = Math.Max(1, (int)(sizeY / 16));
            }
            // Initialize simulator features helper
            try { Features = new SimulatorFeatures(this); } catch { Features = new SimulatorFeatures(this); }
        }

        /// <summary>
        /// Called when this Simulator object is being destroyed
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;

            StopTimerTasks();
            ConnectedEvent?.Dispose();

            // Force all the CAPS connections closed for this simulator
            Caps?.Disconnect(true);
        }

        /// <summary>
        /// Attempt to connect to this simulator (async variant)
        /// </summary>
        public async Task<bool> ConnectAsync(bool moveToSim)
        {
            handshakeComplete = false;

            if (connected)
            {
                await UseCircuitCodeAsync(true).ConfigureAwait(false);
                if (moveToSim)
                {
                    await Task.Delay(500).ConfigureAwait(false);
                    Client.Self.CompleteAgentMovement(this);
                }
                return true;
            }

            Logger.Info($"Connecting to {this}", Client);

            try
            {
                // Create the UDP connection
                Start();

                // Mark ourselves as connected before firing everything else up
                connected = true;

                // Initiate connection
                await UseCircuitCodeAsync(true).ConfigureAwait(false);

                Stats.SetConnectTime(Environment.TickCount);

                // Move our agent in to the sim to complete the connection
                if (moveToSim)
                {
                    await Task.Delay(500).ConfigureAwait(false);
                    Client.Self.CompleteAgentMovement(this);
                }

                // Wait for handshake event asynchronously
                bool signaled = await WaitHandleAsyncFactory.FromWaitHandle(ConnectedEvent.WaitHandle, TimeSpan.FromMilliseconds(Client.Settings.Timing.LoginTimeout)).ConfigureAwait(false);
                if (!signaled)
                {
                    Logger.Warn($"Giving up waiting for RegionHandshake for {this}", Client);

                    // A crossing, teleport or login may have adopted this exact circuit while we
                    // were waiting (NetworkManager.Connect's "already connected" move-in branch)
                    // and made it CurrentSim - closing it now would break that move. Leave it
                    // connected; from that path's perspective it succeeded even though our own
                    // wait here timed out.
                    if (isBeingMovedInto || this == Client.Network.CurrentSim)
                    {
                        Logger.Info($"{this} became CurrentSim or is being moved into while waiting for RegionHandshake; leaving it connected", Client);
                    }
                    else
                    {
                        // Not useful if we haven't received the RegionHandshake and nothing else
                        // has adopted this circuit in the meantime
                        Client.Network.RemoveSimulator(this);
                        Disconnect(false);
                        return false;
                    }
                }

                // Start periodic background tasks for ACKs, stats and pings
                StartTimerTasks();

                if (Client.Settings.Agent.SendThrottle)
                    Client.Throttle.Set(this);

                if (Client.Settings.Agent.SendUpdates)
                    Client.Self.Movement.SendUpdate(true, this);

                return true;
            }
            catch (Exception e)
            {
                Logger.Error(e.Message, e, Client);
            }

            return false;
        }

        /// <summary>
        /// Backwards-compatible synchronous wrapper
        /// </summary>
        public bool Connect(bool moveToSim)
        {
            return ConnectAsync(moveToSim).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Initiates connection to the simulator (async variant)
        /// </summary>
        public async Task<bool> UseCircuitCodeAsync(bool waitForAck)
        {
            // Send the UseCircuitCode packet to initiate the connection
            UseCircuitCodePacket use = new UseCircuitCodePacket
            {
                CircuitCode =
                {
                    Code = Network.CircuitCode,
                    ID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID
                }
            };

            if (waitForAck)
            {
                GotUseCircuitCodeAck.Reset();
            }

            // Send the initial packet out
            SendPacket(use);

            if (waitForAck)
            {
                bool signaled = await WaitHandleAsyncFactory.FromWaitHandle(GotUseCircuitCodeAck.WaitHandle, TimeSpan.FromMilliseconds(Client.Settings.Timing.LoginTimeout)).ConfigureAwait(false);
                if (!signaled)
                {
                    Logger.Error("Failed to get ACK for UseCircuitCode packet", Client);
                }
                return signaled;
            }

            return true;
        }

        /// <summary>
        /// Backwards-compatible synchronous wrapper
        /// </summary>
        public void UseCircuitCode(bool waitForAck)
        {
            // Prefer async implementation while preserving synchronous behavior
            try
            {
                bool signaled = UseCircuitCodeAsync(waitForAck).GetAwaiter().GetResult();
                if (waitForAck && !signaled)
                {
                    Logger.Error("Failed to get ACK for UseCircuitCode packet", Client);
                }
            }
            catch (Exception e)
            {
                Logger.Error(e.Message, e, Client);
            }
        }

        public void SetSeedCaps(Uri? seedcaps, bool changedSim = false)
        {
            if (Caps != null)
            {
                if (Caps._SeedCapsURI == seedcaps && !changedSim) return;

                // Moving in to a neighbor we already have a child agent in: its caps and event queue are
                // already running for the same seed (the Second Life viewer ignores a duplicate seed)
                if (Caps._SeedCapsURI == seedcaps && Client.Settings.Agent.FastRegionCrossing && Client.Self.IsCrossingRegion)
                {
                    Logger.Debug($"Seed capability for {Name} is unchanged; keeping its capabilities", Client);
                    return;
                }

                Logger.Warn("Unexpected change of seed capability", Client);
                Caps.Disconnect(true);
                Caps = null;
            }

            // Connect to the CAPS system
            if (seedcaps != null)
            {
                Caps = new Caps(this, seedcaps);
            }
            else
            {
                Logger.Error("Setting up a sim without valid http capabilities", Client);
            }
        }

        /// <summary>
        /// Disconnect from this simulator
        /// </summary>
        public void Disconnect(bool sendCloseCircuit)
        {
            DisconnectCandidate = false;

            if (!connected) return;

            connected = false;

            // Log how long each step takes, to tell which one it is should a disconnect not finish
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            void Step(string what) => Logger.Debug($"Disconnecting {this}: {what} ({stopwatch.ElapsedMilliseconds} ms)", Client);

            // Stop background timer tasks
            StopTimerTasks();
            Step("timer tasks stopped");

            // Kill the current CAPS system
            if (Caps != null)
            {
                Caps.Disconnect(true);
                Caps = null;
                Step("capabilities closed");
            }

            if (sendCloseCircuit)
            {
                // Try to send the CloseCircuit notice
                if (remoteEndPoint != null)
                {
                    CloseCircuitPacket close = new CloseCircuitPacket();
                    UDPPacketBuffer buf = new UDPPacketBuffer(remoteEndPoint);
                    byte[] data = close.ToBytes();
                    buf.CopyFrom(data);
                    buf.DataLength = data.Length;

                    AsyncBeginSend(buf);
                    Step("CloseCircuit sent");
                }
                else
                {
                    Logger.Warn("Cannot send CloseCircuit: remote endpoint is not set", Client);
                }
            }

            if (Client.Settings.Parcel.PoolParcelData || Client.Settings.World.CachePrimitives)
            {
                SimulatorDataPool.SimulatorRelease(this);
                Step("simulator data released");
            }

            // Shut the socket communication down
            Stop();
            Step("socket closed");
        }

        /// <summary>
        /// Instructs the simulator to stop sending update (and possibly other) packets
        /// </summary>
        public void Pause()
        {
            AgentPausePacket pause = new AgentPausePacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID,
                    SerialNum = (uint) Interlocked.Exchange(ref pauseSerial, pauseSerial + 1)
                }
            };

            Client.Network.SendPacket(pause, this);
        }

        /// <summary>
        /// Instructs the simulator to resume sending update packets (unpause)
        /// </summary>
        public void Resume()
        {
            AgentResumePacket resume = new AgentResumePacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID,
                    SerialNum = (uint) Interlocked.Exchange(ref pauseSerial, pauseSerial + 1)
                }
            };

            Client.Network.SendPacket(resume, this);
        }

        /// <summary>
        /// Retrieve the terrain height at a given coordinate
        /// </summary>
        /// <param name="x">Sim X coordinate, valid range is from 0 to 255</param>
        /// <param name="y">Sim Y coordinate, valid range is from 0 to 255</param>
        /// <param name="height">The terrain height at the given point if the
        /// lookup was successful, otherwise 0.0f</param>
        /// <returns>True if the lookup was successful, otherwise false</returns>
        public bool TerrainHeightAtPoint(int x, int y, out float height)
        {
            if (Terrain != null && x >= 0 && x < SizeX && y >= 0 && y < SizeY)
            {
                int patchX = x / 16;
                int patchY = y / 16;
                x %= 16;
                y %= 16;

                TerrainPatch patch = Terrain[patchY * _patchesX + patchX];
                 if (patch != null)
                 {
                     height = patch.Data[y * 16 + x];
                     return true;
                 }
             }

             height = 0.0f;
             return false;
         }

        #region Packet Sending

        /// <summary>
        /// Sends a packet
        /// </summary>
        /// <param name="packet">Packet to be sent</param>
        public void SendPacket(Packet packet) => _circuit.SendPacket(packet);

        public void SendPacketData(byte[] data, int dataLength, PacketType type, bool doZerocode) =>
            _circuit.SendPacketData(data, dataLength, type, doZerocode);

        internal void SendPacketFinal(NetworkManager.OutgoingPacket outgoingPacket)
        {
            using (Logger.BeginClientScope(Client))
            using (Logger.BeginRegionScope(this))
            {
                _circuit.SendFinal(outgoingPacket);
            }
        }

        /// <summary>
        ///
        /// </summary>
        public void SendPing()
        {
            uint oldestUnacked = _circuit.OldestUnacked;
            StartPingCheckPacket ping = new StartPingCheckPacket
            {
                PingID =
                {
                    PingID = (byte)Stats.GetAndIncrementLastPingID(),
                    // With nothing unacknowledged the viewer sends the number of the last packet it sent
                    OldestUnacked = oldestUnacked != 0 ? oldestUnacked : (uint)Sequence
                },
                Header = {Reliable = false}
            };
            SendPacket(ping);
            Stats.SetLastPingSent(Environment.TickCount);
        }

        #endregion Packet Sending

        /// <summary>
        /// Returns Simulator Name as a String
        /// </summary>
        /// <returns>Simulator name as String</returns>
        public override string ToString()
        {
            return !string.IsNullOrEmpty(Name)
                ? $"{Name} ({remoteEndPoint})"
                : $"({remoteEndPoint})";
        }

        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public override int GetHashCode()
        {
            return Handle.GetHashCode();
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="obj"></param>
        /// <returns></returns>
        public override bool Equals(object? obj)
        {
            Simulator? sim = obj as Simulator;
            if (sim is null) return false;
            if (remoteEndPoint == null || sim.remoteEndPoint == null) return false;
            return remoteEndPoint.Equals(sim.remoteEndPoint);
        }

        public static bool operator ==(Simulator? lhs, Simulator? rhs)
        {
            // If both are null, or both are same instance, return true
            if (ReferenceEquals(lhs, rhs))
            {
                return true;
            }

            // If one is null, but not both, return false.
            if (lhs is null || rhs is null)
            {
                return false;
            }

            if (lhs.remoteEndPoint == null || rhs.remoteEndPoint == null) return false;
            return lhs.remoteEndPoint.Equals(rhs.remoteEndPoint);
        }

        public static bool operator !=(Simulator? lhs, Simulator? rhs)
        {
            return !(lhs == rhs);
        }

        protected override IPAddress BindAddress => Settings.BindAddress;

        protected override int ReceiveQueueCapacity => Settings.UdpReceiveQueueCapacity;

        protected override int SocketReceiveBufferSize => Settings.UdpSocketReceiveBuffer;

        protected override void PacketReceived(UDPPacketBuffer buffer)
        {
            using (Logger.BeginClientScope(Client))
            using (Logger.BeginRegionScope(this))
            {
                // Check if this packet came from the server we expected it to come from
                if (remoteEndPoint == null || !remoteEndPoint.Address.Equals(((IPEndPoint)buffer.RemoteEndPoint).Address))
                {
                    Logger.Warn($"Received {buffer.DataLength} bytes of data from unrecognized source {(IPEndPoint)buffer.RemoteEndPoint}", Client);
                    return;
                }

                // Update the disconnect flag so this sim doesn't time out
                DisconnectCandidate = false;

                // Decode it, take the acknowledgements out of it, acknowledge it and drop it if it is a duplicate
                Packet? packet = _circuit.Receive(buffer);
                if (packet == null) return;

                var incomingPacket = new NetworkManager.IncomingPacket
                {
                    Simulator = this,
                    Packet = packet
                };

                Network.EnqueueIncoming(incomingPacket);

                if (Client.Settings.Packets.TrackUtilization)
                {
                    Client.Stats.Update(packet.Type.ToString(), LibreMetaverse.Stats.Type.Packet, 0, packet.Length);
                }
            }
        }

        protected override void PacketSent(UDPPacketBuffer buffer, int bytesSent)
        {
            // Stats tracking
            Stats.AddSentBytes(bytesSent);
            Stats.IncrementSentPackets();

            Client.Network.RaisePacketSentEvent(buffer.Data, bytesSent, this);
        }

        protected override void OnPacketDropped() => Stats.IncrementDroppedPackets();

        /// <summary>
        /// Sends out pending acknowledgments
        /// </summary>
        /// <returns>Number of ACKs sent</returns>
        internal int SendAcks() => _circuit.SendAcks();

        /// <summary>
        /// Resend unacknowledged packets
        /// </summary>
        internal void ResendUnacked() => _circuit.ResendUnacked();

        private void AckTimer_Elapsed(object obj)
        {
            // This method is retained for compatibility with existing code paths.
            SendAcks();
            ResendUnacked();
        }

        /// <summary>
        /// The circuit of this simulator, with the client's settings and statistics behind it
        /// </summary>
        private sealed class SimulatorCircuit : ReliableCircuit
        {
            private readonly Simulator _sim;

            public SimulatorCircuit(Simulator sim, IPEndPoint remote, Func<uint> nextSequence, int archiveSize)
                : base(remote, sim.AsyncBeginSend, nextSequence, archiveSize, sim)
            {
                _sim = sim;
            }

            protected override int ResendTimeout => _sim.Client.Settings.Timing.ResendTimeout;
            protected override int MaxResendCount => _sim.Client.Settings.Packets.MaxResendCount;
            protected override int MaxPendingAcks => _sim.Client.Settings.Packets.MaxPendingAcks;
            protected override bool LogResends => _sim.Client.Settings.Logging.LogResends;

            protected override OutgoingDatagram CreateDatagram(UDPPacketBuffer buffer, PacketType type) =>
                new NetworkManager.OutgoingPacket(_sim, buffer, type);

            protected override bool TryQueue(OutgoingDatagram datagram)
            {
                // Everything but acks and logout goes through the queue, when the client's outgoing packets are throttled
                if (!_sim.Client.Settings.Packets.ThrottleOutgoing) return false;

                _sim.Network.EnqueueOutgoing((NetworkManager.OutgoingPacket)datagram);
                return true;
            }

            protected override void OnPacketPrepared(PacketType type, int dataLength)
            {
                if (_sim.Client.Settings.Packets.TrackUtilization)
                {
                    _sim.Client.Stats.Update(type.ToString(), LibreMetaverse.Stats.Type.Packet, dataLength, 0);
                }
            }

            protected override void OnDatagramReceived(int bytes, Packet packet)
            {
                _sim.Stats.AddRecvBytes(bytes);
                _sim.Stats.IncrementRecvPackets();

                if (packet.Header.Resent)
                    _sim.Stats.IncrementReceivedResends();
            }

            protected override void OnResent(OutgoingDatagram datagram) => _sim.Stats.IncrementResentPackets();

            protected override void OnAcknowledged(OutgoingDatagram datagram)
            {
                if (datagram.Type == PacketType.UseCircuitCode)
                    _sim.GotUseCircuitCodeAck.Set();
            }
        }

        private void StatsTimer_Elapsed(object? obj)
        {
            long old_in = 0, old_out = 0;
            var recv = Stats.GetRecvBytes();
            var sent = Stats.GetSentBytes();

            if (InBytes.Count >= Client.Settings.Packets.StatsQueueSize)
                old_in = InBytes.Dequeue();
            if (OutBytes.Count >= Client.Settings.Packets.StatsQueueSize)
                old_out = OutBytes.Dequeue();

            InBytes.Enqueue(recv);
            OutBytes.Enqueue(sent);

            if (old_in > 0 && old_out > 0)
            {
                Stats.SetIncomingBPS((int)(recv - old_in) / Client.Settings.Packets.StatsQueueSize);
                Stats.SetOutgoingBPS((int)(sent - old_out) / Client.Settings.Packets.StatsQueueSize);
                //Client.Log("Incoming: " + IncomingBPS + " Out: " + OutgoingBPS +
                //    " Lag: " + LastLag + " Pings: " + ReceivedPongs +
                //    "/" + SentPings, LogLevel.Debug); 
            }
        }

        private void PingTimer_Elapsed(object? obj)
        {
            SendPing();
            Stats.IncrementSentPings();
        }
    }

    public class SimulatorDataPool
    {
        private static CancellationTokenSource? InactiveSimReaperCts;
        private static Task? InactiveSimReaperTask;

        private static async Task InactiveSimReaperLoop(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        lock (SimulatorDataPools)
                        {
                            int simTimeout = Settings.SimulatorPoolTimeout;
                            var reap = (from pool in SimulatorDataPools.Values
                                        where pool.InactiveSince != DateTime.MaxValue
                                              && pool.InactiveSince.AddMilliseconds(simTimeout) < DateTime.Now
                                        select pool.Handle).ToList();
                            foreach (var hndl in reap)
                            {
                                SimulatorDataPools.Remove(hndl);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        try { Logger.Error($"InactiveSimReaperLoop exception", ex); } catch { }
                    }

                    await Task.Delay(TimeSpan.FromMinutes(3), token).ConfigureAwait(false);
                }
            }
            catch (TaskCanceledException) { }
            catch (Exception ex)
            {
                try { Logger.Error($"InactiveSimReaperLoop fatal exception", ex); } catch { }
            }
        }

         public static void SimulatorAdd(Simulator sim)
         {
            lock (SimulatorDataPools)
            {
                if (InactiveSimReaperCts == null)
                {
                    InactiveSimReaperCts = new CancellationTokenSource();
                    InactiveSimReaperTask = Task.Run(() => InactiveSimReaperLoop(InactiveSimReaperCts.Token));
                }
                var pool = GetSimulatorData(sim.Handle);
                if (pool.ActiveClients < 1) pool.ActiveClients = 1; else pool.ActiveClients++;
                pool.InactiveSince = DateTime.MaxValue;
            }
         }
         public static void SimulatorRelease(Simulator sim)
         {
             var hndl = sim.Handle;
             lock (SimulatorDataPools)
             {
                 SimulatorDataPool dataPool = GetSimulatorData(hndl);
                 dataPool.ActiveClients--;
                 if (dataPool.ActiveClients <= 0)
                 {
                     dataPool.InactiveSince = DateTime.Now;
                 }
             }
         }
        
        // Optional: allow explicit shutdown of the reaper (not currently called)
        public static void ShutdownReaper()
        {
            lock (SimulatorDataPools)
            {
                try
                {
                    InactiveSimReaperCts?.Cancel();
                }
                catch { }
                InactiveSimReaperCts = null;
                InactiveSimReaperTask = null;
            }
        }

        public static Dictionary<ulong, SimulatorDataPool> SimulatorDataPools = new Dictionary<ulong, SimulatorDataPool>();

        /// <summary>
        /// Simulator handle
        /// </summary>
        public readonly ulong Handle;
        /// <summary>
        /// Number of GridClients using this datapool
        /// </summary>
        public int ActiveClients;
        /// <summary>
        /// Time that the last client disconnected from the simulator
        /// </summary>
        public DateTime InactiveSince = DateTime.MaxValue;

        #region Pooled Items
        /// <summary>
        /// The cache of prims used and unused in this simulator
        /// </summary>
        public Dictionary<uint, Primitive> PrimCache = new Dictionary<uint, Primitive>();

        /// <summary>
        /// Shared parcel info only when POOL_PARCEL_DATA == true
        /// </summary>
        public ConcurrentDictionary<int, Parcel> Parcels = new ConcurrentDictionary<int, Parcel>();
        public int[,] ParcelMap = new int[64, 64];
        public bool DownloadingParcelMap = false;

        #endregion Pooled Items

        private SimulatorDataPool(ulong hndl)
        {
            this.Handle = hndl;
        }

        public static SimulatorDataPool GetSimulatorData(ulong hndl)
        {
            SimulatorDataPool? dict;
            lock (SimulatorDataPools)
            {
                if (!SimulatorDataPools.TryGetValue(hndl, out dict))
                {
                    dict = SimulatorDataPools[hndl] = new SimulatorDataPool(hndl);
                }
            }
            return dict;
        }
        #region Factories
        internal Primitive MakePrimitive(uint localID)
        {
            var dict = PrimCache;
            lock (dict)
            {
                if (!dict.TryGetValue(localID, out var prim) || prim.IsAttachment)
                {
                    dict[localID] = prim = new Primitive { RegionHandle = Handle, LocalID = localID };
                }
                return prim;
            }
        }

        internal bool NeedsRequest(uint localID, uint crc32)
        {
            var dict = PrimCache;
            lock (dict)
            {
                return !dict.TryGetValue(localID, out var prim) || prim.CRC != crc32;
            }
        }
        #endregion Factories

        internal void ReleasePrims(List<uint> removePrims)
        {
            lock (PrimCache)
            {
                foreach (var u in removePrims)
                {
                    if (PrimCache.TryGetValue(u, out var prim)) prim.ActiveClients--;
                }
            }
        }
    }
}

