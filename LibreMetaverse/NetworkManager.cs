/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * Copyright (c) 2022-2025, Sjofn, LLC.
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
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Channels;
using System.Threading.Tasks;
using LibreMetaverse.Packets;
using LibreMetaverse.Interfaces;
using LibreMetaverse.Messages.Linden;

namespace LibreMetaverse
{
    /// <summary>
    /// NetworkManager is responsible for managing the network layer of 
    /// LibreMetaverse. It tracks all the server connections, serializes 
    /// outgoing traffic and deserializes incoming traffic, and provides
    /// instances of delegates for network-related events.
    /// </summary>
    public partial class NetworkManager
    {
        #region Enums

        /// <summary>
        /// Explains why a simulator or the grid disconnected from us
        /// </summary>
        public enum DisconnectType
        {
            /// <summary>The client requested the logout or simulator disconnect</summary>
            ClientInitiated,
            /// <summary>The server notified us that it is disconnecting</summary>
            ServerInitiated,
            /// <summary>Either a socket was closed or network traffic timed out</summary>
            NetworkTimeout,
            /// <summary>The last active simulator shut down</summary>
            SimShutdown
        }

        #endregion Enums

        #region Structs

        /// <summary>
        /// Holds a simulator reference and a decoded packet, these structs are put in
        /// the packet inbox for event handling
        /// </summary>
        public class IncomingPacket
        {
            /// <summary>Reference to the simulator that this packet came from</summary>
            public Simulator? Simulator;

            /// <summary>Packet that needs to be processed</summary>
            public Packet? Packet;
        }
        
        /// <summary>
        /// Holds a simulator reference and a serialized packet, these structs are put in
        /// the packet outbox for sending
        /// </summary>
        public class OutgoingPacket : OutgoingDatagram
        {
            /// <summary>Reference to the simulator this packet is destined for</summary>
            public readonly Simulator Simulator;

            public OutgoingPacket(Simulator simulator, UDPPacketBuffer buffer, PacketType type) : base(buffer, type)
            {
                Simulator = simulator;
            }
        }

        #endregion Structs

        #region Delegates

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<PacketSentEventArgs>? m_PacketSent;

