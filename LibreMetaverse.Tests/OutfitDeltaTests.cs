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
using System.Collections.Generic;
using System.Linq;
using LibreMetaverse.Packets;
using LibreMetaverse.Tests.TestHelpers;
using NUnit.Framework;
using Block = LibreMetaverse.Packets.RezMultipleAttachmentsFromInvPacket.ObjectDataBlock;

namespace LibreMetaverse.Tests
{
    /// <summary>The outfit send after a server bake: only the difference between the Current Outfit folder and what's attached</summary>
    [TestFixture]
    public class OutfitDeltaTests
    {
        private const byte AttachmentAdd = 0x80;

        private static readonly UUID Body = new UUID("00000000-0000-0000-0000-000000000b0d");
        private static readonly UUID Head = new UUID("00000000-0000-0000-0000-0000000000ed");
        private static readonly UUID Hair = new UUID("00000000-0000-0000-0000-000000000a12");
        private static readonly UUID Hud = new UUID("00000000-0000-0000-0000-000000000d0d");
        private static readonly UUID Ring = new UUID("00000000-0000-0000-0000-000000000419");
        private static readonly UUID Watch = new UUID("00000000-0000-0000-0000-00000000a7c4");

        private FakeGridClient _client = null!;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeGridClient();
            _client.AddCapability("Placeholder", new Uri("http://test.invalid/placeholder"));
            _client.Self.localID = 500;
        }

        [TearDown]
        public void TearDown() => _client.Dispose();

        private static Block B(UUID item, string name, AttachmentPoint point = AttachmentPoint.Default)
            => new Block { ItemID = item, Name = Utils.StringToBytes(name), AttachmentPt = (byte)(AttachmentAdd | (byte)point) };

        /// <summary>The folder read lists a link and its target, so Hair comes twice</summary>
        private static List<Block> Outfit() => new List<Block>
        {
            B(Hair, "Hair"), B(Head, "Head"), B(Hair, "Hair"), B(Body, "Body"), B(Hud, "HUD"),
        };

        private static List<UUID> Ids(IEnumerable<Block> blocks) => blocks.Select(b => b.ItemID).ToList();

        private void Attach(uint localId, uint parentId, UUID? item)
        {
            _client.Network.CurrentSim.ObjectsPrimitives[localId] = new Primitive
            {
                LocalID = localId, ParentID = parentId, ID = UUID.Random(),
                NameValues = item == null
                    ? Array.Empty<NameValue>()
                    : new[] { new NameValue("AttachItemID", NameValue.ValueType.String,
                        NameValue.ClassType.ReadOnly, NameValue.SendtoType.SimViewer, item.Value.ToString()) },
            };
        }

