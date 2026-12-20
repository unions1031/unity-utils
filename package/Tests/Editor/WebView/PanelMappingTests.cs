// 패널 좌표 → 페이지 픽셀 변환 시험
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class PanelMappingTests
    {
        // 가운데 피벗 패널: 사각형 (-50,-25) 크기 100x50, 페이지 1000x500
        private static bool Map(float x, float y, out int px, out int py) =>
            PanelMapping.TryToPagePixel(x, y, -50, -25, 100, 50, 1000, 500, out px, out py);

        [Test]
        public void TopLeftCornerIsOrigin()
        {
            Assert.That(Map(-50, 25, out var x, out var y), Is.True);
            Assert.That(x, Is.EqualTo(0));
            Assert.That(y, Is.EqualTo(0));
        }

        [Test]
        public void CenterMapsToPageCenter()
        {
            Assert.That(Map(0, 0, out var x, out var y), Is.True);
            Assert.That(x, Is.EqualTo(500));
            Assert.That(y, Is.EqualTo(250));
        }

        [Test]
        public void BottomRightEdgeStaysInsidePage()
        {
            Assert.That(Map(50, -25, out var x, out var y), Is.True);
            Assert.That(x, Is.EqualTo(999));
            Assert.That(y, Is.EqualTo(499));
        }

        [TestCase(-51f, 0f)]
        [TestCase(51f, 0f)]
        [TestCase(0f, 26f)]
        [TestCase(0f, -26f)]
        [TestCase(float.NaN, 0f)]
        public void OutsidePanelIsRejected(float localX, float localY)
        {
            Assert.That(Map(localX, localY, out _, out _), Is.False);
        }

        [Test]
        public void EmptySizesAreRejected()
        {
            Assert.That(PanelMapping.TryToPagePixel(0, 0, 0, 0, 0, 10, 100, 100, out _, out _), Is.False);
            Assert.That(PanelMapping.TryToPagePixel(0, 0, 0, 0, 10, 10, 0, 100, out _, out _), Is.False);
        }
    }
}
