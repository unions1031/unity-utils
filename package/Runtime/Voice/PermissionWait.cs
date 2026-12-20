// 마이크 권한 창을 띄운 뒤 결과를 기다렸다 듣기를 시작할지 정하는 규칙입니다(엔진과 무관).
namespace UnityUtils.Voice
{
    /// <summary><see cref="PermissionWait.Update"/>가 돌려주는 이번 판단입니다.</summary>
    public enum PermissionWaitResult
    {
        /// <summary>기다리는 중이 아닙니다.</summary>
        None,

        /// <summary>아직 결과가 없어 계속 기다립니다.</summary>
        Waiting,

        /// <summary>권한이 생겼습니다. 듣기를 시작합니다.</summary>
        Granted,

        /// <summary>거절 결과가 왔습니다. 권한 없음으로 끝냅니다.</summary>
        Denied,

        /// <summary>결과 알림 없이 제한 시간이 지났고 권한이 없습니다. 권한 없음으로 끝냅니다.</summary>
        TimedOut,
    }

    /// <summary>
    /// 권한 창을 띄운 뒤 결과를 기다리는 규칙입니다. 권한이 생기면 허용, 거절 결과가 오면 거절로 끝냅니다.
    /// 결과 알림이 끝내 오지 않을 수 있어, 요청 뒤 <see cref="ResultSeconds"/>가 지나면 지금 권한(없음)으로 정리합니다.
    /// 앱이 초점을 잃거나 일시 정지된 동안은 사용자가 권한 창을 보는 중일 수 있어 정리하지 않고,
    /// 초점이 돌아온 뒤 <see cref="FocusReturnSeconds"/> 동안은 창을 닫은 직후 늦게 오는 결과 알림을 기다립니다.
    /// 시각은 호출자가 주는 초이고, 모든 호출은 메인 스레드에서 합니다.
    /// </summary>
    public sealed class PermissionWait
    {
        /// <summary>요청 뒤 이 시간(초)이 지나도 결과가 없으면 지금 권한으로 정리합니다.</summary>
        public const double ResultSeconds = 2.0;

        /// <summary>기다리는 중 초점이 돌아온 뒤 이 시간(초) 동안은 결과 알림을 기다립니다.</summary>
        public const double FocusReturnSeconds = 1.0;

        private double _start;
        private bool _unfocused;
        private bool _focusReturnedOnce;
        private double _focusReturn;

        /// <summary>권한 결과를 기다리는 중이면 참입니다.</summary>
        public bool IsWaiting { get; private set; }

        /// <summary>권한 창을 요청하고 기다리기 시작합니다. 앱은 초점이 있는 상태로 봅니다.</summary>
        public void Start(double now)
        {
            IsWaiting = true;
            _start = now;
            _unfocused = false;
            _focusReturnedOnce = false;
        }

        /// <summary>기다리기를 그만둡니다(취소·정지·숨김). 그 뒤 권한이 생겨도 듣기를 시작하지 않습니다.</summary>
        public void Stop() => IsWaiting = false;

        /// <summary>앱 초점(일시 정지 포함)이 바뀌었을 때 부릅니다. 기다리는 중이 아니면 아무것도 하지 않습니다.</summary>
        public void FocusChanged(bool hasFocus, double now)
        {
            if (!IsWaiting)
                return;
            if (!hasFocus)
            {
                _unfocused = true;
                return;
            }

            if (!_unfocused)
                return;
            _unfocused = false;
            _focusReturnedOnce = true;
            _focusReturn = now;
        }

        /// <summary>
        /// 매 프레임 부릅니다. <paramref name="granted"/>는 지금 권한이 있는지, <paramref name="denied"/>는 이번 요청에 거절 결과가 왔는지입니다.
        /// Waiting이 아닌 결과를 한 번 돌려주면 기다리기를 끝냅니다.
        /// </summary>
        public PermissionWaitResult Update(double now, bool granted, bool denied)
        {
            if (!IsWaiting)
                return PermissionWaitResult.None;
            if (granted)
                return Finish(PermissionWaitResult.Granted);
            if (denied)
                return Finish(PermissionWaitResult.Denied);
            if (_unfocused || now - _start < ResultSeconds)
                return PermissionWaitResult.Waiting;
            if (_focusReturnedOnce && now - _focusReturn < FocusReturnSeconds)
                return PermissionWaitResult.Waiting;
            return Finish(PermissionWaitResult.TimedOut);
        }

        private PermissionWaitResult Finish(PermissionWaitResult result)
        {
            IsWaiting = false;
            return result;
        }
    }
}
