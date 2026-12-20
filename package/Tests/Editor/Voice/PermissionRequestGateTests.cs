// "다시 묻지 않음"으로 막힌 권한 요청을 되풀이하지 않는 규칙 시험(거절 뒤 rationale 거짓이면 막고, 권한이 생기면 풂)
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class PermissionRequestGateTests
    {
        [Test]
        public void FirstRequestIsSent()
        {
            var gate = new PermissionRequestGate();
            Assert.That(gate.ShouldRequest(false), Is.True);
            Assert.That(gate.IsBlocked, Is.False);
        }

        [Test]
        public void GrantedNeedsNoRequest()
        {
            var gate = new PermissionRequestGate();
            Assert.That(gate.ShouldRequest(true), Is.False);
        }

        [Test]
        public void DenialThatMayAskAgainKeepsRequesting()
        {
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(0), mayAskAgain: true);
            Assert.That(gate.IsBlocked, Is.False);
            Assert.That(gate.ShouldRequest(false), Is.True);
        }

        [Test]
        public void DenialThatWillNotAskAgainBlocksEveryLaterRequest()
        {
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(0), mayAskAgain: false);
            Assert.That(gate.IsBlocked, Is.True);
            for (var i = 0; i < 5; i++)
                Assert.That(gate.ShouldRequest(false), Is.False, "막힌 동안은 누를 때마다 요청하지 않습니다.");
        }

        [Test]
        public void PermissionGrantedInSettingsClearsBlock()
        {
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(0), mayAskAgain: false);
            Assert.That(gate.ShouldRequest(true), Is.False);
            Assert.That(gate.IsBlocked, Is.False, "설정에서 허용하고 돌아오면 막힘이 풀립니다.");

            // 그 뒤 설정에서 다시 권한을 빼면 한 번은 다시 묻습니다.
            Assert.That(gate.ShouldRequest(false), Is.True);
        }

        [Test]
        public void BlockedNowIsFalseOnceGrantedInSettings()
        {
            // 설정에서 허용하고 돌아오면, Request를 부르지 않아도 지금 권한을 본 순간 막힘이 풀립니다.
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(0), mayAskAgain: false);
            Assert.That(gate.BlockedNow(false), Is.True);
            Assert.That(gate.BlockedNow(true), Is.False);
            Assert.That(gate.IsBlocked, Is.False);

            // 그 뒤 설정에서 다시 권한을 빼면 막힘이 아니라 한 번은 다시 묻습니다.
            Assert.That(gate.BlockedNow(false), Is.False);
            Assert.That(gate.ShouldRequest(false), Is.True);
        }

        [Test]
        public void NeverRequestedIsNotRecent()
        {
            var gate = new PermissionRequestGate();
            Assert.That(gate.RequestedRecently(0), Is.False);
            Assert.That(gate.RequestedRecently(100), Is.False);
        }

        [Test]
        public void RequestIsRecentForDialogSeconds()
        {
            // 권한 창 때문의 일시정지·초점 잃음은 요청 뒤 2초 안에 옵니다.
            var gate = new PermissionRequestGate();
            gate.Requested(10);
            Assert.That(PermissionRequestGate.DialogSeconds, Is.EqualTo(2.0));
            Assert.That(gate.RequestedRecently(10), Is.True);
            Assert.That(gate.RequestedRecently(11.99), Is.True);
            Assert.That(gate.RequestedRecently(12), Is.False, "2초가 지나면 권한 창 때문으로 보지 않습니다.");
        }

        [Test]
        public void LatestRequestCounts()
        {
            var gate = new PermissionRequestGate();
            gate.Requested(10);
            gate.Requested(20);
            Assert.That(gate.RequestedRecently(21), Is.True);
            Assert.That(gate.RequestedRecently(22), Is.False);
        }

        [Test]
        public void AnswerDoesNotEndRecentRequest()
        {
            // 결과가 일시정지 알림보다 먼저 처리돼도 요청 직후면 권한 창 때문으로 봅니다.
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(10), mayAskAgain: true);
            Assert.That(gate.RequestedRecently(10.5), Is.True);
            gate.Granted();
            Assert.That(gate.RequestedRecently(10.5), Is.True);
        }

        [Test]
        public void FocusLossRightAfterRequestIsIgnored()
        {
            // 권한 창이 뜨면 앱이 초점을 잃습니다. 그 초점 잃음으로 듣기를 끝내지 않습니다.
            var gate = new PermissionRequestGate();
            Assert.That(gate.IgnoresFocusLoss(10), Is.False, "요청한 적이 없으면 무시하지 않습니다.");
            gate.Requested(10);
            Assert.That(gate.IgnoresFocusLoss(10.1), Is.True);
            Assert.That(gate.IgnoresFocusLoss(12), Is.False, "2초가 지나면 권한 창 때문으로 보지 않습니다.");
        }

        [Test]
        public void FocusReturnEndsFocusLossExemption()
        {
            // 권한 창에서 돌아온 뒤의 초점 잃음(시스템 메뉴 등)은 2초 안이어도 무시하지 않습니다.
            var gate = new PermissionRequestGate();
            gate.Requested(10);
            gate.FocusLost();
            gate.FocusReturned();
            Assert.That(gate.IgnoresFocusLoss(10.5), Is.False);
            Assert.That(gate.RequestedRecently(10.5), Is.True, "요청 직후 판단(일시정지용)은 그대로입니다.");
        }

        [Test]
        public void NewRequestRestoresFocusLossExemption()
        {
            var gate = new PermissionRequestGate();
            gate.FocusLost();
            gate.FocusReturned();
            gate.Requested(10);
            Assert.That(gate.IgnoresFocusLoss(10.1), Is.True, "요청 전에 돌아온 초점은 세지 않습니다.");
            gate.FocusLost();
            gate.FocusReturned();
            gate.Requested(11);
            Assert.That(gate.IgnoresFocusLoss(11.1), Is.True);
        }

        [Test]
        public void FocusReturnCountsOnlyAfterALossSinceRequest()
        {
            // 요청 직후 초점을 잃기 전에 온 초점 알림(창이 뜨기 전)은 권한 창에서 돌아온 것이 아닙니다.
            var gate = new PermissionRequestGate();
            gate.FocusLost();
            gate.Requested(10);
            gate.FocusReturned();
            Assert.That(gate.IgnoresFocusLoss(10.2), Is.True, "요청 전의 초점 잃음도 세지 않습니다.");
            gate.FocusLost();
            Assert.That(gate.IgnoresFocusLoss(10.3), Is.True, "권한 창이 가져간 초점 잃음은 무시합니다.");
            gate.FocusReturned();
            Assert.That(gate.IgnoresFocusLoss(10.6), Is.False, "권한 창에서 돌아온 뒤의 초점 잃음은 끝냅니다.");
        }

        [Test]
        public void DeniedAnswerIsKeptUntilNextRequest()
        {
            // 권한 결과를 기다리는 쪽이 거절 알림을 볼 수 있게 남기고, 새 요청 때 지웁니다.
            var gate = new PermissionRequestGate();
            Assert.That(gate.DeniedSinceRequest, Is.False);
            var request = gate.Requested(10);
            Assert.That(gate.DeniedSinceRequest, Is.False);
            gate.Denied(request, mayAskAgain: true);
            Assert.That(gate.DeniedSinceRequest, Is.True);
            gate.Requested(20);
            Assert.That(gate.DeniedSinceRequest, Is.False);
        }

        [Test]
        public void LateDenialOfEarlierRequestIsIgnored()
        {
            // 지난 요청(초기화 때 요청, 취소된 기다리기)의 거절 알림이 새 요청 뒤에 와도 새 기다리기를 끝내지 않습니다.
            var gate = new PermissionRequestGate();
            var first = gate.Requested(10);
            var second = gate.Requested(11);
            Assert.That(second, Is.Not.EqualTo(first));
            gate.Denied(first, mayAskAgain: true);
            Assert.That(gate.DeniedSinceRequest, Is.False);
            gate.Denied(first, mayAskAgain: false);
            Assert.That(gate.IsBlocked, Is.False, "지난 요청의 알림은 막힘도 정하지 않습니다(새 요청의 알림이 정함).");
            gate.Denied(second, mayAskAgain: false);
            Assert.That(gate.DeniedSinceRequest, Is.True);
            Assert.That(gate.IsBlocked, Is.True);
        }

        [Test]
        public void DenialBeforeAnyRequestIsIgnored()
        {
            // 요청 번호는 1부터라, 요청 전의 번호 0이나 음수 알림은 어느 요청의 것도 아닙니다.
            var gate = new PermissionRequestGate();
            gate.Denied(0, mayAskAgain: false);
            gate.Denied(-1, mayAskAgain: false);
            Assert.That(gate.IsBlocked, Is.False);
            Assert.That(gate.DeniedSinceRequest, Is.False);
            Assert.That(gate.ShouldRequest(false), Is.True);
        }

        [Test]
        public void GrantedAnswerClearsBlock()
        {
            var gate = new PermissionRequestGate();
            gate.Denied(gate.Requested(0), mayAskAgain: false);
            gate.Granted();
            Assert.That(gate.IsBlocked, Is.False);
            Assert.That(gate.ShouldRequest(false), Is.True);
        }
    }
}
