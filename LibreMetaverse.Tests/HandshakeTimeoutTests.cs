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
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse.Packets;
using LibreMetaverse.Tests.TestHelpers;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// A region that acknowledges UseCircuitCode but never sends its RegionHandshake: the circuit is closed once
    /// the wait for the handshake runs out, unless a move-in has taken it over in the meantime (GH #228). The region
    /// here is a UDP socket on the loopback address, so the whole of Simulator.ConnectAsync runs.
    /// </summary>
    [TestFixture]
    [NonParallelizable] // Settings.BindAddress is shared by the whole process
    public class HandshakeTimeoutTests
    {
        /// <summary>Acknowledges reliable packets, and otherwise says nothing</summary>
        private sealed class SilentRegion : IDisposable
        {
            private readonly UdpClient _socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            private readonly List<PacketType> _received = new List<PacketType>();

            public IPEndPoint EndPoint => (IPEndPoint)_socket.Client.LocalEndPoint!;
            public bool Got(PacketType type) { lock (_received) { return _received.Contains(type); } }

            public SilentRegion() { _ = Task.Run(Run); }

            private async Task Run()
            {
                try
                {
                    while (true)
                    {
                        var datagram = await _socket.ReceiveAsync();
                        int end = datagram.Buffer.Length - 1;
                        var packet = Packet.BuildPacket(datagram.Buffer, ref end, new byte[8192]);
                        lock (_received) { _received.Add(packet.Type); }
                        if (!packet.Header.Reliable) { continue; }

                        var ack = new PacketAckPacket { Packets = new[] { new PacketAckPacket.PacketsBlock { ID = packet.Header.Sequence } } };
                        var bytes = ack.ToBytes();
                        await _socket.SendAsync(bytes, bytes.Length, datagram.RemoteEndPoint);
                    }
                }
                catch (ObjectDisposedException) { }
                catch (SocketException) { }
            }

            public void Dispose() => _socket.Dispose();
        }

        private const int HandshakeWait = 1500;

        private IPAddress _bindAddress = null!;
        private FakeGridClient _client = null!;
        private SilentRegion _region = null!;
        private readonly ulong _handle = Utils.UIntsToLong(256 * 1000, 256 * 1001);

        [SetUp]
        public void SetUp()
        {
            _bindAddress = Settings.BindAddress;
            Settings.BindAddress = IPAddress.Loopback;
            _region = new SilentRegion();
            _client = new FakeGridClient();
            _client.Settings.Timing.LoginTimeout = HandshakeWait;
        }

        [TearDown]
        public void TearDown()
        {
            try { _client.Dispose(); } catch { }
            _region.Dispose();
            Settings.BindAddress = _bindAddress;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoHandshake_TheConnectFailsAndTheCircuitIsClosed(bool moveToSim)
        {
            Simulator? simulator = null;
            var connected = false;
            _client.Network.SimConnecting += (_, e) => simulator = e.Simulator;
            _client.Network.SimConnected += (_, _) => connected = true;

            var result = _client.Network.Connect(_region.EndPoint, _handle, moveToSim, null);

            Assert.That(_region.Got(PacketType.UseCircuitCode), Is.True, "the region was reached");
            Assert.That(result, Is.Null);
            Assert.That(connected, Is.False, "SimConnected isn't raised");
            Assert.That(simulator!.Connected, Is.False, "the circuit is closed");
            Assert.That(_client.Network.Simulators, Has.No.Member(simulator));
            Assert.That(_client.Network.CurrentSim, Is.Null);
        }

        [Test]
        public void MovedInToWhileWaiting_TheCircuitStaysOpen()
        {
            Simulator? simulator = null;
            using var connecting = new ManualResetEventSlim(false);
            _client.Network.SimConnecting += (_, e) => { simulator = e.Simulator; connecting.Set(); };

            // a neighbour's circuit, whose handshake doesn't come
            var neighbour = Task.Run(() => _client.Network.Connect(_region.EndPoint, _handle, false, null));
            Assert.That(connecting.Wait(5000), Is.True);
            Assert.That(SpinWait.SpinUntil(() => _region.Got(PacketType.UseCircuitCode), 5000), Is.True);

            // and a crossing into it before the wait runs out
            var movedInTo = _client.Network.Connect(_region.EndPoint, _handle, true, null);
            Assert.That(movedInTo, Is.SameAs(simulator));

            Assert.That(neighbour.Wait(3 * HandshakeWait), Is.True, "the neighbour's connect finished");
            Assert.That(neighbour.Result, Is.SameAs(simulator));
            Assert.That(simulator!.Connected, Is.True);
            Assert.That(_client.Network.CurrentSim, Is.SameAs(simulator));
            Assert.That(_client.Network.Simulators, Has.Member(simulator));

            simulator.Disconnect(false);
        }
    }
}
