// 허용하지 않은 출처로 이동했을 때의 규칙 시험(되돌리기, 되풀이되면 멈춤, 허용한 적이 없으면 멈춤)
using System;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class NavigationGuardTests
    {
        private DateTime _now;
        private NavigationGuard _guard;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            _guard = new NavigationGuard(url => url.StartsWith("https://example.com/", StringComparison.Ordinal), () => _now);
        }

        [Test]
        public void AllowedPagesAreLeftAlone()
        {
            Assert.That(_guard.PageLoaded("https://example.com/a", out var returnTo), Is.EqualTo(NavigationAction.Allow));
            Assert.That(returnTo, Is.Null);
        }

        [Test]
        public void OtherOriginReturnsToLastAllowedPage()
        {
            _guard.PageLoaded("https://example.com/a", out _);
            _guard.PageLoaded("https://example.com/b", out _);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out var returnTo), Is.EqualTo(NavigationAction.Return));
            Assert.That(returnTo, Is.EqualTo("https://example.com/b"));
        }

        [Test]
        public void OtherOriginWithoutAnyAllowedPageStops()
        {
            Assert.That(_guard.PageLoaded("https://other.example.com/", out var returnTo), Is.EqualTo(NavigationAction.Stop));
            Assert.That(returnTo, Is.Null);
        }

        [Test]
        public void LeavingAgainRightAfterReturningStops()
        {
            // 허용한 페이지가 스스로 다른 출처로 넘기면 되돌리기가 끝없이 되풀이됩니다.
            _guard.PageLoaded("https://example.com/a", out _);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out _), Is.EqualTo(NavigationAction.Return));
            _now = _now.AddSeconds(1);
            _guard.PageLoaded("https://example.com/a", out _);
            _now = _now.AddSeconds(1);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out _), Is.EqualTo(NavigationAction.Stop));
        }

        [Test]
        public void ClockGoingBackwardsIsNotARepeat()
        {
            _guard.PageLoaded("https://example.com/a", out _);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out _), Is.EqualTo(NavigationAction.Return));
            _guard.PageLoaded("https://example.com/a", out _);
            _now = _now.AddHours(-1);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out _), Is.EqualTo(NavigationAction.Return));
        }

        [Test]
        public void LeavingMuchLaterReturnsAgain()
        {
            _guard.PageLoaded("https://example.com/a", out _);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out _), Is.EqualTo(NavigationAction.Return));
            _guard.PageLoaded("https://example.com/a", out _);
            _now = _now.AddSeconds(30);
            Assert.That(_guard.PageLoaded("https://other.example.com/", out var returnTo), Is.EqualTo(NavigationAction.Return));
            Assert.That(returnTo, Is.EqualTo("https://example.com/a"));
        }
    }
}
