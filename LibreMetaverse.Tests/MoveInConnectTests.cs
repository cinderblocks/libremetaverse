/*
 * Copyright (c) 2026, Sjofn LLC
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
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse.Tests.TestHelpers;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// NetworkManager.Connect's "already connected" move-in branch (crossing/teleporting on to a
    /// simulator we already have a circuit to) used to discard the result of its own freshly
    /// re-sent UseCircuitCode and declare success regardless - CompleteAgentMovement and
    /// SetCurrentSim ran even if that ack never arrived. Fixed to check the ack and fail the
    /// move-in instead. Also covers the IsBeingMovedInto marker this branch now sets, which
    /// Simulator.ConnectAsync's own handshake-timeout cleanup checks before disconnecting a
    /// simulator a concurrent move-in just adopted (see TerrainPatchIndexingTests's sibling,
    /// GH #228/#225 fixes).
    /// </summary>
    [TestFixture]
    public class MoveInConnectTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private FakeGridClient _client = null!;
        private Simulator _neighbor = null!;
        private IPEndPoint _endPoint = null!;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeGridClient();
            _endPoint = new IPEndPoint(IPAddress.Loopback, 3);
            _neighbor = new Simulator(_client, _endPoint, Utils.UIntsToLong(256 * 1000, 256 * 1001));
            _client.Network.Simulators.Add(_neighbor);

            // connected=true, handshakeComplete=false: ReuseCircuitForMoveIn returns false, so the
            // move-in branch takes the "resend UseCircuitCode and check its ack" path under test.
            typeof(Simulator).GetField("connected", Flags)!.SetValue(_neighbor, true);
            typeof(Simulator).GetField("handshakeComplete", Flags)!.SetValue(_neighbor, false);

            // Keep the ack wait short - nothing in this test ever answers it.
            _client.Settings.Timing.LoginTimeout = 100;
        }

        [TearDown]
        public void TearDown()
        {
            try { _neighbor.Dispose(); } catch { }
            try { _client.Dispose(); } catch { }
        }

        [Test]
        public void MoveIn_WithNoAck_ReturnsNullAndDoesNotAdoptSimulator()
        {
            var result = _client.Network.Connect(_endPoint, _neighbor.Handle, true, null);

            Assert.That(result, Is.Null);
            Assert.That(_client.Network.CurrentSim, Is.Not.SameAs(_neighbor),
                "A move-in whose fresh UseCircuitCode ack never arrived must not become CurrentSim.");
        }

        [Test]
        public void MoveIn_WithNoAck_ClearsIsBeingMovedIntoAfterwards()
        {
            _client.Network.Connect(_endPoint, _neighbor.Handle, true, null);

            Assert.That(_neighbor.IsBeingMovedInto, Is.False,
                "The marker must be cleared once the move-in attempt finishes, success or failure.");
        }

        private ManualResetEventSlim UseCircuitCodeAckEvent()
        {
            return (ManualResetEventSlim)typeof(Simulator).GetField("GotUseCircuitCodeAck", Flags)!.GetValue(_neighbor)!;
        }

        // Generous upper bound for the ack wait in the tests that answer or observe it: Connect returns as soon
        // as the ack is signaled, so this only caps how long a starved helper thread may delay before the wait
        // gives up. The no-ack tests keep the short 100 ms timeout from SetUp.
        private static readonly TimeSpan AckWaitCeiling = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Answers the move-in's UseCircuitCode the way a simulator's ack would, but only once Connect is
        /// actually waiting for it. Simulator.UseCircuitCodeAsync(true) resets GotUseCircuitCodeAck before it
        /// sends the packet and waits, and that reset comes after isBeingMovedInto is set, so neither a fixed
        /// delay nor the marker turning true is a safe moment to signal: a signal that lands before the reset
        /// is wiped by it. Pre-setting the event and waiting for it to become unset pins the signal to after
        /// the reset, and Connect cannot leave the wait before the signal because nothing else sets the event.
        /// </summary>
        private Task AckAfterUseCircuitCodeReset(ManualResetEventSlim ackEvent)
        {
            ackEvent.Set();
            return Task.Run(() =>
            {
                if (SpinWait.SpinUntil(() => !ackEvent.IsSet, AckWaitCeiling))
                {
                    ackEvent.Set();
                }
            });
        }

        [Test]
        public void MoveIn_IsBeingMovedInto_IsTrueWhileWaitingForTheAck()
        {
            _client.Settings.Timing.LoginTimeout = (int)AckWaitCeiling.TotalMilliseconds;

            // Once the ack event has been reset, Connect is sending UseCircuitCode or waiting for its ack,
            // and it stays there until the event is set again, so the marker can be read without racing.
            var ackEvent = UseCircuitCodeAckEvent();
            bool? observedDuringWait = null;
            ackEvent.Set();
            var acker = Task.Run(() =>
            {
                if (SpinWait.SpinUntil(() => !ackEvent.IsSet, AckWaitCeiling))
                {
                    observedDuringWait = _neighbor.IsBeingMovedInto;
                    ackEvent.Set();
                }
            });

            var result = _client.Network.Connect(_endPoint, _neighbor.Handle, true, null);
            acker.Wait();

            Assert.That(observedDuringWait, Is.True,
                "IsBeingMovedInto should be observable as true while the move-in is in flight.");
            Assert.That(result, Is.SameAs(_neighbor));
            Assert.That(_neighbor.IsBeingMovedInto, Is.False,
                "The marker must be cleared once the move-in attempt finishes.");
        }

        [Test]
        public void MoveIn_WithAck_CompletesNormallyAndClearsTheMarker()
        {
            _client.Settings.Timing.LoginTimeout = (int)AckWaitCeiling.TotalMilliseconds;

            // Simulate the ack arriving from the simulator once the move-in is waiting for it.
            var acker = AckAfterUseCircuitCodeReset(UseCircuitCodeAckEvent());

            var result = _client.Network.Connect(_endPoint, _neighbor.Handle, true, null);
            acker.Wait();

            Assert.That(result, Is.SameAs(_neighbor));
            Assert.That(_client.Network.CurrentSim, Is.SameAs(_neighbor));
            Assert.That(_neighbor.IsBeingMovedInto, Is.False);
        }
    }
}
