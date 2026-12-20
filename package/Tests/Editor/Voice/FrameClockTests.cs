// 한 프레임 안에서는 같은 시각을 돌려주는 시계 시험(같은 프레임의 권한 창 판단이 컴포넌트마다 어긋나지 않음)
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class FrameClockTests
    {
        [Test]
        public void SameFrameKeepsFirstTime()
        {
            var clock = new FrameClock();
            Assert.That(clock.Now(frame: 5, realtime: 10.0), Is.EqualTo(10.0));
            Assert.That(clock.Now(frame: 5, realtime: 10.3), Is.EqualTo(10.0));
            Assert.That(clock.Now(frame: 6, realtime: 10.4), Is.EqualTo(10.4));
            Assert.That(clock.Now(frame: 6, realtime: 11.0), Is.EqualTo(10.4));
        }

        [Test]
        public void FirstFrameZeroIsAFrameToo()
        {
            var clock = new FrameClock();
            Assert.That(clock.Now(frame: 0, realtime: 1.0), Is.EqualTo(1.0));
            Assert.That(clock.Now(frame: 0, realtime: 2.0), Is.EqualTo(1.0));
        }

        // 같은 프레임에 일시 정지 알림을 받는 두 컴포넌트가 2초 경계 양쪽에서 읽어도 같은 답입니다.
        [Test]
        public void PauseJudgementsInOneFrameAgreeAcrossTheDialogBoundary()
        {
            var clock = new FrameClock();
            var gate = new PermissionRequestGate();
            gate.Requested(clock.Now(frame: 1, realtime: 100.0));
            var first = gate.RequestedRecently(clock.Now(frame: 40, realtime: 101.999));
            var second = gate.RequestedRecently(clock.Now(frame: 40, realtime: 102.001));
            Assert.That(first, Is.True);
            Assert.That(second, Is.EqualTo(first));
            Assert.That(gate.RequestedRecently(clock.Now(frame: 41, realtime: 102.01)), Is.False, "다음 프레임은 새 시각으로 봅니다.");
        }
    }
}
