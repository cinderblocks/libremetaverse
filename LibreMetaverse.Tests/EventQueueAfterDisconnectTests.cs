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
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse.Http;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// An event queue doesn't go on polling for a region that has been disconnected: it stops once its simulator is
    /// disconnected, and a seed answer that is read as the capabilities are disconnected doesn't start one.
    /// </summary>
    [TestFixture]
    [Category("Caps")]
    public class EventQueueAfterDisconnectTests
    {
        private static readonly FieldInfo NetworkConnected = typeof(NetworkManager).GetField("<Connected>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!;

        private sealed class Server : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _answer;
            public Server(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) { _answer = answer; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => _answer(request, cancellationToken);
        }

        /// <summary>A response body that runs an action once it has been read to the end, before the reader gets the end</summary>
        private sealed class ActionAtEnd : MemoryStream
        {
            private readonly Action _atEnd;
            private int _ran;

            public ActionAtEnd(byte[] data, Action atEnd) : base(data) { _atEnd = atEnd; }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                int read = Read(buffer, offset, count);
                if (read == 0 && Interlocked.Exchange(ref _ran, 1) == 0) { _atEnd(); }
                return Task.FromResult(read);
            }
        }

        [Test]
        public void AQueueWhoseSimulatorIsDisconnected_StopsPolling()
        {
            var polls = 0;
            var server = new Server((request, token) =>
            {
                Interlocked.Increment(ref polls);
                var body = Encoding.UTF8.GetBytes("<llsd><map><key>events</key><array /><key>id</key><integer>1</integer></map></llsd>");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
            });
            var client = new GridClient { HttpCapsClient = new HttpCapsClient(server) };
            var sim = new Simulator(client, new IPEndPoint(IPAddress.Loopback, 13), 0);   // not connected
            var queue = new EventQueueClient(new Uri("http://127.0.0.1/eq"), sim);
            queue.Start();
            try
            {
                // it used to poll again at once after every answer, for as long as the queue lived
                Assert.That(SpinWait.SpinUntil(() => !queue.Running, 2000), Is.True, "the queue stopped");
                Thread.Sleep(300);
                Assert.That(polls, Is.EqualTo(1));
            }
            finally { queue.Dispose(); }
        }

        [Test]
        public void ASeedAnswerReadAsTheCapabilitiesAreDisconnected_StartsNoEventQueue()
        {
            var release = new TaskCompletionSource<bool>();
            Caps? caps = null;
            var eventQueuePolls = 0;
            var server = new Server(async (request, token) =>
            {
                if (request.RequestUri!.AbsolutePath == "/eq")
                {
                    Interlocked.Increment(ref eventQueuePolls);
                    await Task.Delay(Timeout.Infinite, token);   // a long poll, held until the queue stops
                }

                await release.Task;
                var seed = Encoding.UTF8.GetBytes("<llsd><map><key>EventQueueGet</key><uri>http://127.0.0.1/eq</uri></map></llsd>");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    // the capabilities are disconnected just as the last of the answer is read
                    Content = new StreamContent(new ActionAtEnd(seed, () => caps!.Disconnect(true)))
                };
            });
            var client = new GridClient { HttpCapsClient = new HttpCapsClient(server) };
            NetworkConnected.SetValue(client.Network, true);
            var sim = new Simulator(client, new IPEndPoint(IPAddress.Loopback, 13), 0) { connected = true };

            caps = new Caps(sim, new Uri("http://127.0.0.1/seed"));
            using var handled = new ManualResetEventSlim(false);
            caps.CapabilitiesReceived += (_, _) => handled.Set();
            release.SetResult(true);
            try
            {
                Assert.That(handled.Wait(5000), Is.True, "the seed answer was handled");
                Thread.Sleep(300);

                // it used to start the queue, which nothing would ever stop
                Assert.That(caps.IsEventQueueRunning, Is.False);
                Assert.That(eventQueuePolls, Is.EqualTo(0));
            }
            finally { caps.Disconnect(true); }
        }
    }
}
