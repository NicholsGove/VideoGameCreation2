// Shown in Window > General > Test Runner (EditMode).
using System.Text;
using Farrowgate.Platform;
using NUnit.Framework;

namespace Farrowgate.Tests
{
    public class PlayThroughTests
    {
        [Test]
        public void ContentLoads()
        {
            var g = new Game(DiskFiles.Default(), new MemoryHost());
            Assert.Greater(g.Data.items.Count, 20);
            Assert.Greater(g.Data.weapons.Count, 3);
            Assert.IsTrue(g.Art.HasProp("gate_home"));
        }

        [Test]
        public void WholeSlicePlaysThrough()
        {
            var g = new Game(DiskFiles.Default(), new MemoryHost());
            g.Rnd = new Rng(20260);
            var log = new StringBuilder();
            var test = new SmokeTest(g, s => log.AppendLine(s));
            Assert.IsTrue(test.Run(), log.ToString());
        }

        [Test]
        public void FocusedTestsPass()
        {
            var log = new StringBuilder();
            int failed = TestRunner.RunAll(DiskFiles.Default(), AllTests.List(), s => log.AppendLine(s));
            Assert.AreEqual(0, failed, log.ToString());
        }

        [Test]
        public void SoundsAreSynthesised()
        {
            var sounds = SfxSynth.BuildAll();
            Assert.IsTrue(sounds.ContainsKey("shot"));
            Assert.Greater(sounds["gate"].Length, 1000);
        }
    }
}
