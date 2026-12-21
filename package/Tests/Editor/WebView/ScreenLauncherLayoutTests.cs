// 데스크톱 런처 버튼을 끌어 옮길 때의 간격 계산 시험(버튼 화면 안 가둠, 패널 자리, 끄는 동안의 간격, 작은 화면)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class ScreenLauncherLayoutTests
    {
        private const float Near = 28f;
        private const float FarSide = 28f;
        private const float FarTop = 20f;

        [Test]
        public void ButtonGapInsideScreenIsKept()
        {
            Assert.That(ScreenLauncherLayout.ClampButtonGap(28f, 1920f, 180f), Is.EqualTo(28f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(200f, 1920f, 180f), Is.EqualTo(200f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(0f, 1920f, 180f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(1740f, 1920f, 180f), Is.EqualTo(1740f), "버튼이 반대쪽 끝에 닿는 자리까지는 그대로입니다.");
        }

        [Test]
        public void ButtonGapIsClampedSoTheButtonStaysOnScreen()
        {
            Assert.That(ScreenLauncherLayout.ClampButtonGap(-50f, 1920f, 84f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(5000f, 1080f, 84f), Is.EqualTo(996f));
        }

        [Test]
        public void SmallerWindowClampsAndLargerWindowGivesTheKeptGapBack()
        {
            // 저장한 간격은 그대로 두고 놓을 때마다 가두므로, 창을 다시 키우면 둔 자리로 돌아갑니다.
            Assert.That(ScreenLauncherLayout.ClampButtonGap(1500f, 800f, 84f), Is.EqualTo(716f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(900f, 600f, 84f), Is.EqualTo(516f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(1500f, 1920f, 84f), Is.EqualTo(1500f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(900f, 1080f, 84f), Is.EqualTo(900f));
        }

        [Test]
        public void UnknownScreenSizeLeavesTheButtonGap()
        {
            Assert.That(ScreenLauncherLayout.ClampButtonGap(300f, 0f, 84f), Is.EqualTo(300f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(300f, -1f, 84f), Is.EqualTo(300f));
        }

        [Test]
        public void ScreenSmallerThanTheButtonPutsItAtTheEdge()
        {
            Assert.That(ScreenLauncherLayout.ClampButtonGap(28f, 60f, 84f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(28f, 84f, 84f), Is.EqualTo(0f));
        }

        [Test]
        public void PanelKeepsItsPlaceWhenTheButtonIsNotMoved()
        {
            Assert.That(ScreenLauncherLayout.PanelGap(28f, 1920f, 390f, Near, FarSide), Is.EqualTo(28f));
            Assert.That(ScreenLauncherLayout.PanelGap(28f, 1080f, 680f, Near, FarTop), Is.EqualTo(28f));
        }

        [Test]
        public void PanelOpensWhereTheButtonIs()
        {
            Assert.That(ScreenLauncherLayout.PanelGap(200f, 1920f, 390f, Near, FarSide), Is.EqualTo(200f));
            Assert.That(ScreenLauncherLayout.PanelGap(300f, 1080f, 680f, Near, FarTop), Is.EqualTo(300f));
        }

        [Test]
        public void PanelStaysOnScreenWithMargins()
        {
            // 버튼이 화면 끝(간격 0)에 있어도 패널은 가까운 쪽 여백을 지킵니다.
            Assert.That(ScreenLauncherLayout.PanelGap(0f, 1920f, 390f, Near, FarSide), Is.EqualTo(28f));
            // 버튼이 반대쪽 끝에 있으면 패널은 먼 쪽 여백까지만 갑니다.
            Assert.That(ScreenLauncherLayout.PanelGap(1836f, 1920f, 390f, Near, FarSide), Is.EqualTo(1502f));
            Assert.That(ScreenLauncherLayout.PanelGap(996f, 1080f, 680f, Near, FarTop), Is.EqualTo(380f));
        }

        [Test]
        public void ScreenTooSmallForThePanelUsesTheNearMargin()
        {
            Assert.That(ScreenLauncherLayout.PanelGap(200f, 400f, 390f, Near, FarSide), Is.EqualTo(28f));
            Assert.That(ScreenLauncherLayout.PanelGap(200f, 600f, 552f, Near, FarTop), Is.EqualTo(28f), "패널 높이가 화면 - 48로 줄어든 화면에서는 아래 여백 그대로입니다.");
            Assert.That(ScreenLauncherLayout.PanelGap(200f, 0f, 390f, Near, FarSide), Is.EqualTo(28f), "화면 크기를 모르면 기본 자리입니다.");
        }

        [Test]
        public void NegativeFarMarginIsTreatedAsZero()
        {
            // 장면의 패널 아래 여백이 위쪽 몫(48)보다 크면 먼 쪽 여백이 음수로 들어옵니다. 패널이 화면 밖으로 나가면 안 됩니다.
            Assert.That(ScreenLauncherLayout.PanelGap(900f, 1080f, 680f, 80f, -32f), Is.EqualTo(400f));
        }

        [Test]
        public void CanvasScaleFollowsTheMatchSetting()
        {
            // 기준 1920×1080. 맞춤 0.5는 두 비율의 로그 평균입니다.
            Assert.That(ScreenLauncherLayout.CanvasScale(1920f, 1080f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 0.5f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 2160f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 0.5f), Is.EqualTo(2f).Within(1e-4f));
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 1080f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 0f), Is.EqualTo(2f).Within(1e-4f));
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 1080f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 1080f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 0.5f), Is.EqualTo(1.41421f).Within(1e-4f));
        }

        [Test]
        public void CanvasScaleForExpandAndShrink()
        {
            // 넓히기는 작은 비율, 줄이기는 큰 비율을 씁니다(맞춤 값은 쓰지 않음).
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 1080f, 1920f, 1080f, ScreenMatch.Expand, 0.5f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ScreenLauncherLayout.CanvasScale(3840f, 1080f, 1920f, 1080f, ScreenMatch.Shrink, 0.5f), Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void CanvasScaleIsZeroWhenSizesAreUnknown()
        {
            Assert.That(ScreenLauncherLayout.CanvasScale(0f, 1080f, 1920f, 1080f, ScreenMatch.WidthOrHeight, 0.5f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.CanvasScale(1920f, 0f, 1920f, 1080f, ScreenMatch.Expand, 0.5f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.CanvasScale(1920f, 1080f, 0f, 1080f, ScreenMatch.Shrink, 0.5f), Is.EqualTo(0f));
        }

        [Test]
        public void InvalidGapBecomesZero()
        {
            Assert.That(ScreenLauncherLayout.ClampButtonGap(float.NaN, 1920f, 84f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(float.NaN, 0f, 84f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampButtonGap(float.PositiveInfinity, 0f, 84f), Is.EqualTo(0f), "화면 크기를 몰라도 끝없는 값은 두지 않습니다.");
            Assert.That(ScreenLauncherLayout.PanelGap(float.NaN, 1920f, 390f, Near, FarSide), Is.EqualTo(28f));
        }

        [Test]
        public void DraggingRightShrinksTheRightGapAndDraggingUpGrowsTheBottomGap()
        {
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, 1f, true), Is.EqualTo(100f));
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, -100f, 1f, true), Is.EqualTo(300f));
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, 1f, false), Is.EqualTo(300f));
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, -100f, 1f, false), Is.EqualTo(100f));
        }

        [Test]
        public void DragUsesTheCanvasScale()
        {
            // 화면 100픽셀은 배율 2에서 캔버스 50, 배율 0.5에서 캔버스 200입니다.
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, 2f, true), Is.EqualTo(150f));
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, 0.5f, false), Is.EqualTo(400f));
        }

        [Test]
        public void InvalidScaleIsTreatedAsOne()
        {
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, 0f, true), Is.EqualTo(100f));
            Assert.That(ScreenLauncherLayout.DraggedGap(200f, 100f, float.NaN, true), Is.EqualTo(100f));
        }

        [Test]
        public void ImageInsetLeavesTheVisiblePartOfTheButton()
        {
            // 156짜리 그림의 둘레 36이 그림자·투명 여백이면 보이는 버튼은 84입니다.
            Assert.That(ScreenLauncherLayout.VisibleSize(156f, 36f), Is.EqualTo(84f));
            Assert.That(ScreenLauncherLayout.VisibleSize(180f, 0f), Is.EqualTo(180f));
        }

        [Test]
        public void ImageInsetIsKeptBetweenZeroAndHalfTheButton()
        {
            Assert.That(ScreenLauncherLayout.ClampInset(36f, 156f), Is.EqualTo(36f));
            Assert.That(ScreenLauncherLayout.ClampInset(-10f, 156f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampInset(100f, 156f), Is.EqualTo(78f), "여백이 버튼 절반을 넘으면 보이는 부분이 없어지는 데까지만 받습니다.");
            Assert.That(ScreenLauncherLayout.ClampInset(float.NaN, 156f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampInset(float.PositiveInfinity, 156f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampInset(36f, 0f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.ClampInset(36f, float.NaN), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.VisibleSize(156f, 100f), Is.EqualTo(0f));
            Assert.That(ScreenLauncherLayout.VisibleSize(156f, -10f), Is.EqualTo(156f));
        }

        [Test]
        public void VisiblePartSitsAtTheGapWhileTheImageHangsPastIt()
        {
            // 보이는 버튼(84)을 화면 끝에서 28에 두면 그림 사각형(156)의 간격은 28 - 36 = -8입니다(그림자 자리가 화면 밖으로 나감).
            var visible = ScreenLauncherLayout.VisibleSize(156f, 36f);
            var gap = ScreenLauncherLayout.ClampButtonGap(28f, 1920f, visible);
            Assert.That(gap - ScreenLauncherLayout.ClampInset(36f, 156f), Is.EqualTo(-8f));
            // 반대쪽 끝으로 끌면 보이는 버튼이 화면 안에 남는 데까지 갑니다.
            Assert.That(ScreenLauncherLayout.ClampButtonGap(5000f, 1920f, visible), Is.EqualTo(1836f));
        }
    }
}
