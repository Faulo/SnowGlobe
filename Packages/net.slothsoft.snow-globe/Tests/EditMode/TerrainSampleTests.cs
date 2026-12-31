using System;
using System.IO;
using NUnit.Framework;
using Slothsoft.SnowGlobe.Editor;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class TerrainSampleTests {
        [Test]
        public void JoinsCellCentresAcrossTheEasternEdge() {
            var west = new byte[250 * 250 * 2];
            var east = new byte[west.Length];
            west[498] = 0x28;
            west[499] = 0x23;
            east[0] = 0x32;
            east[1] = 0x23;
            var heights = new short[500 * 250];
            TerrainSample.ReadHeights(west, 0, heights);
            TerrainSample.ReadHeights(east, 1, heights);

            using var sample = new TerrainSample();
            sample.BuildGround(heights);
            var vertices = sample.ground.vertices;
            Assert.That(vertices[249], Is.EqualTo(new Vector3(249.5f, 900, 249.5f)));
            Assert.That(vertices[250], Is.EqualTo(new Vector3(250.5f, 901, 249.5f)));
            Assert.That(sample.ground.triangles[(249 * 6)..(250 * 6)], Is.EqualTo(new[] { 249, 250, 749, 749, 250, 750 }));
        }

        [Test]
        public void MissingCellsLeaveHolesWithoutAffectingCameraBounds() {
            var heights = new short[500 * 250];
            Array.Fill(heights, (short)9000);
            heights[0] = short.MinValue;
            using var sample = new TerrainSample();
            sample.BuildGround(heights);
            Assert.That(sample.ground.GetIndexCount(0), Is.EqualTo((499 * 249 - 1) * 6));
            Assert.That(sample.ground.bounds.min.y, Is.EqualTo(900f));
        }

        [Test]
        public void RejectsTruncatedHeightField() {
            Assert.Throws<InvalidDataException>(() => TerrainSample.ReadHeights(new byte[125000 - 1], 0, new short[500 * 250]));
        }
    }
}
