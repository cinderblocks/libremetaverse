using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LibreMetaverse.Packets;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    [TestFixture]
    public class AssetTransferHeaderRaceTests
    {
        private const int PacketSize = 1000;

        private GridClient _client;
        private string _cacheDir;

        [SetUp]
        public void SetUp()
        {
            _cacheDir = Path.Combine(Path.GetTempPath(), "lmv-transfer-header-race-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_cacheDir);
            _client = new GridClient();
            _client.Settings.AssetCache.Enabled = false;
            _client.Settings.AssetCache.Dir = _cacheDir;
        }

        [TearDown]
        public void TearDown()
        {
            _client.Dispose();
            try { Directory.Delete(_cacheDir, true); }
            catch (IOException) { }
        }

        [Test]
        public async Task InventoryAsset_WhoseDataArrivesRightBehindItsHeader_Completes()
        {
            // Each packet is handled on a thread of its own, so data can be handled while the header still is.
            // A data packet dropped then is never sent again (it was acknowledged), and the transfer never ends.
            var data = new byte[48918];
            new Random(1).NextBytes(data);
            const int transfers = 2000;

            for (int i = 0; i < transfers; i++)
            {
                var id = UUID.Random();
                var request = _client.Assets.RequestInventoryAssetAsync(UUID.Random(), UUID.Random(), UUID.Zero,
                    UUID.Random(), AssetType.Notecard, true, id);

                var header = new TransferInfoPacket();
                header.TransferInfo.TransferID = id;
                header.TransferInfo.Status = (int)StatusCode.OK;
                header.TransferInfo.Size = data.Length;
                header.TransferInfo.Params = new byte[100];
                _client.Network.PacketEvents.RaiseEvent(PacketType.TransferInfo, header, null);

                for (int n = 0; n * PacketSize < data.Length; n++)
                {
                    var part = new TransferPacketPacket();
                    part.TransferData.TransferID = id;
                    part.TransferData.Packet = n;
                    part.TransferData.Data = data.Skip(n * PacketSize).Take(PacketSize).ToArray();
                    _client.Network.PacketEvents.RaiseEvent(PacketType.TransferPacket, part, null);
                }

                Assert.That(await Task.WhenAny(request, Task.Delay(5000)), Is.SameAs(request), $"transfer {i} never completed");
                Assert.That((await request)?.AssetData, Is.EqualTo(data));
            }
        }
    }
}
