// 열린 XR 패널이 머리에서 멀어지면 저절로 최소화하는 규칙 시험(기본 3m, 같은 값은 안쪽, 0이면 끔, 움직이는 중엔 안 봄)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class PanelLeaveTests
    {
        [Test]
        public void DefaultMatchesOtherEngine()
        {
            Assert.That(PanelLeave.DefaultDistance, Is.EqualTo(3f));
        }

        [Test]
        public void MinimizesOnlyBeyondDistance()
        {
            Assert.That(PanelLeave.ShouldMinimize(true, 2.9f, 3f), Is.False);
            Assert.That(PanelLeave.ShouldMinimize(true, 3f, 3f), Is.False, "같은 거리는 안쪽으로 봅니다.");
            Assert.That(PanelLeave.ShouldMinimize(true, 3.1f, 3f), Is.True);
            Assert.That(PanelLeave.ShouldMinimize(true, 10f, 3f), Is.True);
        }

        [Test]
        public void DistanceIsConfigurable()
        {
            Assert.That(PanelLeave.ShouldMinimize(true, 4.9f, 5f), Is.False);
            Assert.That(PanelLeave.ShouldMinimize(true, 5.1f, 5f), Is.True);
        }

        [Test]
        public void ZeroOrNegativeDistanceTurnsItOff()
        {
            Assert.That(PanelLeave.ShouldMinimize(true, 100f, 0f), Is.False);
            Assert.That(PanelLeave.ShouldMinimize(true, 100f, -1f), Is.False);
        }

        [Test]
        public void OnlyASettledOpenPanelIsChecked()
        {
            // 접혔거나, 열리는·불러오는 중이면 보지 않습니다.
            Assert.That(PanelLeave.ShouldMinimize(false, 10f, 3f), Is.False);
        }

        [Test]
        public void InvalidDistanceDoesNotMinimize()
        {
            Assert.That(PanelLeave.ShouldMinimize(true, float.NaN, 3f), Is.False);
            Assert.That(PanelLeave.ShouldMinimize(true, 10f, float.NaN), Is.False);
        }
    }
}
