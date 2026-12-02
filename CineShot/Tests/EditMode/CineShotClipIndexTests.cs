using CineShot.Editor;
using NUnit.Framework;

namespace CineShot.Tests
{
    public class CineShotClipIndexTests
    {
        [Test]
        public void Covering_PicksLatestStartAmongOverlaps()
        {
            var starts = new[] { 0d, 4d, 8d, 8.2d };
            var ends = new[] { 5d, 9d, 12d, 10d };
            Assert.AreEqual(0, CineShotClipIndex.FindCovering(1d, starts, ends, 4));
            Assert.AreEqual(1, CineShotClipIndex.FindCovering(6d, starts, ends, 4));
            Assert.AreEqual(3, CineShotClipIndex.FindCovering(8.5d, starts, ends, 4));
            Assert.AreEqual(2, CineShotClipIndex.FindCovering(11d, starts, ends, 4));
            Assert.AreEqual(-1, CineShotClipIndex.FindCovering(12d, starts, ends, 4));
            Assert.AreEqual(-1, CineShotClipIndex.FindCovering(-0.1d, starts, ends, 4));
        }

        [Test]
        public void Previous_IsLastClipThatStartedEarlier()
        {
            var starts = new[] { 0d, 4d, 8d, 12d };
            Assert.AreEqual(-1, CineShotClipIndex.FindPrevious(0d, starts, 4));
            Assert.AreEqual(0, CineShotClipIndex.FindPrevious(4d, starts, 4));
            Assert.AreEqual(2, CineShotClipIndex.FindPrevious(12d, starts, 4));
            Assert.AreEqual(3, CineShotClipIndex.FindPrevious(20d, starts, 4));
        }

        [Test]
        public void Covering_SequentialHundredClips()
        {
            const int n = 200;
            var starts = new double[n];
            var ends = new double[n];
            for (int i = 0; i < n; i++)
            {
                starts[i] = i * 2d;
                ends[i] = starts[i] + 2d;
            }
            Assert.AreEqual(0, CineShotClipIndex.FindCovering(0d, starts, ends, n));
            Assert.AreEqual(50, CineShotClipIndex.FindCovering(100.5d, starts, ends, n));
            Assert.AreEqual(199, CineShotClipIndex.FindCovering(398.9d, starts, ends, n));
            Assert.AreEqual(-1, CineShotClipIndex.FindCovering(400d, starts, ends, n));
        }
    }
}
