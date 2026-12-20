using System.Net;
using LibreMetaverse.Tests.TestHelpers;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    /// <summary>
    /// Simulator.Terrain used to be written at y*16+x (TerrainManager.DecompressLand) but read at
    /// y*_patchesX+x (Simulator.TerrainHeightAtPoint). Only correct for a 256m region, where
    /// _patchesX is 16 - any larger var region silently overwrote patches at the wrong index, or
    /// threw IndexOutOfRangeException and lost the rest of the LayerData packet. Fixed by indexing
    /// both sides through Simulator.PatchesX/PatchesY.
    /// </summary>
    public class TerrainPatchIndexingTests
    {
        private static Simulator MakeSimulator(uint sizeX, uint sizeY)
        {
            var client = new FakeGridClient();
            client.Settings.World.StoreLandPatches = true;
            return new Simulator(client, new IPEndPoint(IPAddress.Loopback, 0), 0, sizeX, sizeY);
        }

        [Test]
        public void PatchCounts_ScaleWithRegionSize()
        {
            var sim256 = MakeSimulator(256, 256);
            Assert.That(sim256.PatchesX, Is.EqualTo(16));
            Assert.That(sim256.PatchesY, Is.EqualTo(16));
            Assert.That(sim256.Terrain.Length, Is.EqualTo(256));

            var sim512 = MakeSimulator(512, 512);
            Assert.That(sim512.PatchesX, Is.EqualTo(32));
            Assert.That(sim512.PatchesY, Is.EqualTo(32));
            Assert.That(sim512.Terrain.Length, Is.EqualTo(1024));
        }

        // The exact collision from the bug report: with a hardcoded stride of 16, patch (16,0) and
        // patch (0,1) both landed at index 16 in a 512m region. Indexing by PatchesX keeps them apart.
        [Test]
        public void VarRegion_PatchesAtDifferentCoordinates_DontCollide()
        {
            var sim = MakeSimulator(512, 512);

            var patchA = new TerrainPatch { X = 16, Y = 0, Data = MakeHeightmap(100f) };
            var patchB = new TerrainPatch { X = 0, Y = 1, Data = MakeHeightmap(200f) };

            sim.Terrain[patchA.Y * sim.PatchesX + patchA.X] = patchA;
            sim.Terrain[patchB.Y * sim.PatchesX + patchB.X] = patchB;

            Assert.That(sim.TerrainHeightAtPoint(16 * 16, 0, out var heightA), Is.True);
            Assert.That(heightA, Is.EqualTo(100f));

            Assert.That(sim.TerrainHeightAtPoint(0, 1 * 16, out var heightB), Is.True);
            Assert.That(heightB, Is.EqualTo(200f));
        }

        // Case 2 from the bug report: a patch whose index the old hardcoded-16 formula would have
        // thrown IndexOutOfRangeException for, with a 256x256-size Terrain array. The fixed formula
        // keeps it in range for the region's real size instead.
        [Test]
        public void VarRegion_FarPatch_StaysInBounds()
        {
            var sim = MakeSimulator(512, 512);
            var patch = new TerrainPatch { X = 0, Y = 16, Data = MakeHeightmap(50f) };

            int index = patch.Y * sim.PatchesX + patch.X;
            Assert.That(index, Is.LessThan(sim.Terrain.Length));

            sim.Terrain[index] = patch;
            Assert.That(sim.TerrainHeightAtPoint(0, 16 * 16, out var height), Is.True);
            Assert.That(height, Is.EqualTo(50f));
        }

        private static float[] MakeHeightmap(float value)
        {
            var data = new float[16 * 16];
            for (int i = 0; i < data.Length; i++) data[i] = value;
            return data;
        }
    }
}
