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
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse.Http;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// What the event queue does after a poll fails: it waits longer for each failure in a row, and stops for good
    /// when the queue is gone.
    /// </summary>
    [TestFixture]
    [Category("Caps")]
    public class EventQueueClientTests
    {
        /// <summary>Answers every poll at once with what the test gives it, and notes when each one came</summary>
        private sealed class Server : HttpMessageHandler
        {
            private readonly Func<HttpResponseMessage> _answer;
            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private readonly List<long> _polls = new List<long>();

            public Server(Func<HttpResponseMessage> answer) { _answer = answer; }

            /// <summary>When each poll came, in milliseconds from the start</summary>
            public long[] Polls { get { lock (_polls) { return _polls.ToArray(); } } }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                lock (_polls) { _polls.Add(_clock.ElapsedMilliseconds); }
                try { return Task.FromResult(_answer()); }
                catch (Exception ex) { return Task.FromException<HttpResponseMessage>(ex); }
            }
        }

        private static HttpResponseMessage Status(HttpStatusCode status) =>
            new HttpResponseMessage(status) { Content = new ByteArrayContent(Array.Empty<byte>()) };

        private static EventQueueClient StartQueue(Server server)
        {
            var client = new GridClient { HttpCapsClient = new HttpCapsClient(server) };
            var sim = new Simulator(client, new IPEndPoint(IPAddress.Loopback, 13), 0) { connected = true };
            var queue = new EventQueueClient(new Uri("http://127.0.0.1/eq"), sim);
            queue.Start();
            return queue;
        }

        [Test]
        public void FailedPolls_WaitLongerForEachFailureInARow()
        {
            var server = new Server(() => throw new HttpRequestException("No connection could be made"));
            var queue = StartQueue(server);
            try
            {
                Assert.That(SpinWait.SpinUntil(() => server.Polls.Length >= 3, 10000), Is.True);
                var polls = server.Polls;

                // about a second after the first failure, then about two: the wait used to start over at a second every time
                Assert.That(polls[1] - polls[0], Is.GreaterThanOrEqualTo(900));
                Assert.That(polls[2] - polls[1], Is.GreaterThanOrEqualTo(1800));
            }
            finally { queue.Dispose(); }
        }

        [Test]
        public void APollAnsweredNotFound_ClosesTheQueue()
        {
            var server = new Server(() => Status(HttpStatusCode.NotFound));
            var queue = StartQueue(server);
            try
            {
                // it used to poll the missing queue again at once, for as long as the simulator stayed connected
                Assert.That(SpinWait.SpinUntil(() => !queue.Running, 2000), Is.True, "the queue stopped");
                Thread.Sleep(300);
                Assert.That(server.Polls.Length, Is.EqualTo(1));
            }
            finally { queue.Dispose(); }
        }

        [Test]
        public void APollAnsweredWithAnErrorStatus_WaitsBeforeTheNext()
        {
            var server = new Server(() => Status(HttpStatusCode.ServiceUnavailable));
            var queue = StartQueue(server);
            try
            {
                // a second after the first failure; it used to poll again at once
                Assert.That(SpinWait.SpinUntil(() => server.Polls.Length >= 2, 5000), Is.True);
                var polls = server.Polls;
                Assert.That(polls[1] - polls[0], Is.GreaterThanOrEqualTo(900));
            }
            finally { queue.Dispose(); }
        }

        [Test]
        public void APollAnsweredBadGateway_IsFollowedAtOnce()
        {
            // how an idle poll ends on the grids: the queue goes on without waiting, as before
            var server = new Server(() => Status(HttpStatusCode.BadGateway));
            var queue = StartQueue(server);
            try
            {
                Assert.That(SpinWait.SpinUntil(() => server.Polls.Length >= 3, 900), Is.True);
            }
            finally { queue.Dispose(); }
        }
    }
}
