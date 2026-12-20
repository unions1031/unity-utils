// 데스크톱 런처 버튼의 누름 하나가 클릭인지 끌기인지 가르는 상태 시험(기준 거리, 다른 포인터, 새 누름이 앞 누름을 대신함, 취소 뒤 늦은 뗌)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class LauncherDragGestureTests
    {
        private const float Threshold = 10f;

        private LauncherDragGesture _gesture;

        [SetUp]
        public void SetUp()
        {
            _gesture = new LauncherDragGesture();
        }

        [Test]
        public void PressAndReleaseInPlaceIsAClick()
        {
            Assert.That(_gesture.Press(1), Is.False);
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Click));
        }

        [Test]
        public void ReleaseWithinThresholdIsAClickAndBeyondIsAFlick()
        {
            // 끌기 시작 알림 없이 뗀 경우(누른 다음 프레임에 옮기며 뗌)는 뗄 때 거리로 가릅니다.
            _gesture.Press(1);
            Assert.That(_gesture.Release(1, 3f, 4f, Threshold), Is.EqualTo(LauncherRelease.Click), "5픽셀은 기준 안입니다.");
            _gesture.Press(1);
            Assert.That(_gesture.Release(1, 6f, 8f, Threshold), Is.EqualTo(LauncherRelease.Flick), "기준과 같은 거리부터 끌기입니다(입력 모듈과 같은 판정).");
            _gesture.Press(1);
            Assert.That(_gesture.Release(1, -60f, 0f, Threshold), Is.EqualTo(LauncherRelease.Flick));
        }

        [Test]
        public void NoMovementIsAClickEvenWithZeroThreshold()
        {
            _gesture.Press(1);
            Assert.That(_gesture.Release(1, 0f, 0f, 0f), Is.EqualTo(LauncherRelease.Click), "움직이지 않았으면 기준이 0이어도 클릭입니다.");
            _gesture.Press(1);
            Assert.That(_gesture.Release(1, 1f, 0f, 0f), Is.EqualTo(LauncherRelease.Flick));
        }

        [Test]
        public void DragThenReleaseEndsTheDrag()
        {
            _gesture.Press(1);
            Assert.That(_gesture.StartDrag(1), Is.True);
            Assert.That(_gesture.IsDragging(1), Is.True);
            Assert.That(_gesture.StartDrag(1), Is.False, "끄는 중에 다시 시작하지 않습니다.");
            Assert.That(_gesture.Release(1, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.DragEnd));
            Assert.That(_gesture.IsDragging(1), Is.False);
            Assert.That(_gesture.Release(1, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked), "같은 누름의 뗌은 한 번만 받습니다.");
        }

        [Test]
        public void OnlyTheReleaseOfTheCurrentPressMayClick()
        {
            // 버튼이 숨어 버려진 누름이나 앞서 누른 다른 포인터의 뗌에 딸린 클릭으로 패널을 열지 않습니다.
            Assert.That(LauncherDragGesture.AllowsClick(LauncherRelease.Click), Is.True);
            Assert.That(LauncherDragGesture.AllowsClick(LauncherRelease.Ignore), Is.False);
            Assert.That(LauncherDragGesture.AllowsClick(LauncherRelease.Untracked), Is.True);
            Assert.That(LauncherDragGesture.AllowsClick(LauncherRelease.Flick), Is.False);
            Assert.That(LauncherDragGesture.AllowsClick(LauncherRelease.DragEnd), Is.False);

            _gesture.Press(1);
            _gesture.Cancel();
            Assert.That(LauncherDragGesture.AllowsClick(_gesture.Release(1, 0f, 0f, Threshold)), Is.False, "버려진 누름의 뗌입니다.");
            _gesture.Press(1);
            Assert.That(LauncherDragGesture.AllowsClick(_gesture.Release(1, 0f, 0f, Threshold)), Is.True, "그 뒤 새로 누른 클릭은 받습니다.");

            _gesture.Press(1);
            _gesture.Press(2);
            Assert.That(LauncherDragGesture.AllowsClick(_gesture.Release(1, 0f, 0f, Threshold)), Is.False, "앞서 누른 포인터의 뗌입니다.");
            Assert.That(LauncherDragGesture.AllowsClick(_gesture.Release(2, 0f, 0f, Threshold)), Is.True);
        }

        [Test]
        public void ReleaseOfAPressThisNeverSawLeavesTheClickAlone()
        {
            // 부품이 꺼져 있을 때(끌기를 꺼 둠) 누르고, 떼기 전에 켜지면 받지 않은 누름의 뗌이 옵니다. 버튼의 클릭을 가리면 안 됩니다.
            Assert.That(LauncherDragGesture.AllowsClick(_gesture.Release(1, 0f, 0f, Threshold)), Is.True);

            // 버린 누름의 뗌은 한 번만 가립니다. 그 뒤 받지 않은 누름의 뗌은 그대로 둡니다.
            _gesture.Press(1);
            _gesture.Cancel();
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Ignore));
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked));

            // 부품 자체가 꺼지면(끌기를 끔) 뗌을 받지 못하므로 버린 누름도 기억하지 않습니다.
            _gesture.Press(1);
            _gesture.StartDrag(1);
            Assert.That(_gesture.Forget(), Is.True, "끄는 중이었으면 끌기를 끝내라고 알립니다.");
            Assert.That(_gesture.IsDragging(1), Is.False);
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked));
            _gesture.Press(1);
            _gesture.Cancel();
            Assert.That(_gesture.Forget(), Is.False);
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked));
        }

        [Test]
        public void EventsFromAnotherPointerAreIgnored()
        {
            _gesture.Press(1);
            Assert.That(_gesture.StartDrag(2), Is.False);
            Assert.That(_gesture.IsDragging(2), Is.False);
            Assert.That(_gesture.Release(2, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked));
            Assert.That(_gesture.StartDrag(1), Is.True, "누른 포인터는 그대로 끌 수 있습니다.");
        }

        [Test]
        public void NewPressReplacesTheEarlierOne()
        {
            _gesture.Press(1);
            _gesture.StartDrag(1);
            Assert.That(_gesture.Press(2), Is.True, "끌던 중이었으면 끌기를 끝내라고 알립니다.");
            Assert.That(_gesture.IsDragging(1), Is.False);
            Assert.That(_gesture.Release(1, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.Ignore));
            Assert.That(_gesture.Release(2, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Click));
        }

        [Test]
        public void SamePointerPressingAgainAfterALostReleaseStartsFresh()
        {
            // 입력 모듈이 꺼졌다 켜지면 뗌과 끌기 끝이 오지 않습니다. 같은 포인터의 다음 누름은 새 누름입니다.
            _gesture.Press(1);
            _gesture.StartDrag(1);
            Assert.That(_gesture.Press(1), Is.True);
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Click), "다음 클릭이 막히지 않습니다.");
            _gesture.Press(1);
            Assert.That(_gesture.StartDrag(1), Is.True, "다음 끌기도 시작됩니다.");
        }

        [Test]
        public void LateReleaseAfterCancelIsIgnored()
        {
            // 끄는 도중 버튼이 숨었다 다시 보인 뒤에 오는 뗌. 누른 자리부터의 이동을 다시 더하면 안 됩니다.
            _gesture.Press(1);
            _gesture.StartDrag(1);
            Assert.That(_gesture.Cancel(), Is.True);
            Assert.That(_gesture.Cancel(), Is.False);
            Assert.That(_gesture.IsDragging(1), Is.False);
            Assert.That(_gesture.Release(1, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.Ignore));
        }

        [Test]
        public void RefusedDragCanStillBecomeAFlickOrAClick()
        {
            _gesture.Press(1);
            _gesture.StartDrag(1);
            _gesture.AbortDrag();
            Assert.That(_gesture.IsDragging(1), Is.False);
            Assert.That(_gesture.Release(1, 0f, 0f, Threshold), Is.EqualTo(LauncherRelease.Click));
        }

        [Test]
        public void ReleaseWithoutPressIsNotTracked()
        {
            Assert.That(_gesture.Release(1, 50f, 0f, Threshold), Is.EqualTo(LauncherRelease.Untracked));
            Assert.That(_gesture.StartDrag(1), Is.False);
            Assert.That(_gesture.Cancel(), Is.False);
        }
    }
}
