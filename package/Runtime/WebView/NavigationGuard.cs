// 허용하지 않은 출처로 이동한 페이지를 어떻게 다룰지 정하는 순수 규칙(되돌리기, 되풀이되면 멈춤)
using System;

namespace UnityUtils.WebView
{
    /// <summary>로드가 끝난 페이지를 어떻게 할지입니다.</summary>
    public enum NavigationAction
    {
        /// <summary>허용한 출처입니다. 그대로 둡니다.</summary>
        Allow,

        /// <summary>허용하지 않은 출처입니다. 마지막으로 허용했던 주소로 되돌립니다.</summary>
        Return,

        /// <summary>되돌려도 곧바로 다시 벗어납니다(허용한 페이지가 스스로 다른 출처로 넘기는 경우). 페이지를 내립니다.</summary>
        Stop,
    }

    /// <summary>
    /// 웹뷰 라이브러리마다 이동을 미리 막는 방법이 달라, 공통으로는 로드가 끝난 주소를 보고 되돌립니다.
    /// 그래서 허용하지 않은 페이지가 잠깐 보일 수 있고, 페이지 안 프레임(iframe)의 이동은 다루지 않습니다.
    /// </summary>
    public sealed class NavigationGuard
    {
        private static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(5);

        private readonly Func<string, bool> _isAllowed;
        private readonly Func<DateTime> _utcNow;
        private string _lastAllowed;
        private DateTime? _lastReturn;

        /// <param name="isAllowed">주소의 출처가 허용 목록에 있는지 답합니다.</param>
        public NavigationGuard(Func<string, bool> isAllowed, Func<DateTime> utcNow = null)
        {
            _isAllowed = isAllowed ?? throw new ArgumentNullException(nameof(isAllowed));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        /// <summary>로드가 끝난 주소를 넘깁니다. <see cref="NavigationAction.Return"/>이면 <paramref name="returnTo"/>가 되돌릴 주소입니다.</summary>
        public NavigationAction PageLoaded(string url, out string returnTo)
        {
            returnTo = null;
            if (_isAllowed(url))
            {
                _lastAllowed = url;
                return NavigationAction.Allow;
            }

            var now = _utcNow();
            // 시계가 뒤로 가면(시간 맞춤) 되풀이로 보지 않습니다.
            var elapsed = _lastReturn.HasValue ? now - _lastReturn.Value : TimeSpan.MaxValue;
            var repeated = elapsed >= TimeSpan.Zero && elapsed <= RepeatWindow;
            if (_lastAllowed == null || repeated)
            {
                _lastReturn = null;
                return NavigationAction.Stop;
            }

            _lastReturn = now;
            returnTo = _lastAllowed;
            return NavigationAction.Return;
        }
    }
}
