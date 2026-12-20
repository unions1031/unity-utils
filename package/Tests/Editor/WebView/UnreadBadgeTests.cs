// 안 읽음 표시 자리 규칙 시험(접힘이면 런처, 열렸지만 보지 않으면 불러오기, 실제로 보거나 닫히면 지움)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class UnreadBadgeTests
    {
        [Test]
        public void NothingArrivedShowsNothing()
        {
            var badge = new UnreadBadge();
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None));
            Assert.That(badge.HasUnread, Is.False);
        }

        [Test]
        public void ArrivalIsJudgedAtUpdateNotAtArrive()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            Assert.That(badge.HasUnread, Is.False, "도착은 다음 Update에서 그때 상태로 판정합니다.");
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Launcher));
            Assert.That(badge.HasUnread, Is.True);
        }

        [Test]
        public void ArrivalWhileSeeingIsIgnored()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Open, true);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None));
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None), "이미 본 것은 접어도 다시 켜지지 않습니다.");
        }

        [Test]
        public void OnlyStateAtUpdateMattersNotStateAtArrival()
        {
            // 보고 있던 중 도착해도 판정 전에 접혔으면 접힌 상태로 봅니다(같은 프레임에 도착 뒤 최소화).
            // 프레임 단위 확인은 PlayMode 시험 SameFrameMarkUnreadThenMinimizeGoesToLauncher가 합니다.
            var badge = new UnreadBadge();
            badge.Update(PanelState.Open, true);
            badge.Arrive();
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Launcher));
        }

        [Test]
        public void ArrivalWhileOpenButNotSeeingGoesToRecall()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Open, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Recall));
            badge.Update(PanelState.Open, true);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None), "패널을 실제로 보면 지웁니다.");
        }

        [Test]
        public void ReopenKeepsUnreadUntilPanelIsSeen()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Minimized, false);
            // 다시 여는 이동 중(열림, 아직 보지 않음)에는 일찍 지우지 않습니다.
            badge.Update(PanelState.Open, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Recall));
            Assert.That(badge.HasUnread, Is.True);
            badge.Update(PanelState.Open, true);
            Assert.That(badge.HasUnread, Is.False);
        }

        [Test]
        public void MinimizingDuringRecallMoveMovesBadgeToLauncher()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Open, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Recall));
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.Launcher));
        }

        [Test]
        public void ClosedClearsAndIgnoresArrival()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Minimized, false);
            badge.Update(PanelState.Closed, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None), "세션이 끝나면 지웁니다.");

            badge.Arrive();
            badge.Update(PanelState.Closed, false);
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None), "닫힌 동안 온 것은 버립니다.");
        }

        [Test]
        public void ClearDropsShownAndPendingArrival()
        {
            var badge = new UnreadBadge();
            badge.Arrive();
            badge.Update(PanelState.Minimized, false);
            badge.Clear();
            Assert.That(badge.HasUnread, Is.False);

            badge.Arrive();
            badge.Clear();
            badge.Update(PanelState.Minimized, false);
            Assert.That(badge.Spot, Is.EqualTo(BadgeSpot.None), "새 주소를 열기 전에 온 도착도 지웁니다.");
        }
    }
}
