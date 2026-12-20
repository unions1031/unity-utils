// 실제 사용자 입력 직후의 짧은 활성화 구간을 기록합니다.
using System;

namespace UnityUtils.WebView
{
    public sealed class UserActivation
    {
        private readonly TimeSpan _window;
        private readonly Func<DateTime> _utcNow;
        private readonly object _gate = new object();
        private DateTime? _lastInput;

        public UserActivation(TimeSpan? window = null, Func<DateTime> utcNow = null)
        {
            _window = window ?? TimeSpan.FromSeconds(1);
            if (_window < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(window));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public void Notify()
        {
            lock (_gate)
                _lastInput = _utcNow();
        }

        public bool IsActive
        {
            get
            {
                lock (_gate)
                {
                    if (!_lastInput.HasValue)
                        return false;
                    var elapsed = _utcNow() - _lastInput.Value;
                    return elapsed >= TimeSpan.Zero && elapsed <= _window;
                }
            }
        }
    }
}
