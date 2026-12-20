// "다시 묻지 않음"으로 막힌 권한 요청을 되풀이하지 않게 하는 규칙입니다(엔진과 무관).
namespace UnityUtils.Voice
{
    /// <summary>
    /// 권한 요청을 보낼지 정합니다. 거절 직후 운영체제가 다시 물을 수 없다고 하면(Android rationale 거짓) 막고,
    /// 권한이 확인되거나 허용 결과가 오면 풉니다. 막힘은 메모리에만 둡니다(앱을 다시 켜면 풀림).
    /// 권한 결과 콜백은 메인 스레드가 아닌 곳에서 올 수 있어 막힘·거절 값은 volatile로 둡니다.
    /// 요청마다 번호를 매겨, 지난 요청의 늦은 거절 알림이 새 요청의 결과로 섞이지 않게 합니다.
    /// 실제로 권한 창을 요청한 시각도 적어, 요청 직후의 일시정지·초점 잃음이 권한 창 때문인지 가릅니다(시각은 호출자가 주는 초).
    /// </summary>
    public sealed class PermissionRequestGate
    {
        /// <summary>권한 창을 요청한 뒤 이 시간(초) 안의 일시정지·초점 잃음은 권한 창 때문으로 봅니다.</summary>
        public const double DialogSeconds = 2.0;

        private volatile bool _blocked;
        private volatile int _request;
        private volatile int _deniedRequest;
        private bool _requested;
        private double _lastRequest;
        private bool _focusLost;
        private bool _focusReturned;

        /// <summary>다시 묻지 않음으로 막혀 요청을 보내지 않는 중이면 참입니다.</summary>
        public bool IsBlocked => _blocked;

        /// <summary>권한이 없고 막히지 않았으면 참입니다. 권한이 있으면 막힘을 풀고 거짓입니다.</summary>
        public bool ShouldRequest(bool granted) => !BlockedNow(granted) && !granted;

        /// <summary>지금 권한 상태로 막힘을 돌려줍니다. 권한이 있으면 막힘을 풀고 거짓입니다.</summary>
        public bool BlockedNow(bool granted)
        {
            if (granted)
                _blocked = false;
            return _blocked;
        }

        /// <summary>
        /// <paramref name="request"/>(<see cref="Requested"/>가 돌려준 번호) 요청에 거절 결과가 왔을 때 부릅니다. <paramref name="mayAskAgain"/>이 거짓이면 막습니다.
        /// 마지막 요청이 아니면(지난 요청의 늦은 알림, 요청 전의 0 이하 번호) 무시합니다. 권한 결과 콜백 스레드에서 불러도 됩니다.
        /// </summary>
        public void Denied(int request, bool mayAskAgain)
        {
            if (request <= 0 || request != _request)
                return;
            // 거절 표시를 본 메인 스레드가 막힘도 보게, 막힘을 먼저 씁니다(volatile 쓰기 순서).
            if (!mayAskAgain)
                _blocked = true;
            // 이 사이에 새 요청이 생겨도 지난 번호가 남을 뿐이라 새 요청의 거절로 보이지 않습니다.
            _deniedRequest = request;
        }

        /// <summary>허용 결과를 받았을 때나 권한이 확인됐을 때 부릅니다.</summary>
        public void Granted() => _blocked = false;

        /// <summary>마지막 <see cref="Requested"/> 뒤로 거절 결과가 왔으면 참입니다. 권한 결과를 기다리는 쪽이 봅니다.</summary>
        public bool DeniedSinceRequest => _request != 0 && _deniedRequest == _request;

        /// <summary>
        /// 권한 창을 실제로 요청했을 때 부릅니다(막혀서 요청하지 않았으면 부르지 않음). 메인 스레드에서 부릅니다.
        /// 이 요청의 번호를 돌려주므로, 결과 콜백이 <see cref="Denied"/>에 넘깁니다.
        /// </summary>
        public int Requested(double now)
        {
            _requested = true;
            _lastRequest = now;
            _focusLost = false;
            _focusReturned = false;
            // 메인 스레드만 쓰므로 읽고 더해 쓰는 사이에 다른 쓰기가 없습니다.
            var request = _request + 1;
            _request = request;
            return request;
        }

        /// <summary>
        /// 마지막으로 권한 창을 요청한 뒤 <see cref="DialogSeconds"/>가 지나지 않았으면 참입니다. 요청한 적이 없으면 거짓입니다.
        /// 결과가 먼저 와도 요청 직후면 참입니다(결과가 일시정지 알림보다 먼저 처리될 수 있음).
        /// </summary>
        public bool RequestedRecently(double now) => _requested && now - _lastRequest < DialogSeconds;

        /// <summary>앱이 초점을 잃었을 때 부릅니다. 마지막 요청 뒤의 초점 잃음(권한 창)만 셉니다.</summary>
        public void FocusLost()
        {
            if (_requested)
                _focusLost = true;
        }

        /// <summary>
        /// 앱이 초점을 되찾았을 때 부릅니다. 마지막 요청 뒤 초점을 잃었다 돌아온 것이면(권한 창에서 돌아옴) 그 뒤의 초점 잃음은 권한 창 때문으로 보지 않습니다.
        /// 요청 뒤 초점을 잃기 전에 온 알림은 세지 않습니다.
        /// </summary>
        public void FocusReturned()
        {
            if (_focusLost)
                _focusReturned = true;
        }

        /// <summary>
        /// 지금 초점을 잃은 것을 권한 창 때문으로 보고 무시할지 돌려줍니다. 요청 직후(<see cref="RequestedRecently"/>)이고
        /// 그 요청 뒤로 초점이 아직 돌아오지 않았으면 참입니다. 권한 창에서 돌아온 뒤의 초점 잃음(시스템 메뉴 등)은 무시하지 않습니다.
        /// </summary>
        public bool IgnoresFocusLoss(double now) => RequestedRecently(now) && !_focusReturned;
    }
}