        ///<summary>Raises the PacketSent Event</summary>
        /// <param name="e">A PacketSentEventArgs object containing
        /// the data sent from the simulator</param>
        protected virtual void OnPacketSent(PacketSentEventArgs e)
        {
            EventHandler<PacketSentEventArgs>? handler = m_PacketSent;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_PacketSentLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<PacketSentEventArgs> PacketSent
        {
            add { lock (m_PacketSentLock) { m_PacketSent += value; } }
            remove { lock (m_PacketSentLock) { m_PacketSent -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<LoggedOutEventArgs>? m_LoggedOut;

        ///<summary>Raises the LoggedOut Event</summary>
        /// <param name="e">A LoggedOutEventArgs object containing
        /// the data sent from the simulator</param>
        protected virtual void OnLoggedOut(LoggedOutEventArgs e)
        {
            EventHandler<LoggedOutEventArgs>? handler = m_LoggedOut;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_LoggedOutLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<LoggedOutEventArgs> LoggedOut
        {
            add { lock (m_LoggedOutLock) { m_LoggedOut += value; } }
            remove { lock (m_LoggedOutLock) { m_LoggedOut -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<SimConnectingEventArgs>? m_SimConnecting;

        ///<summary>Raises the SimConnecting Event</summary>
        /// <param name="e">A SimConnectingEventArgs object containing the packet data</param>
        protected virtual void OnSimConnecting(SimConnectingEventArgs e)
        {
            EventHandler<SimConnectingEventArgs>? handler = m_SimConnecting;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_SimConnectingLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<SimConnectingEventArgs> SimConnecting
        {
            add { lock (m_SimConnectingLock) { m_SimConnecting += value; } }
            remove { lock (m_SimConnectingLock) { m_SimConnecting -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<SimConnectedEventArgs>? m_SimConnected;

        ///<summary>Raises the SimConnected Event</summary>
        /// <param name="e">A SimConnectedEventArgs object containing the data sent from the simulator</param>
        protected virtual void OnSimConnected(SimConnectedEventArgs e)
        {
            EventHandler<SimConnectedEventArgs>? handler = m_SimConnected;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_SimConnectedLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<SimConnectedEventArgs> SimConnected
        {
            add { lock (m_SimConnectedLock) { m_SimConnected += value; } }
            remove { lock (m_SimConnectedLock) { m_SimConnected -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<SimDisconnectedEventArgs>? m_SimDisconnected;

        ///<summary>Raises the SimDisconnected Event</summary>
        /// <param name="e">A SimDisconnectedEventArgs object containing the packet data</param>
        protected virtual void OnSimDisconnected(SimDisconnectedEventArgs e)
        {
            EventHandler<SimDisconnectedEventArgs>? handler = m_SimDisconnected;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_SimDisconnectedLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<SimDisconnectedEventArgs> SimDisconnected
        {
            add { lock (m_SimDisconnectedLock) { m_SimDisconnected += value; } }
            remove { lock (m_SimDisconnectedLock) { m_SimDisconnected -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<DisconnectedEventArgs>? m_Disconnected;

        ///<summary>Raises the Disconnected Event</summary>
        /// <param name="e">A DisconnectedEventArgs object containing the packet data</param>
        protected virtual void OnDisconnected(DisconnectedEventArgs e)
        {
            EventHandler<DisconnectedEventArgs>? handler = m_Disconnected;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_DisconnectedLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<DisconnectedEventArgs> Disconnected
        {
            add { lock (m_DisconnectedLock) { m_Disconnected += value; } }
            remove { lock (m_DisconnectedLock) { m_Disconnected -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<SimChangedEventArgs>? m_SimChanged;

        ///<summary>Raises the SimChanged Event</summary>
        /// <param name="e">A SimChangedEventArgs object</param>
        protected virtual void OnSimChanged(SimChangedEventArgs e)
        {
            EventHandler<SimChangedEventArgs>? handler = m_SimChanged;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_SimChangedLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<SimChangedEventArgs> SimChanged
        {
            add { lock (m_SimChangedLock) { m_SimChanged += value; } }
            remove { lock (m_SimChangedLock) { m_SimChanged -= value; } }
        }

        /// <summary>The event subscribers, null if no subscribers</summary>
        private EventHandler<EventQueueRunningEventArgs>? m_EventQueueRunning;

        ///<summary>Raises the EventQueueRunning Event</summary>
        /// <param name="e">A EventQueueRunningEventArgs object containing the simulator</param>
        protected virtual void OnEventQueueRunning(EventQueueRunningEventArgs e)
        {
            EventHandler<EventQueueRunningEventArgs>? handler = m_EventQueueRunning;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EventQueueRunningLock = new object();

        /// <summary>Raised when the simulator sends us data containing
        /// ...</summary>
        public event EventHandler<EventQueueRunningEventArgs> EventQueueRunning
        {
            add { lock (m_EventQueueRunningLock) { m_EventQueueRunning += value; } }
            remove { lock (m_EventQueueRunningLock) { m_EventQueueRunning -= value; } }
        }

        private EventHandler<GenericStreamingMessageEventArgs>? m_GenericStreamingMessage;

        ///<summary>Raises the GenericStreamingMessage Event</summary>
        /// <param name="e">A GenericStreamingMessageEventArgs object containing the data sent from the simulator</param>
        protected virtual void OnGenericStreamingMessage(GenericStreamingMessageEventArgs e)
        {
            EventHandler<GenericStreamingMessageEventArgs>? handler = m_GenericStreamingMessage;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_GenericStreamingMessageLock = new object();

        /// <summary>Raised when the simulator sends a GenericStreamingMessage packet.
        /// Currently used for GLTF PBR material override data
        /// (<see cref="GenericStreamingMethod.GltfMaterialOverride"/>); future simulator
        /// versions may introduce additional method IDs.
        /// Corresponds to process_generic_streaming_message in the SL C++ viewer.</summary>
        public event EventHandler<GenericStreamingMessageEventArgs> GenericStreamingMessage
        {
            add { lock (m_GenericStreamingMessageLock) { m_GenericStreamingMessage += value; } }
            remove { lock (m_GenericStreamingMessageLock) { m_GenericStreamingMessage -= value; } }
        }

        #endregion Delegates

        #region Properties

        /// <summary>Unique identifier associated with our connections to
        /// simulators</summary>
        public uint CircuitCode { get; set; }

        /// <summary>The simulator that the logged in avatar is currently
        /// occupying</summary>
        public Simulator? CurrentSim { get; set; }

        /// <summary>Shows whether the network layer is logged in to the
        /// grid or not</summary>
        public bool Connected { get; private set; }

        /// <summary>Number of packets in the incoming queue</summary>
        public int InboxCount => _packetInboxCount;

        /// <summary>Number of packets in the outgoing queue</summary>
        public int OutboxCount => _packetOutboxCount;

        #endregion Properties

        /// <summary>All simulators we are currently connected to</summary>
        public List<Simulator> Simulators = new List<Simulator>();
        private readonly ReaderWriterLockSlim _simulatorsLock = new ReaderWriterLockSlim();

        /// <summary>Handlers for incoming capability events</summary>
        internal CapsEventDictionary CapsEvents;
        /// <summary>Handlers for incoming packets</summary>
        internal PacketEventDictionary PacketEvents;

        /// <summary>Incoming packets that are awaiting handling</summary>
        private Channel<IncomingPacket>? _packetInbox;

        private int _packetInboxCount = 0;

        /// <summary>Outgoing packets that are awaiting handling</summary>
        private Channel<OutgoingPacket>? _packetOutbox;
        
        private int _packetOutboxCount = 0;

        // Cancellation and background task tracking for inbox/outbox processors
        private CancellationTokenSource? _cts;
        private Task? _incomingProcessorTask;
        private Task? _outgoingProcessorTask;

        // Per-category token-bucket throttle for outgoing UDP packets.
        private UdpThrottle? _udpThrottle;

        private readonly GridClient Client;
        private Timer? DisconnectTimer;

        private long lastPacketWarning = 0;

        private System.Timers.Timer? logoutReplyTimeout;

        /// <summary>
        /// Default constructor
        /// </summary>
        /// <param name="client">Reference to the GridClient object</param>
        public NetworkManager(GridClient client)
        {
            Client = client;

            PacketEvents = new PacketEventDictionary(client);
            CapsEvents = new CapsEventDictionary(client);

            // Register internal CAPS callbacks
            RegisterEventCallback("EnableSimulator", EnableSimulatorHandler);

            // Register the internal callbacks
            RegisterCallback(PacketType.RegionHandshake, RegionHandshakeHandler);
            RegisterCallback(PacketType.StartPingCheck, StartPingCheckHandler, false);
            RegisterCallback(PacketType.DisableSimulator, DisableSimulatorHandler);
            RegisterCallback(PacketType.KickUser, KickUserHandler);
            RegisterCallback(PacketType.LogoutReply, LogoutReplyHandler);
            RegisterCallback(PacketType.CompletePingCheck, CompletePingCheckHandler, false);
            RegisterCallback(PacketType.SimStats, SimStatsHandler, false);
            RegisterCallback(PacketType.GenericMessage, GenericMessageHandler);
            RegisterCallback(PacketType.GenericStreamingMessage, GenericStreamingMessageHandler);
        }

        private void GenericMessageHandler(object? sender, PacketReceivedEventArgs e)
        {
            if (!(e.Packet is GenericMessagePacket message))
                return;

            var method = Utils.BytesToString(message.MethodData.Method);
            Logger.Info("Received Unhandled Generic Message: " + method, Client);
        }

        private void GenericStreamingMessageHandler(object? sender, PacketReceivedEventArgs e)
        {
            if (!(e.Packet is GenericStreamingMessagePacket packet)) return;
            OnGenericStreamingMessage(new GenericStreamingMessageEventArgs(
                e.Simulator,
                (GenericStreamingMethod)packet.MethodData.Method,
                packet.DataBlock.Data));
        }

        /// <summary>
        /// Register an event handler for a packet. This is a low level event
        /// interface and should only be used if you are doing something not
        /// supported in the library
        /// </summary>
        /// <param name="type">Packet type to trigger events for</param>
        /// <param name="callback">Callback to fire when a packet of this type
        /// is received</param>
        public void RegisterCallback(PacketType type, EventHandler<PacketReceivedEventArgs> callback)
        {
            RegisterCallback(type, callback, true);
        }

        /// <summary>
        /// Register an event handler for a packet. This is a low level event
        /// interface and should only be used if you are doing something not
        /// supported in the library
        /// </summary>
        /// <param name="type">Packet type to trigger events for</param>
        /// <param name="callback">Callback to fire when a packet of this type
        /// is received</param>
        /// <param name="isAsync">True if the callback should be ran 
        /// asynchronously. Only set this to false (synchronous for callbacks 
        /// that will always complete quickly)</param>
        /// <remarks>If any callback for a packet type is marked as 
        /// asynchronous, all callbacks for that packet type will be fired
        /// asynchronously</remarks>
        public void RegisterCallback(PacketType type, EventHandler<PacketReceivedEventArgs> callback, bool isAsync)
        {
            PacketEvents.RegisterEvent(type, callback, isAsync);
        }

        /// <summary>
        /// Unregister an event handler for a packet. This is a low level event
        /// interface and should only be used if you are doing something not 
        /// supported in the library
        /// </summary>
        /// <param name="type">Packet type this callback is registered with</param>
        /// <param name="callback">Callback to stop firing events for</param>
        public void UnregisterCallback(PacketType type, EventHandler<PacketReceivedEventArgs> callback)
        {
            PacketEvents.UnregisterEvent(type, callback);
        }

        /// <summary>
        /// Register a CAPS event handler. This is a low level event interface
        /// and should only be used if you are doing something not supported in
        /// the library
        /// </summary>
        /// <param name="capsEvent">Name of the CAPS event to register a handler for</param>
        /// <param name="callback">Callback to fire when a CAPS event is received</param>
        public void RegisterEventCallback(string capsEvent, Caps.EventQueueCallback callback)
        {
            CapsEvents.RegisterEvent(capsEvent, callback);
        }

        /// <summary>
        /// Unregister a CAPS event handler. This is a low level event interface
        /// and should only be used if you are doing something not supported in
        /// the library
        /// </summary>
        /// <param name="capsEvent">Name of the CAPS event this callback is
        /// registered with</param>
        /// <param name="callback">Callback to stop firing events for</param>
        public void UnregisterEventCallback(string capsEvent, Caps.EventQueueCallback callback)
        {
            CapsEvents.UnregisterEvent(capsEvent, callback);
        }

        /// <summary>
        /// Send a packet to the simulator the avatar is currently occupying
        /// </summary>
        /// <param name="packet">Packet to send</param>
        public void SendPacket(Packet packet)
        {
            SendPacket(packet, CurrentSim);
        }

        /// <summary>
        /// Send a packet to a specified simulator
        /// </summary>
        /// <param name="packet">Packet to send</param>
        /// <param name="simulator">Simulator to send the packet to</param>
        public void SendPacket(Packet packet, Simulator? simulator)
        {
            if (simulator == null && Client.Network.Simulators.Count >= 1)
            {
                Logger.DebugLog("simulator object was null, using first found connected simulator", Client);
                simulator = Client.Network.Simulators[0];
            }
            if (simulator != null)
            {
                simulator.SendPacket(packet);
            }
            else
            {
                NetworkInvalidWarning("simulator", "SendPacket");
            }
        }

        /// <summary>
        /// Add a packet to the Inbox queue to process
        /// </summary>
        /// <param name="packet">Incoming packet to process</param>
        public void EnqueueIncoming(IncomingPacket packet)
        {
            if (_packetInbox != null)
            {
                if (_packetInbox.Writer.TryWrite(packet))
                    Interlocked.Increment(ref _packetInboxCount);
            }
            else
            {
                NetworkInvalidWarning("_packetInbox", "EnqueueIncoming");
            }
        }

        /// <summary>
        /// adds a debug message when you try to access a network item
        /// while they are still null
        /// </summary>
        /// <param name="source">what</param>
        /// <param name="function">where</param>
        protected void NetworkInvalidWarning(string source,string function)
        {
            long now = DateTimeOffset.Now.ToUnixTimeSeconds();
            long dif = now - lastPacketWarning;
            if (dif <= 10) { return; }

            lastPacketWarning = now;
            Logger.Debug(source+" is null (Are we disconnected?) - from: " + function);
        }
        
        /// <summary>
        /// Add a packet to the Inbox queue to process
        /// </summary>
        /// <param name="packet">Incoming packet to process</param>
        public void EnqueueOutgoing(OutgoingPacket packet)
        {
            if (_packetOutbox == null)
            {
                NetworkInvalidWarning("_packetOutbox", "EnqueueOutgoing");
                return;
            }
            
            if (_packetOutbox.Writer.TryWrite(packet))
            {
                Interlocked.Increment(ref _packetOutboxCount);
            }

        }

        /// <summary>
        /// Update the outgoing UDP throttle rates to match the supplied AgentThrottle values.
        /// Called automatically by AgentThrottle.Set().
        /// </summary>
        internal void UpdateUdpThrottle(AgentThrottle throttle)
        {
            _udpThrottle?.Update(throttle);
        }

        /// <summary>
        /// Connect to simulator assuming legacy region size
        /// </summary>
        /// <param name="ip">IP address to connect to</param>
        /// <param name="port">Port to connect to</param>
        /// <param name="handle"></param>
        /// <param name="setDefault"></param>
        /// <param name="seedcaps"></param>
        /// <returns></returns>
        public Simulator? Connect(IPAddress ip, ushort port, ulong handle, bool setDefault, Uri? seedcaps)
        {
            return Connect(ip, port, handle, setDefault, seedcaps, RegionDefaults.SizeX, RegionDefaults.SizeY);
        }
        /// <summary>
        /// Connect to a simulator
        /// </summary>
        /// <param name="ip">IP address to connect to</param>
        /// <param name="port">Port to connect to</param>
        /// <param name="handle">Handle for this simulator, to identify its
        /// location in the grid</param>
        /// <param name="setDefault">Whether to set CurrentSim to this new
        /// connection, use this if the avatar is moving in to this simulator</param>
        /// <param name="seedcaps">URL of the capabilities server to use for
        /// this sim connection</param>
        /// <param name="sizeX">Size of the region in X meters</param>
        /// <param name="sizeY">Size of the region in Y meters</param>
        /// <returns>A Simulator object on success, otherwise null</returns>
        public Simulator? Connect(IPAddress ip, ushort port, ulong handle, bool setDefault, Uri? seedcaps, uint sizeX, uint sizeY)
        {
            IPEndPoint endPoint = new IPEndPoint(ip, port);
            return Connect(endPoint, handle, setDefault, seedcaps, sizeX, sizeY);
        }

        /// <summary>
        /// Connect to simulator assuming legacy region size
        /// </summary>
        /// <param name="endPoint"></param>
        /// <param name="handle"></param>
        /// <param name="setDefault"></param>
        /// <param name="seedcaps"></param>
        /// <returns></returns>
        public Simulator? Connect(IPEndPoint endPoint, ulong handle, bool setDefault, Uri? seedcaps) {
            return Connect(endPoint, handle, setDefault, seedcaps, RegionDefaults.SizeX, RegionDefaults.SizeY);
        }
        /// <summary>
        /// Connect to a simulator
        /// </summary>
        /// <param name="endPoint">IP address and port to connect to</param>
        /// <param name="handle">Handle for this simulator, to identify its
        /// location in the grid</param>
        /// <param name="setDefault">Whether to set CurrentSim to this new
        /// connection, use this if the avatar is moving in to this simulator</param>
        /// <param name="seedcaps">URL of the capabilities server to use for
        /// this sim connection</param>
        /// <param name="sizeX">Size of the region in X meters</param>
        /// <param name="sizeY">Size of the region in Y meters</param>
        /// <returns>A Simulator object on success, otherwise null</returns>
        public Simulator? Connect(IPEndPoint endPoint, ulong handle, bool setDefault, Uri? seedcaps, uint sizeX, uint sizeY)
        {
            Simulator? simulator = FindSimulator(endPoint);

            if (simulator == null)
            {
                // We're not tracking this sim, create a new Simulator object
                simulator = new Simulator(Client, endPoint, handle, sizeX, sizeY);

                // Immediately add this simulator to the list of current sims. It will be removed if the
                // connection fails
                _simulatorsLock.EnterWriteLock();
                try { Simulators.Add(simulator); }
                finally { _simulatorsLock.ExitWriteLock(); }
            }
            
            if (_packetInbox == null || _packetOutbox == null)
            {
                var options = new UnboundedChannelOptions() {SingleReader = true};

                _packetInbox = Channel.CreateUnbounded<IncomingPacket>(options);
                _packetOutbox = Channel.CreateUnbounded<OutgoingPacket>(options);

                _udpThrottle = new UdpThrottle(Client.Throttle);

                // Create a CancellationTokenSource for background processors and track tasks
                _cts = new CancellationTokenSource();
                _incomingProcessorTask = Task.Run(() => IncomingPacketHandler(_cts.Token));
                _outgoingProcessorTask = Task.Run(() => OutgoingPacketHandler(_cts.Token));
            }

            if (!simulator.Connected)
            {
                // Mark that we are connecting/connected to the grid
                // 
                Connected = true;

                // raise the SimConnecting event and allow any event
                // subscribers to cancel the connection
                if (m_SimConnecting != null)
                {
                    SimConnectingEventArgs args = new SimConnectingEventArgs(simulator);
                    OnSimConnecting(args);

                    if (args.Cancel)
                    {
                        // Callback is requesting that we abort this connection
                        _simulatorsLock.EnterWriteLock();
                        try { Simulators.Remove(simulator); }
                        finally { _simulatorsLock.ExitWriteLock(); }
                        return null;
                    }
                }

                // Attempt to establish a connection to the simulator
                if (simulator.Connect(setDefault))
                {
                    if (DisconnectTimer == null)
                    {
                        // Start a timer that checks if we've been disconnected
                        DisconnectTimer = new Timer(DisconnectTimer_Elapsed, null,
                            Client.Settings.Timing.SimulatorTimeout, Client.Settings.Timing.SimulatorTimeout);
                    }

                    if (setDefault)
                    {
                        SetCurrentSim(simulator, seedcaps);
                    }

                    // Raise the SimConnected event
                    if (m_SimConnected != null)
                    {
                        OnSimConnected(new SimConnectedEventArgs(simulator));
                    }
                    
                    // If enabled, send an AgentThrottle packet to the server to increase our bandwidth
                    if (Client.Settings.Agent.SendThrottle)
                    {
                        Client.Throttle.Set(simulator);
                    }

                    return simulator;
                }

                // Connection failed, remove this simulator from our list and destroy it
                _simulatorsLock.EnterWriteLock();
                try { Simulators.Remove(simulator); }
                finally { _simulatorsLock.ExitWriteLock(); }

                return null;
            }
            
            if (setDefault)
            {
                Logger.Info($"Moving to another simulator; sending CompleteAgentMovement to {simulator.Name}", Client);

                // Marks this simulator as actively being adopted, so a concurrently in-flight
                // ConnectAsync's own handshake-timeout cleanup (on this same Simulator, from an
                // earlier neighbor connect) won't disconnect it out from under this move-in.
                simulator.isBeingMovedInto = true;
                try
                {
                    // Move in to this simulator
                    bool circuitReady;
                    if (ReuseCircuitForMoveIn(simulator))
                    {
                        Logger.Debug($"Circuit to {simulator.Name} is up; moving in without a new UseCircuitCode", Client);
                        circuitReady = true;
                    }
                    else
                    {
                        simulator.handshakeComplete = false;
                        circuitReady = simulator.UseCircuitCodeAsync(true).GetAwaiter().GetResult();
                        if (!circuitReady)
                        {
                            Logger.Error($"Failed to get ACK for UseCircuitCode while moving in to {simulator.Name}", Client);
                        }
                    }

                    if (!circuitReady)
                    {
                        return null;
                    }

                    Client.Self.CompleteAgentMovement(simulator);

                    // We're already connected to this server, but need to set it to the default
                    SetCurrentSim(simulator, seedcaps);

                    // Send an initial AgentUpdate to complete our movement in to the sim
                    if (Client.Settings.Agent.SendUpdates)
                    {
                        Client.Self.Movement.SendUpdate(true, simulator);
                    }

                    return simulator;
                }
                finally
                {
                    simulator.isBeingMovedInto = false;
                }
            }

            // Already connected to this simulator and wasn't asked to set it as the default,
            // just return a reference to the existing object
            return simulator;
            
        }

        /// <summary>
        /// Begins the non-blocking logout. Makes sure that the LoggedOut event is
        /// called even if the server does not send a logout reply, and Shutdown()
        /// is properly called.
        /// </summary>
        public void BeginLogout()
        {
            // Wait for a logout response (by way of the LoggedOut event. If the
            // response is received, shutdown will be fired in the callback.
            // Otherwise we fire it manually with a NetworkTimeout type after LOGOUT_TIMEOUT
            logoutReplyTimeout = new System.Timers.Timer();

            logoutReplyTimeout.Interval = Client.Settings.Timing.LogoutTimeout;
            logoutReplyTimeout.Elapsed += delegate
            {
                logoutReplyTimeout.Stop();
                Shutdown(DisconnectType.NetworkTimeout);
                OnLoggedOut(new LoggedOutEventArgs(new List<UUID>()));
            };
            logoutReplyTimeout.Start();

            // Send the packet requesting a clean logout
            RequestLogout();

        }

        /// <summary>
        /// Initiate a blocking logout request. This will return when the logout
        /// handshake has completed or when <see cref="TimingSettings.LogoutTimeout" />
        /// has expired and the network layer is manually shut down
        /// </summary>
        public void Logout()
        {
            AutoResetEvent logoutEvent = new AutoResetEvent(false);
            EventHandler<LoggedOutEventArgs> callback = delegate { logoutEvent.Set(); };

            LoggedOut += callback;

            // Send the packet requesting a clean logout
            RequestLogout();

            // Wait for a logout response. If the response is received, shutdown
            // will be fired in the callback. Otherwise, we fire it manually with
            // a NetworkTimeout type
            if (!logoutEvent.WaitOne(Client.Settings.Timing.LogoutTimeout, false))
            {
                Shutdown(DisconnectType.NetworkTimeout);
            }

            LoggedOut -= callback;
        }

        /// <summary>
        /// Initiate an async logout request. Returns when the logout handshake has
        /// completed or when <paramref name="cancellationToken"/> is cancelled or
        /// <see cref="TimingSettings.LogoutTimeout"/> has expired, whichever comes first.
        /// </summary>
        public async Task LogoutAsync(CancellationToken cancellationToken = default)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<LoggedOutEventArgs> callback = delegate { tcs.TrySetResult(true); };

            LoggedOut += callback;
            try
            {
                RequestLogout();

                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                linkedCts.CancelAfter(Client.Settings.Timing.LogoutTimeout);

                var completed = await Task.WhenAny(tcs.Task,
                    Task.Delay(Timeout.InfiniteTimeSpan, linkedCts.Token)
                        .ContinueWith(_ => false, TaskContinuationOptions.OnlyOnCanceled)).ConfigureAwait(false);

                if (completed != tcs.Task)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Shutdown(DisconnectType.NetworkTimeout);
                }
            }
            finally
            {
                LoggedOut -= callback;
            }
        }

        /// <summary>
        /// Initiate the logout process. The <see cref="Shutdown" /> function
        /// needs to be manually called.
        /// </summary>
        public void RequestLogout()
        {
            // No need to run the disconnect timer anymore
                    if (DisconnectTimer != null)
                    {
                        DisposalHelper.SafeDispose(DisconnectTimer, "DisconnectTimer", (m, e) => Logger.Debug(m));
                        DisconnectTimer = null;
                    }

            // This will catch a Logout when the client is not logged in
            if (CurrentSim == null || !Connected)
            {
                Logger.Warn("Ignoring RequestLogout(), client is already logged out", Client);
                return;
            }

            Logger.Info("Logging out", Client);

            // Send a logout request to the current sim
            LogoutRequestPacket logout = new LogoutRequestPacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID
                }
            };
            SendPacket(logout);
        }

        /// <summary>
        /// Close a connection to the given simulator
        /// </summary>
        /// <param name="simulator"></param>
        /// <param name="sendCloseCircuit"></param>
        public void DisconnectSim(Simulator simulator, bool sendCloseCircuit)
        {
            if (simulator != null)
            {
                bool wasConnected = simulator.Connected;

                simulator.Disconnect(sendCloseCircuit);

                // Fire the SimDisconnected event if a handler is registered
                if (m_SimDisconnected != null)
                {
                    OnSimDisconnected(new SimDisconnectedEventArgs(simulator, DisconnectType.NetworkTimeout, wasConnected));
                }

                int simulatorsCount;
                _simulatorsLock.EnterWriteLock();
                try
                {
                    Simulators.Remove(simulator);
                    simulatorsCount = Simulators.Count;
                }
                finally { _simulatorsLock.ExitWriteLock(); }

                if (simulatorsCount == 0)
                {
                    Shutdown(DisconnectType.SimShutdown, $"You have disconnected from {simulator.Name}.");
                }
            }
            else
            {
                NetworkInvalidWarning("simulator", "DisconnectSim");
            }
        }


        /// <summary>
        /// Shutdown will disconnect all the sims except for the current sim
        /// first, and then kill the connection to CurrentSim. This should only
        /// be called if the logout process times out on <code>RequestLogout</code>
        /// </summary>
        /// <remarks>
        /// This should only be called if the logout process times out on
        /// <see cref="RequestLogout" />
        /// </remarks>
        /// <param name="type">Type of shutdown</param>
        public void Shutdown(DisconnectType type)
        {
            Shutdown(type, type.ToString());
        }

        /// <summary>
        /// Shutdown will disconnect all the sims except for the current sim
        /// first, and then kill the connection to CurrentSim. This should only
        /// be called if the logout process times out on <code>RequestLogout</code>
        /// </summary>
        /// <remarks>
        /// This should only be called if the logout process times out on
        /// <see cref="RequestLogout" />
        /// </remarks>
        /// <param name="type">Type of shutdown</param>
        /// <param name="message">Shutdown message</param>
        public void Shutdown(DisconnectType type, string message)
        {
            // Use the async implementation and block to preserve the synchronous API
            ShutdownAsync(type, message).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Async version of Shutdown that awaits background processors to finish.
        /// </summary>
        public async Task ShutdownAsync(DisconnectType type, string message)
        {
            Logger.Info($"NetworkManager shutdown initiated for {message} due to {type}", Client);

            // Send a CloseCircuit packet to simulators if we are initiating the disconnect
            bool sendCloseCircuit = (type == DisconnectType.ClientInitiated || type == DisconnectType.NetworkTimeout);

            // Take the other simulators out under the lock, and disconnect them outside it: the handlers of
            // SimDisconnected and the teardown of a simulator should not run holding it.
            List<Simulator> others;
            _simulatorsLock.EnterWriteLock();
            try
            {
                others = Simulators.Where(t => t != null && t != CurrentSim).ToList();
                Simulators.Clear();
            }
            finally { _simulatorsLock.ExitWriteLock(); }

            // Disconnect all simulators except the current one
            await DisconnectSimulatorsAsync(others, type, sendCloseCircuit).ConfigureAwait(false);

            // Kill the connection to the current simulator
            var current = CurrentSim;
            if (current != null)
            {
                await DisconnectSimulatorsAsync(new List<Simulator> { current }, type, sendCloseCircuit).ConfigureAwait(false);
            }

            Logger.Debug("Shutdown: stopping the packet processors", Client);

            // Cancel background processors first to speed up shutdown
            if (_cts != null)
            {
                DisposalHelper.SafeCancelAndDispose(_cts, (m, e) => { if (e != null) Logger.Debug(m, e); else Logger.Debug(m); });
                _cts = null;
            }

            DisposalHelper.SafeAction(() => _packetInbox?.Writer.Complete(), "Complete packet inbox writer", (m, e) => { if (e != null) Logger.Debug(m, e); else Logger.Debug(m); });
            DisposalHelper.SafeAction(() => _packetOutbox?.Writer.Complete(), "Complete packet outbox writer", (m, e) => { if (e != null) Logger.Debug(m, e); else Logger.Debug(m); });

            _packetInbox = null;
            _packetOutbox = null;

            _incomingProcessorTask = null;
            _outgoingProcessorTask = null;

            _udpThrottle?.Dispose();
            _udpThrottle = null;

            Connected = false;

            // Fire the disconnected callback
            Logger.Debug($"Shutdown: raising Disconnected ({type})", Client);
            if (m_Disconnected != null)
            {
                OnDisconnected(new DisconnectedEventArgs(type, message));
            }
        }

        /// <summary>
        /// How long a shutdown waits for simulators to disconnect. One that is stuck, say tearing down capabilities of a
        /// simulator which has stopped answering, must not keep <see cref="Disconnected"/> from being raised: nothing
        /// that depends on it, such as a reconnect, could start.
        /// </summary>
        internal static TimeSpan SimulatorDisconnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Disconnect simulators together, wait for them for no longer than <see cref="SimulatorDisconnectTimeout"/>,
        /// and raise <see cref="SimDisconnected"/> for each
        /// </summary>
        private async Task DisconnectSimulatorsAsync(List<Simulator> sims, DisconnectType type, bool sendCloseCircuit)
        {
            if (sims.Count == 0) { return; }

            var wasConnected = sims.Select(sim => sim.Connected).ToList();
            var finished = await RunBoundedAsync(
                sims.Select<Simulator, Action>(sim => () => sim.Disconnect(sendCloseCircuit)).ToList(),
                SimulatorDisconnectTimeout).ConfigureAwait(false);

            for (var i = 0; i < sims.Count; i++)
            {
                if (!finished[i])
                {
                    Logger.Warn($"Shutdown: {sims[i]} did not disconnect within {SimulatorDisconnectTimeout.TotalSeconds:0.#} seconds, " +
                                "continuing without waiting for it", Client);
                }

                // Fire the SimDisconnected event if a handler is registered
                if (m_SimDisconnected != null)
                {
                    OnSimDisconnected(new SimDisconnectedEventArgs(sims[i], type, wasConnected[i]));
                }
            }
        }

        /// <summary>
        /// Run actions at the same time, and wait for them for no longer than a timeout. An action which does not finish is
        /// left running. One which throws is logged and counts as finished.
        /// </summary>
        /// <returns>For each action, whether it finished in time</returns>
        internal static async Task<bool[]> RunBoundedAsync(IReadOnlyList<Action> actions, TimeSpan timeout)
        {
            var tasks = actions.Select(action => Task.Run(() =>
            {
                try { action(); }
                catch (Exception ex) { Logger.Debug("Shutdown: an action threw", ex); }
            })).ToArray();

            await Task.WhenAny(Task.WhenAll(tasks), Task.Delay(timeout)).ConfigureAwait(false);
            return tasks.Select(t => t.IsCompleted).ToArray();
        }

        internal void RemoveSimulator(Simulator simulator)
        {
            _simulatorsLock.EnterWriteLock();
            try { Simulators.Remove(simulator); }
            finally { _simulatorsLock.ExitWriteLock(); }
        }

        public Simulator? FindSimulator(IPEndPoint endPoint)
        {
            _simulatorsLock.EnterReadLock();
            try
            {
                foreach (var sim in Simulators.Where(t => t.IPEndPoint.Equals(endPoint)))
                {
                    return sim;
                }
            }
            finally { _simulatorsLock.ExitReadLock(); }

            return null;
        }

        public Simulator? FindSimulator(ulong handle)
        {
            _simulatorsLock.EnterReadLock();
            try
            {
                foreach (var t in Simulators.Where(t => t.Handle == handle))
                {
                    return t;
                }
            }
            finally { _simulatorsLock.ExitReadLock(); }

            return null;
        }

        internal void RaisePacketSentEvent(byte[] data, int bytesSent, Simulator simulator)
        {
            if (m_PacketSent != null)
            {
                OnPacketSent(new PacketSentEventArgs(data, bytesSent, simulator));
            }
        }

        /// <summary>
        /// Fire an event when an event queue connects for capabilities
        /// </summary>
        /// <param name="simulator">Simulator the event queue is attached to</param>
        internal void RaiseConnectedEvent(Simulator simulator)
        {
            if (m_EventQueueRunning != null)
            {
                OnEventQueueRunning(new EventQueueRunningEventArgs(simulator));
            }
        }

        private async Task OutgoingPacketHandler(CancellationToken ct)
        {
            if (_packetOutbox == null)
            {
                NetworkInvalidWarning("_packetOutbox", "OutgoingPacketHandler");
                return;
            }

            var reader = _packetOutbox.Reader;

            try
            {
                while (await reader.WaitToReadAsync(ct).ConfigureAwait(false) && Connected && !ct.IsCancellationRequested)
                {
                    while (reader.TryRead(out var outgoingPacket))
                    {
                        Interlocked.Decrement(ref _packetOutboxCount);

                        var throttle = _udpThrottle;
                        if (throttle != null)
                        {
                            var category = UdpThrottle.Classify(outgoingPacket.Type);
                            await throttle.AcquireAsync(category, outgoingPacket.Buffer.DataLength, ct).ConfigureAwait(false);
                        }

                        try
                        {
                            outgoingPacket.Simulator.SendPacketFinal(outgoingPacket);
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            Logger.Error("OutgoingPacketHandler exception: " + ex, ex, Client);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Cancellation requested, exit gracefully
            }
            catch (Exception ex)
            {
                Logger.Error("OutgoingPacketHandler fatal exception: " + ex, ex, Client);
            }
        }

        private async Task IncomingPacketHandler(CancellationToken ct)
        {
            if (_packetInbox == null)
            {
                NetworkInvalidWarning("_packetInbox", "IncomingPacketHandler");
                return;
            }

            var reader = _packetInbox.Reader;

            try
            {
                while (await reader.WaitToReadAsync(ct).ConfigureAwait(false) && Connected && !ct.IsCancellationRequested)
                {
                    while (reader.TryRead(out var incomingPacket))
                    {
                        Interlocked.Decrement(ref _packetInboxCount);

                        var packet = incomingPacket.Packet;
                        var simulator = incomingPacket.Simulator;

                        if (packet == null || simulator == null) continue;

                        // Skip blacklisted packets
                        if (UDPBlacklist.Contains(packet.Type))
                        {
                            Logger.Warn($"Discarding Blacklisted packet {packet.Type} from {simulator.IPEndPoint}");
                            continue;
                        }

                        // Fire the callback(s), if any � protect against handler exceptions
                        try
                        {
                            PacketEvents.RaiseEvent(packet.Type, packet, simulator);
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            Logger.Error("Packet event handler exception: " + ex, ex, Client);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Cancellation requested, exit gracefully
            }
            catch (Exception ex)
            {
                Logger.Error("IncomingPacketHandler fatal exception: " + ex, ex, Client);
            }
        }

        /// <summary>
        /// With <see cref="AgentSettings.FastRegionCrossing"/>, crossing in to a simulator whose circuit is already
        /// connected and handshaken goes straight to CompleteAgentMovement, as the Second Life viewer does
        /// </summary>
        internal bool ReuseCircuitForMoveIn(Simulator simulator)
        {
            return Client.Settings.Agent.FastRegionCrossing && Client.Self.IsCrossingRegion
                && simulator.Connected && simulator.HandshakeComplete;
        }

        private void SetCurrentSim(Simulator simulator, Uri? seedcaps)
        {
            if (simulator == CurrentSim) 
                return;

            Simulator? oldSim = CurrentSim;
            _simulatorsLock.EnterWriteLock();
            try { CurrentSim = simulator; }
            finally { _simulatorsLock.ExitWriteLock(); }

            simulator.SetSeedCaps(seedcaps, oldSim != simulator);

            // If the current simulator changed fire the callback
            if (m_SimChanged != null && simulator != oldSim)
            {
                OnSimChanged(new SimChangedEventArgs(oldSim));
            }
        }

        #region Timers

        private void DisconnectTimer_Elapsed(object? obj)
        {
            if (!Connected || CurrentSim == null)
            {
                if (DisconnectTimer != null)
                {
                    DisposalHelper.SafeDispose(DisconnectTimer, "DisconnectTimer", (m, e) => Logger.Debug(m));
                    DisconnectTimer = null;
                }
                Connected = false;
            }
            else if (CurrentSim.DisconnectCandidate)
            {
                // The currently occupied simulator hasn't sent us any traffic in a while, shutdown
                Logger.Warn($"Network timeout for the current simulator ({CurrentSim}), logging out", Client);

                if (DisconnectTimer != null)
                {
                    DisposalHelper.SafeDispose(DisconnectTimer, "DisconnectTimer", (m, e) => { if (e != null) Logger.Debug(m, e); else Logger.Debug(m); });
                    DisconnectTimer = null;
                }

                Connected = false;

                // Shutdown the network layer
                Shutdown(DisconnectType.NetworkTimeout);
            }
            else
            {
                // Mark the current simulator as potentially disconnected each time this timer fires.
                // If the timer is fired again before any packets are received, an actual disconnect
                // sequence will be triggered
                if (CurrentSim != null) CurrentSim.DisconnectCandidate = true;
            }
        }

        #endregion Timers

        #region Packet Callbacks

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void LogoutReplyHandler(object? sender, PacketReceivedEventArgs e)
        {
            LogoutReplyPacket logout = (LogoutReplyPacket)e.Packet;

            if ((logout.AgentData.SessionID == Client.Self.SessionID) && (logout.AgentData.AgentID == Client.Self.AgentID))
            {
                Logger.DebugLog("Logout reply received", Client);
                logoutReplyTimeout?.Stop();

                // Deal with callbacks, if any
                if (m_LoggedOut != null)
                {
                    var itemIDs = logout.InventoryData.Select(inventoryData => inventoryData.ItemID).ToList();

                    OnLoggedOut(new LoggedOutEventArgs(itemIDs));
                }

                // If we are receiving a LogoutReply packet assume this is a client initiated shutdown
                Shutdown(DisconnectType.ClientInitiated);
            }
            else
            {
                Logger.Warn("Invalid Session or Agent ID received in Logout Reply... ignoring", Client);
            }
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void StartPingCheckHandler(object? sender, PacketReceivedEventArgs e)
        {
            StartPingCheckPacket incomingPing = (StartPingCheckPacket)e.Packet;
            CompletePingCheckPacket ping = new CompletePingCheckPacket
            {
                PingID = {PingID = incomingPing.PingID.PingID},
                Header = {Reliable = false}
            };

            // OldestUnacked is the oldest sequence number the sim sent us but hasn't received
            // our ACK for yet. If it's non-zero, flush our pending ACK queue immediately so
            // the sim knows we received its packets without waiting for the next ACK interval.
            if (incomingPing.PingID.OldestUnacked > 0)
                e.Simulator?.SendAcks();

            SendPacket(ping, e.Simulator);
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void CompletePingCheckHandler(object? sender, PacketReceivedEventArgs e)
        {
            CompletePingCheckPacket pong = (CompletePingCheckPacket)e.Packet;
            //String retval = "Pong2: " + (Environment.TickCount - e.Simulator.Stats.LastPingSent);
            //if ((pong.PingID.PingID - e.Simulator.Stats.LastPingID + 1) != 0)
            //    retval += " (gap of " + (pong.PingID.PingID - e.Simulator.Stats.LastPingID + 1) + ")";

            e.Simulator.Stats.LastLag = Environment.TickCount - e.Simulator.Stats.GetLastPingSent();
            e.Simulator.Stats.IncrementReceivedPongs();
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void SimStatsHandler(object? sender, PacketReceivedEventArgs e)
        {
            if (!Client.Settings.Packets.EnableSimStats)
            {
                return;
            }
            SimStatsPacket stats = (SimStatsPacket)e.Packet;
            foreach (SimStatsPacket.StatBlock s in stats.Stat)
            {
                switch (s.StatID)
                {
                    case 0:
                        e.Simulator.Stats.Dilation = s.StatValue;
                        break;
                    case 1:
                        e.Simulator.Stats.FPS = Convert.ToInt32(s.StatValue);
                        break;
                    case 2:
                        e.Simulator.Stats.PhysicsFPS = s.StatValue;
                        break;
                    case 3:
                        e.Simulator.Stats.AgentUpdates = s.StatValue;
                        break;
                    case 4:
                        e.Simulator.Stats.FrameTime = s.StatValue;
                        break;
                    case 5:
                        e.Simulator.Stats.NetTime = s.StatValue;
                        break;
                    case 6:
                        e.Simulator.Stats.OtherTime = s.StatValue;
                        break;
                    case 7:
                        e.Simulator.Stats.PhysicsTime = s.StatValue;
                        break;
                    case 8:
                        e.Simulator.Stats.AgentTime = s.StatValue;
                        break;
                    case 9:
                        e.Simulator.Stats.ImageTime = s.StatValue;
                        break;
                    case 10:
                        e.Simulator.Stats.ScriptTime = s.StatValue;
                        break;
                    case 11:
                        e.Simulator.Stats.Objects = Convert.ToInt32(s.StatValue);
                        break;
                    case 12:
                        e.Simulator.Stats.ScriptedObjects = Convert.ToInt32(s.StatValue);
                        break;
                    case 13:
                        e.Simulator.Stats.Agents = Convert.ToInt32(s.StatValue);
                        break;
                    case 14:
                        e.Simulator.Stats.ChildAgents = Convert.ToInt32(s.StatValue);
                        break;
                    case 15:
                        e.Simulator.Stats.ActiveScripts = Convert.ToInt32(s.StatValue);
                        break;
                    case 16:
                        e.Simulator.Stats.LSLIPS = Convert.ToInt32(s.StatValue);
                        break;
                    case 17:
                        e.Simulator.Stats.INPPS = Convert.ToInt32(s.StatValue);
                        break;
                    case 18:
                        e.Simulator.Stats.OUTPPS = Convert.ToInt32(s.StatValue);
                        break;
                    case 19:
                        e.Simulator.Stats.PendingDownloads = Convert.ToInt32(s.StatValue);
                        break;
                    case 20:
                        e.Simulator.Stats.PendingUploads = Convert.ToInt32(s.StatValue);
                        break;
                    case 21:
                        e.Simulator.Stats.VirtualSize = Convert.ToInt32(s.StatValue);
                        break;
                    case 22:
                        e.Simulator.Stats.ResidentSize = Convert.ToInt32(s.StatValue);
                        break;
                    case 23:
                        e.Simulator.Stats.PendingLocalUploads = Convert.ToInt32(s.StatValue);
                        break;
                    case 24:
                        e.Simulator.Stats.UnackedBytes = Convert.ToInt32(s.StatValue);
                        break;
                }
            }
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void RegionHandshakeHandler(object? sender, PacketReceivedEventArgs e)
        {
            RegionHandshakePacket handshake = (RegionHandshakePacket)e.Packet;
            Simulator simulator = e.Simulator;
            e.Simulator.ID = handshake.RegionInfo.CacheID;

            simulator.IsEstateManager = handshake.RegionInfo.IsEstateManager;
            simulator.Name = Utils.BytesToString(handshake.RegionInfo.SimName);
            simulator.SimOwner = handshake.RegionInfo.SimOwner;
            simulator.TerrainBase0 = handshake.RegionInfo.TerrainBase0;
            simulator.TerrainBase1 = handshake.RegionInfo.TerrainBase1;
            simulator.TerrainBase2 = handshake.RegionInfo.TerrainBase2;
            simulator.TerrainBase3 = handshake.RegionInfo.TerrainBase3;
            simulator.TerrainDetail0 = handshake.RegionInfo.TerrainDetail0;
            simulator.TerrainDetail1 = handshake.RegionInfo.TerrainDetail1;
            simulator.TerrainDetail2 = handshake.RegionInfo.TerrainDetail2;
            simulator.TerrainDetail3 = handshake.RegionInfo.TerrainDetail3;
            simulator.TerrainHeightRange00 = handshake.RegionInfo.TerrainHeightRange00;
            simulator.TerrainHeightRange01 = handshake.RegionInfo.TerrainHeightRange01;
            simulator.TerrainHeightRange10 = handshake.RegionInfo.TerrainHeightRange10;
            simulator.TerrainHeightRange11 = handshake.RegionInfo.TerrainHeightRange11;
            simulator.TerrainStartHeight00 = handshake.RegionInfo.TerrainStartHeight00;
            simulator.TerrainStartHeight01 = handshake.RegionInfo.TerrainStartHeight01;
            simulator.TerrainStartHeight10 = handshake.RegionInfo.TerrainStartHeight10;
            simulator.TerrainStartHeight11 = handshake.RegionInfo.TerrainStartHeight11;
            simulator.WaterHeight = handshake.RegionInfo.WaterHeight;
            simulator.Flags = (RegionFlags)handshake.RegionInfo.RegionFlags;
            simulator.BillableFactor = handshake.RegionInfo.BillableFactor;
            simulator.Access = (SimAccess)handshake.RegionInfo.SimAccess;

            simulator.RegionID = handshake.RegionInfo2.RegionID;
            simulator.ColoLocation = Utils.BytesToString(handshake.RegionInfo3.ColoName);
            simulator.CPUClass = handshake.RegionInfo3.CPUClassID;
            simulator.CPURatio = handshake.RegionInfo3.CPURatio;
            simulator.ProductName = Utils.BytesToString(handshake.RegionInfo3.ProductName);
            simulator.ProductSku = Utils.BytesToString(handshake.RegionInfo3.ProductSKU);

            if (handshake.RegionInfo4 != null && handshake.RegionInfo4.Length > 0)
            {
                simulator.Protocols = (RegionProtocols)handshake.RegionInfo4[0].RegionProtocols;
                // Yes, overwrite region flags if we have extended version of them
                simulator.Flags = (RegionFlags)handshake.RegionInfo4[0].RegionFlagsExtended;
            }

            // Send a RegionHandshakeReply
            RegionHandshakeReplyPacket reply = new RegionHandshakeReplyPacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID
                },
                RegionInfo = { Flags = RegionHandshakeReplyFlags(simulator) }
            };
            SendPacket(reply, simulator);

            // We're officially connected to this sim
            simulator.connected = true;
            simulator.handshakeComplete = true;
            simulator.ConnectedEvent.Set();
        }

        /// <summary>
        /// RegionHandshakeReply flags: 0x1 send all cacheable objects, 0x2 our object cache is empty (send full
        /// updates rather than cache probes), 0x4 we support self appearance. 0x2 is left out when
        /// <see cref="ObjectManager.CacheProvider"/> already has entries for this region.
        /// </summary>
        internal uint RegionHandshakeReplyFlags(Simulator simulator)
        {
            const uint flags = 0x1 | 0x2 | 0x4;
            var cache = Client.Objects?.CacheProvider;
            return cache != null && cache.HasEntries(simulator.Handle, simulator.ID) ? flags & ~0x2u : flags;
        }

        protected void EnableSimulatorHandler(string capsKey, IMessage message, Simulator simulator)
        {
            if (!Client.Settings.Agent.MultipleSims) { return; }

            EnableSimulatorMessage msg = (EnableSimulatorMessage)message;

            foreach (EnableSimulatorMessage.SimulatorInfoBlock t in msg.Simulators)
            {
                IPAddress ip = t.IP;
                ushort port = (ushort)t.Port;
                ulong handle = t.RegionHandle;

                IPEndPoint endPoint = new IPEndPoint(ip, port);

                if (FindSimulator(endPoint) != null) { continue; }

                if (Connect(ip, port, handle, false, null, t.RegionSizeX, t.RegionSizeY) == null)
                {
                    Logger.Error($"Unable to connect to new sim {ip}:{port}", Client);
                }
            }
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void DisableSimulatorHandler(object? sender, PacketReceivedEventArgs e)
        {
            DisconnectSim(e.Simulator, false);
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void KickUserHandler(object? sender, PacketReceivedEventArgs e)
        {
            string message = Utils.BytesToString(((KickUserPacket)e.Packet).UserInfo.Reason);

            // Shutdown the network layer
            Shutdown(DisconnectType.ServerInitiated, message);
        }

        #endregion Packet Callbacks

        /// <summary>
        /// Async wrapper around the synchronous Connect method. Runs the blocking Connect on a threadpool thread
        /// so callers can await the operation without blocking their calling thread.
        /// </summary>
        public Task<Simulator?> ConnectAsync(IPAddress ip, ushort port, ulong handle, bool setDefault, Uri? seedcaps)
        {
            return Task.Run(() => Connect(ip, port, handle, setDefault, seedcaps));
        }

        /// <summary>
        /// Async wrapper around the synchronous Connect method (IPEndPoint overload).
        /// </summary>
        public Task<Simulator?> ConnectAsync(IPEndPoint endPoint, ulong handle, bool setDefault, Uri? seedcaps, uint sizeX, uint sizeY)
        {
            return Task.Run(() => Connect(endPoint, handle, setDefault, seedcaps, sizeX, sizeY));
        }
    }

    #region EventArgs

    public class PacketReceivedEventArgs : EventArgs
    {
        public Packet Packet { get; }

        public Simulator Simulator { get; }

        public PacketReceivedEventArgs(Packet packet, Simulator simulator)
        {
            Packet = packet;
            Simulator = simulator;
        }
    }

    public class LoggedOutEventArgs : EventArgs
    {
        private readonly List<UUID> m_InventoryItems;
        public List<UUID> InventoryItems;

        public LoggedOutEventArgs(List<UUID> inventoryItems)
        {
            this.m_InventoryItems = inventoryItems;
            this.InventoryItems = inventoryItems;
        }
    }

    public class PacketSentEventArgs : EventArgs
    {
        public byte[] Data { get; }
        public int SentBytes { get; }
        public Simulator Simulator { get; }

        public PacketSentEventArgs(byte[] data, int bytesSent, Simulator simulator)
        {
            Data = data;
            SentBytes = bytesSent;
            Simulator = simulator;
        }
    }

    public class SimConnectingEventArgs : EventArgs
    {
        public Simulator Simulator { get; }

        public bool Cancel { get; set; }

        public SimConnectingEventArgs(Simulator simulator)
        {
            Simulator = simulator;
            Cancel = false;
        }
    }

    public class SimConnectedEventArgs : EventArgs
    {
        public Simulator Simulator { get; }

        public SimConnectedEventArgs(Simulator simulator)
        {
            Simulator = simulator;
        }
    }

    public class SimDisconnectedEventArgs : EventArgs
    {
        public Simulator Simulator { get; }

        public NetworkManager.DisconnectType Reason { get; }

        public bool WasConnected { get; }

        public SimDisconnectedEventArgs(Simulator simulator, NetworkManager.DisconnectType reason, bool wasConnected)
        {
            Simulator = simulator;
            Reason = reason;
            WasConnected = wasConnected;
        }
    }

    public class DisconnectedEventArgs : EventArgs
    {
        public NetworkManager.DisconnectType Reason { get; }

        public string Message { get; }

        public DisconnectedEventArgs(NetworkManager.DisconnectType reason, string message)
        {
            Reason = reason;
            Message = message;
        }
    }

    public class SimChangedEventArgs : EventArgs
    {
        public Simulator? PreviousSimulator { get; }

        public SimChangedEventArgs(Simulator? previousSimulator)
        {
            PreviousSimulator = previousSimulator;
        }
    }

    public class EventQueueRunningEventArgs : EventArgs
    {
        public Simulator Simulator { get; }

        public EventQueueRunningEventArgs(Simulator simulator)
        {
            Simulator = simulator;
        }
    }

    /// <summary>
    /// Identifies the payload type carried in a GenericStreamingMessage UDP packet.
    /// Corresponds to LLGenericStreamingMessage::Method in llgenericstreamingmessage.h
    /// (shared viewer/sim header).
    /// </summary>
    public enum GenericStreamingMethod : ushort
    {
        /// <summary>
        /// GLTF PBR material override data for a set of object faces.
        /// Payload is LLSD notation text keyed by object local ID.
        /// Corresponds to METHOD_GLTF_MATERIAL_OVERRIDE (0x4175).
        /// </summary>
        GltfMaterialOverride = 0x4175,

        /// <summary>
        /// Sentinel value mirroring METHOD_UNKNOWN (0xFFFF) in the SL C++ sources.
        /// Will not arrive over the wire; present so switch statements have an
        /// explicit unknown case.
        /// </summary>
        Unknown = 0xFFFF,
    }

    /// <summary>Provides data for the <see cref="NetworkManager.GenericStreamingMessage"/> event</summary>
    public class GenericStreamingMessageEventArgs : EventArgs
    {
        /// <summary>Get the simulator the packet originated from</summary>
        public Simulator Simulator { get; }

        /// <summary>
        /// Get the method identifier that describes how to interpret <see cref="Data"/>.
        /// Known values are defined in <see cref="GenericStreamingMethod"/>.
        /// Unrecognised values may appear in future simulator versions.
        /// </summary>
        public GenericStreamingMethod Method { get; }

        /// <summary>Get the raw payload bytes. Interpretation depends on <see cref="Method"/>.</summary>
        public byte[] Data { get; }

        /// <param name="simulator">The simulator the packet originated from</param>
        /// <param name="method">The method identifier</param>
        /// <param name="data">The raw payload bytes</param>
        public GenericStreamingMessageEventArgs(Simulator simulator, GenericStreamingMethod method, byte[] data)
        {
            Simulator = simulator;
            Method = method;
            Data = data;
        }
    }

    #endregion
}