        [Test]
        public void NothingToChange_WhenEverythingListedIsWornAndNothingElse()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { Head, Body, Hud, Hair });
            Assert.That(delta.IsEmpty, Is.True);
            Assert.That(delta.ToAttach, Is.Empty);
            Assert.That(delta.ToDetach, Is.Empty);
        }

        [Test]
        public void AddOnly_SendsTheMissingItemsOnceInFolderOrder()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { Head });
            Assert.That(Ids(delta.ToAttach), Is.EqualTo(new[] { Hair, Body, Hud }));
            Assert.That(delta.ToDetach, Is.Empty);
        }

        [Test]
        public void AddOnly_FromNothingWorn_SendsEveryItemOnce()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), Array.Empty<UUID>());
            Assert.That(Ids(delta.ToAttach), Is.EqualTo(new[] { Hair, Head, Body, Hud }));
            Assert.That(delta.ToDetach, Is.Empty);
        }

        [Test]
        public void RemoveOnly_DetachesWhatTheFolderDoesNotList()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { Hair, Head, Ring, Body, Hud });
            Assert.That(delta.ToAttach, Is.Empty);
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void EmptyFolder_DetachesEverythingWorn()
        {
            var delta = AppearanceManager.DiffOutfit(new List<Block>(), new[] { Hair, Ring });
            Assert.That(delta.ToAttach, Is.Empty);
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Hair, Ring }));
        }

        [Test]
        public void Mixed_AttachesTheMissingAndDetachesTheUnlisted()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { Ring, Head, Body, Watch });
            Assert.That(Ids(delta.ToAttach), Is.EqualTo(new[] { Hair, Hud }));
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Ring, Watch }));
        }

        [Test]
        public void SameAttachmentPoint_ItemsAreMatchedByItemAndAddedAlongside()
        {
            var outfit = new List<Block> { B(Ring, "Ring", AttachmentPoint.LeftHand), B(Watch, "Watch", AttachmentPoint.LeftHand) };

            var delta = AppearanceManager.DiffOutfit(outfit, new[] { Ring });
            Assert.That(Ids(delta.ToAttach), Is.EqualTo(new[] { Watch }));
            Assert.That(delta.ToAttach[0].AttachmentPt, Is.EqualTo((byte)(AttachmentAdd | (byte)AttachmentPoint.LeftHand)),
                "added next to the ring, not replacing it");
            Assert.That(delta.ToDetach, Is.Empty);

            // the folder keeps only the ring: the watch on the same point comes off, the ring stays
            delta = AppearanceManager.DiffOutfit(outfit.Take(1), new[] { Ring, Watch });
            Assert.That(delta.ToAttach, Is.Empty);
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Watch }));
        }

        [Test]
        public void TemporaryAttachmentWithoutAnItem_IsNeverDetached()
        {
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { UUID.Zero, Hair, Head, Body, Hud });
            Assert.That(delta.IsEmpty, Is.True);
        }

        [Test]
        public void AttachedOutsideTheFolder_IsDetached()
        {
            // e.g. something a script attached from our inventory that the folder has no link for
            var delta = AppearanceManager.DiffOutfit(Outfit(), new[] { Hair, Head, Body, Hud, Watch, Watch });
            Assert.That(delta.ToAttach, Is.Empty);
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Watch }), "once, even if seen twice");
        }

        [Test]
        public void CurrentSim_CountsOurAttachmentRootsOnly()
        {
            Attach(600, 500, Head);     // on us
            Attach(601, 600, Hair);     // a child prim of an attachment, not an attachment root
            Attach(602, 777, Body);     // someone else's
            Attach(603, 500, Ring);     // on us, not in the folder
            Attach(604, 500, null);     // temporary: no inventory item

            var delta = _client.Appearance.ComputeOutfitDelta(Outfit());
            Assert.That(Ids(delta.ToAttach), Is.EqualTo(new[] { Hair, Body, Hud }));
            Assert.That(delta.ToDetach, Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void CurrentSim_EverythingAttached_LeavesNothingToSend()
        {
            uint lid = 600;
            foreach (var item in new[] { Hair, Head, Body, Hud }) Attach(lid++, 500, item);
            var delta = _client.Appearance.ComputeOutfitDelta(Outfit());
            Assert.That(delta.IsEmpty, Is.True);
            Assert.That(_client.Appearance.MakeOutfitAttachPacket(delta.ToAttach), Is.Null);
        }

        [Test]
        public void AttachPacket_NeverDetachesEverythingFirst()
        {
            var packet = _client.Appearance.MakeOutfitAttachPacket(new List<Block> { B(Hair, "Hair"), B(Body, "Body") });
            Assert.That(packet, Is.Not.Null);
            Assert.That(packet!.HeaderData.FirstDetachAll, Is.False);
            Assert.That(packet.HeaderData.TotalObjects, Is.EqualTo(2));
            Assert.That(Ids(packet.ObjectData), Is.EqualTo(new[] { Hair, Body }));
        }

        [Test]
        public void AttachPacket_NoneWhenThereIsNothingToAdd()
        {
            Assert.That(_client.Appearance.MakeOutfitAttachPacket(new List<Block>()), Is.Null);
        }
    }
}
