// 덮는 방식 웹뷰의 화면 여백 계산 시험(패널 사각형 → 네 여백, 화면 밖 처리)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class OverlayLayoutTests
    {
        [Test]
        public void BottomRightPanelGivesMarginsFromEachEdge()
        {
            // 1920×1080 화면의 오른쪽 아래(여백 28)에 놓인 390×680 패널
            var m = OverlayLayout.Margins(1920f, 1080f, 1502f, 28f, 1892f, 708f);
            Assert.That(m.Left, Is.EqualTo(1502));
            Assert.That(m.Bottom, Is.EqualTo(28));
            Assert.That(m.Right, Is.EqualTo(28));
            Assert.That(m.Top, Is.EqualTo(372));
            Assert.That(m.IsEmpty, Is.False);
        }

        [Test]
        public void FullScreenPanelHasZeroMargins()
        {
            var m = OverlayLayout.Margins(800f, 600f, 0f, 0f, 800f, 600f);
            Assert.That(m, Is.EqualTo(new OverlayMargins(0, 0, 0, 0, false)));
        }

        [Test]
        public void PanelPartlyOffScreenIsClampedToScreen()
        {
            var m = OverlayLayout.Margins(800f, 600f, -50f, -20f, 300f, 700f);
            Assert.That(m.Left, Is.EqualTo(0));
            Assert.That(m.Bottom, Is.EqualTo(0));
            Assert.That(m.Right, Is.EqualTo(500));
            Assert.That(m.Top, Is.EqualTo(0));
            Assert.That(m.IsEmpty, Is.False);
        }

        [Test]
        public void PanelFullyOffScreenIsEmpty()
        {
            Assert.That(OverlayLayout.Margins(800f, 600f, 900f, 0f, 1200f, 300f).IsEmpty, Is.True);
            Assert.That(OverlayLayout.Margins(800f, 600f, 0f, -400f, 300f, -10f).IsEmpty, Is.True);
        }

        [Test]
        public void ZeroSizedPanelOrScreenIsEmpty()
        {
            Assert.That(OverlayLayout.Margins(800f, 600f, 100f, 100f, 100f, 400f).IsEmpty, Is.True);
            Assert.That(OverlayLayout.Margins(0f, 0f, 0f, 0f, 100f, 100f).IsEmpty, Is.True);
        }

        [Test]
        public void FractionsAreRoundedAndWidthIsKept()
        {
            // 반올림해도 왼쪽 + 폭 + 오른쪽이 화면 폭과 같아야 웹뷰가 화면 밖으로 밀리지 않습니다.
            var m = OverlayLayout.Margins(1000f, 500f, 100.4f, 10.6f, 600.6f, 300.4f);
            Assert.That(m.Left, Is.EqualTo(100));
            Assert.That(m.Right, Is.EqualTo(399));
            Assert.That(m.Bottom, Is.EqualTo(11));
            Assert.That(m.Top, Is.EqualTo(200));
        }

        [Test]
        public void CornersInAnyOrderGiveSameMargins()
        {
            var a = OverlayLayout.Margins(800f, 600f, 100f, 50f, 400f, 300f);
            var b = OverlayLayout.Margins(800f, 600f, 400f, 300f, 100f, 50f);
            Assert.That(b, Is.EqualTo(a));
        }
    }
}
