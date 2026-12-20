// 마이크 권한 결과를 기다렸다 듣기 시작하는 규칙 시험(허용·거절·결과 제한 시간·초점 없는 동안 멈춤·초점 복귀 유예·정지 뒤 늦은 허용)
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class PermissionWaitTests
    {
        [Test]
        public void NotWaitingDoesNothing()
        {
            var wait = new PermissionWait();
            Assert.That(wait.IsWaiting, Is.False);
            Assert.That(wait.Update(1, granted: true, denied: false), Is.EqualTo(PermissionWaitResult.None));
        }

        [Test]
        public void GrantStartsListening()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            Assert.That(wait.IsWaiting, Is.True);
            Assert.That(wait.Update(10.5, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.Update(10.6, granted: true, denied: false), Is.EqualTo(PermissionWaitResult.Granted));
            Assert.That(wait.IsWaiting, Is.False);
            Assert.That(wait.Update(10.7, granted: true, denied: false), Is.EqualTo(PermissionWaitResult.None), "결과는 한 번만 냅니다.");
        }

        [Test]
        public void DeniedAnswerEndsAsDenied()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            Assert.That(wait.Update(10.5, granted: false, denied: true), Is.EqualTo(PermissionWaitResult.Denied));
            Assert.That(wait.IsWaiting, Is.False);
        }

        [Test]
        public void NoResultEndsAfterResultSeconds()
        {
            // 결과 알림이 끝내 오지 않으면 요청 뒤 2초에 지금 권한(없음)으로 정리합니다.
            var wait = new PermissionWait();
            wait.Start(10);
            Assert.That(PermissionWait.ResultSeconds, Is.EqualTo(2.0));
            Assert.That(wait.Update(11.99, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.Update(12, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.TimedOut));
            Assert.That(wait.IsWaiting, Is.False);
        }

        [Test]
        public void GrantSeenAtTimeoutStillListens()
        {
            // 결과 알림 없이 권한이 생겼으면 제한 시간이 지나도 허용으로 봅니다.
            var wait = new PermissionWait();
            wait.Start(10);
            Assert.That(wait.Update(15, granted: true, denied: false), Is.EqualTo(PermissionWaitResult.Granted));
        }

        [Test]
        public void TimeWithoutFocusIsNotCounted()
        {
            // 권한 창이 앱을 멈추거나 초점을 가져간 동안은 사용자가 창을 보는 중이라 정리하지 않습니다.
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            Assert.That(wait.Update(30, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.IsWaiting, Is.True);
        }

        [Test]
        public void FocusReturnWaitsOneSecondForTheAnswer()
        {
            // 창을 2초 넘게 보고 닫으면, 돌아온 뒤 1초 동안은 늦게 오는 결과 알림을 기다립니다.
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            wait.FocusChanged(true, 20);
            Assert.That(PermissionWait.FocusReturnSeconds, Is.EqualTo(1.0));
            Assert.That(wait.Update(20, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.Update(20.99, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.Update(21, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.TimedOut));
        }

        [Test]
        public void AnswerDuringFocusReturnGraceIsUsed()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            wait.FocusChanged(true, 20);
            Assert.That(wait.Update(20.3, granted: false, denied: true), Is.EqualTo(PermissionWaitResult.Denied));
        }

        [Test]
        public void QuickFocusReturnStillWaitsForResultSeconds()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            wait.FocusChanged(true, 10.5);
            Assert.That(wait.Update(11.9, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting));
            Assert.That(wait.Update(12, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.TimedOut));
        }

        [Test]
        public void RepeatedFocusEventsKeepTheLatestReturn()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            wait.FocusChanged(false, 10.2);
            wait.FocusChanged(true, 15);
            wait.FocusChanged(true, 15.5);
            Assert.That(wait.Update(15.9, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.Waiting), "두 번째 복귀 알림은 새 복귀가 아닙니다.");
            Assert.That(wait.Update(16, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.TimedOut));
        }

        [Test]
        public void StopIgnoresLateGrant()
        {
            // 기다리는 중 취소·정지·숨김 뒤 늦게 허용돼도 듣기를 시작하지 않습니다.
            var wait = new PermissionWait();
            wait.Start(10);
            wait.Stop();
            Assert.That(wait.IsWaiting, Is.False);
            Assert.That(wait.Update(10.5, granted: true, denied: false), Is.EqualTo(PermissionWaitResult.None));
        }

        [Test]
        public void RestartForgetsEarlierFocusLoss()
        {
            var wait = new PermissionWait();
            wait.Start(10);
            wait.FocusChanged(false, 10.1);
            wait.Stop();
            wait.FocusChanged(true, 11);
            wait.Start(20);
            Assert.That(wait.Update(22, granted: false, denied: false), Is.EqualTo(PermissionWaitResult.TimedOut));
        }
    }
}
