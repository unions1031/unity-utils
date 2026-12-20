// 권한 결과 기다리기와 초점 잃음처럼 음성 세션 앞에서 하는 듣기 판단입니다(OnDeviceVoice가 씀, 엔진과 무관).
using System;

namespace UnityUtils.Voice
{
    // 듣기 흐름이 묻는 마이크 권한입니다. Unity에서는 MicrophonePermission을, 시험에서는 가짜를 씁니다. 메인 스레드에서 부릅니다.
    internal interface IMicrophoneAccess
    {
        bool IsGranted { get; }

        bool IsBlocked { get; }

        // 마지막 요청 뒤로 거절 결과가 왔으면 참입니다.
        bool DeniedSinceRequest { get; }

        // 권한 창을 요청한 직후(일시정지가 권한 창 때문)면 참입니다.
        bool RequestedRecently { get; }

        // 지금의 초점 잃음이 권한 창 요청 직후라 무시할 것이면 참입니다.
        bool IgnoresFocusLoss { get; }

        void Request();

        void FocusLost();

        void FocusReturned();
    }

    // 듣기 흐름이 다루는 음성 세션입니다(VoiceSession이 구현).
    internal interface IListeningSession
    {
        VoiceState State { get; }

        // 듣기를 끝내는 중(남은 소리로 최종 결과를 만드는 중)이면 참입니다.
        bool IsEndingListening { get; }

        void BeginListening();

        void EndListening();

        void Speak(string text);

        void Cancel();
    }

    /// <summary>
    /// 마이크 권한이 없으면 권한 창 결과를 기다렸다 듣기를 시작하고(<see cref="PermissionWait"/>), 듣는 중 앱이 초점을 잃으면 듣기를 끝내는 판단을
    /// 음성 세션에 잇습니다. 기다리는 동안 세션은 듣기를 시작하지 않아 상태가 그대로입니다.
    /// 공개 함수는 메인 스레드에서 부르고, 시각은 호출자가 주는 초입니다. 세션이 아직 없으면 세션 일은 건너뜁니다.
    /// </summary>
    internal sealed class VoiceListenFlow
    {
        private const string LogPrefix = "[UnityUtils] ";

        private readonly Func<IListeningSession> _session;
        private readonly IMicrophoneAccess _microphone;
        private readonly Action<VoiceError> _raiseError;
        private readonly Action<string> _log;
        private readonly PermissionWait _wait = new PermissionWait();
        // 기다리기를 시작할 때마다 늘립니다. 재생을 멈추는 알림 안에서 새 기다리기가 생겼는지 가립니다.
        private int _waitGeneration;
        private bool _focused = true;
        private bool _paused;

        public VoiceListenFlow(Func<IListeningSession> session, IMicrophoneAccess microphone, Action<VoiceError> raiseError, Action<string> log)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _microphone = microphone ?? throw new ArgumentNullException(nameof(microphone));
            _raiseError = raiseError ?? throw new ArgumentNullException(nameof(raiseError));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>권한 창을 띄우고 결과를 기다리는 중이면 참입니다.</summary>
        public bool IsAwaitingPermission => _wait.IsWaiting;

        /// <summary>
        /// 듣기를 시작합니다. 마이크로 듣는데(<paramref name="usesMicrophone"/>) 권한이 없고 막히지 않았으면 권한 창을 띄우고 기다립니다.
        /// 기다리는 중 다시 부르면 Busy 오류입니다.
        /// </summary>
        public void BeginListening(bool usesMicrophone, double now)
        {
            var session = _session();
            if (session == null)
                return;
            if (_wait.IsWaiting)
            {
                RaiseError(VoiceErrorCode.Busy, "마이크 권한 결과를 기다리는 중입니다.");
                return;
            }

            if (NeedsPermissionWait(session, usesMicrophone))
            {
                StartPermissionWait(session, now);
                return;
            }

            session.BeginListening();
        }

        /// <summary>듣기를 끝냅니다. 기다리는 중이면 기다리기를 그만두고 최종 결과는 내지 않습니다.</summary>
        public void EndListening()
        {
            if (_wait.IsWaiting)
            {
                StopWait("듣기 정지");
                return;
            }

            _session()?.EndListening();
        }

        /// <summary>말합니다. 기다리는 중이면 Busy 오류입니다.</summary>
        public void Speak(string text)
        {
            var session = _session();
            if (session == null)
                return;
            if (_wait.IsWaiting)
            {
                RaiseError(VoiceErrorCode.Busy, "마이크 권한 결과를 기다리는 중입니다.");
                return;
            }

            session.Speak(text);
        }

        /// <summary>기다리기를 그만두고(<paramref name="reason"/>은 로그) 세션의 듣기·말하기를 멈춥니다.</summary>
        public void Cancel(string reason)
        {
            StopWait(reason);
            _session()?.Cancel();
        }

        /// <summary>로그 없이 기다리기만 그만둡니다(파괴).</summary>
        public void Stop() => _wait.Stop();

        /// <summary>매 프레임 세션보다 먼저 부릅니다. 기다리던 결과가 나오면 듣기를 시작하거나 권한 없음 오류를 냅니다.</summary>
        public void Update(double now)
        {
            if (!_wait.IsWaiting)
                return;
            var result = _wait.Update(now, _microphone.IsGranted, _microphone.DeniedSinceRequest);
            switch (result)
            {
                case PermissionWaitResult.Granted:
                    Log("마이크 권한이 허용되어 듣기를 시작합니다.");
                    _session()?.BeginListening();
                    break;
                case PermissionWaitResult.Denied:
                    Log("마이크 권한이 거절되어 듣기를 시작하지 않습니다.");
                    RaiseError(VoiceErrorCode.MicrophonePermissionDenied, "마이크 권한이 없습니다.");
                    break;
                case PermissionWaitResult.TimedOut:
                    Log("마이크 권한 결과가 오지 않아 지금 권한(없음)으로 끝냅니다.");
                    RaiseError(VoiceErrorCode.MicrophonePermissionDenied, "마이크 권한이 없습니다.");
                    break;
            }
        }

        /// <summary>
        /// 앱 일시 정지가 바뀌었을 때 부릅니다. 세션을 멈추고, 권한 창 때문의 일시 정지가 아니면 기다리기를 그만두며 MicrophonePermissionDenied 오류를 냅니다
        /// (기다리는 동안 상태가 Ready 그대로라 오류가 없으면 구독자가 듣기 요청이 끝난 것을 모름).
        /// </summary>
        public void PauseChanged(bool paused, double now)
        {
            _paused = paused;
            NoteFocus(now);
            if (!paused)
                return;
            // 권한 창이 앱을 일시 정지한 것이면 결과를 계속 기다립니다(돌아오면 이어서 판단).
            var stopped = _wait.IsWaiting && !_microphone.RequestedRecently;
            if (stopped)
                StopWait("앱이 일시 정지됨");
            _session()?.Cancel();
            if (stopped)
                RaiseError(VoiceErrorCode.MicrophonePermissionDenied, "마이크 권한 결과를 받기 전에 앱이 일시 정지되었습니다.");
        }

        /// <summary>
        /// 앱 초점이 바뀌었을 때 부릅니다. <paramref name="endListeningOnFocusLoss"/>가 참이고 듣는 중 초점을 잃으면 듣기를 끝냅니다
        /// (권한 창 요청 직후의 초점 잃음은 무시).
        /// </summary>
        public void FocusChanged(bool focused, bool endListeningOnFocusLoss, double now)
        {
            _focused = focused;
            NoteFocus(now);
            if (focused)
            {
                _microphone.FocusReturned();
                return;
            }

            _microphone.FocusLost();
            var session = _session();
            if (!endListeningOnFocusLoss || session == null || session.State != VoiceState.Listening || session.IsEndingListening)
                return;
            if (_microphone.IgnoresFocusLoss)
            {
                Log("마이크 권한 창을 요청한 직후의 초점 잃음이라 듣기를 끝내지 않습니다.");
                return;
            }

            Log("듣는 중 앱이 초점을 잃어 듣기를 끝냅니다.");
            session.EndListening();
        }

        // 준비 전·듣는 중이면 세션이 지금처럼 오류를 내게 둡니다. 막혔으면 세션이 바로 권한 없음으로 끝냅니다.
        private bool NeedsPermissionWait(IListeningSession session, bool usesMicrophone) =>
            usesMicrophone &&
            (session.State == VoiceState.Ready || session.State == VoiceState.Speaking) &&
            !_microphone.IsGranted &&
            !_microphone.IsBlocked;

        private void StartPermissionWait(IListeningSession session, double now)
        {
            // 재생을 멈추는 알림(Ready) 안에서 구독자가 다시 부르면 이미 기다리는 중으로 보이게(Busy·정지) 기다리기부터 시작합니다.
            _wait.Start(now);
            var generation = ++_waitGeneration;
            // 권한이 있을 때와 같이 말하는 중이면 재생을 멈춥니다. 음성 엔진 듣기는 권한이 정해진 뒤에 시작합니다.
            if (session.State == VoiceState.Speaking)
            {
                session.Cancel();
                // 그 알림 안에서 취소·정지·파괴됐으면 권한 창을 띄우지 않습니다.
                // 그만둔 뒤 다시 듣기를 시작했으면 그 기다리기가 이미 띄웠으므로 이 기다리기는 띄우지 않습니다.
                if (!_wait.IsWaiting || generation != _waitGeneration || _session() == null)
                    return;
            }

            _microphone.Request();
            Log("마이크 권한 창을 띄웠습니다. 결과를 기다렸다가 허용이면 듣기를 시작합니다.");
        }

        private void StopWait(string reason)
        {
            if (!_wait.IsWaiting)
                return;
            _wait.Stop();
            Log("마이크 권한 결과를 기다리던 듣기를 그만둡니다(" + reason + ").");
        }

        // 일시 정지도 초점 없음으로 봅니다. 그동안은 권한 창을 보는 중일 수 있어 결과 제한 시간을 세지 않습니다.
        private void NoteFocus(double now) => _wait.FocusChanged(_focused && !_paused, now);

        private void RaiseError(VoiceErrorCode code, string message) => _raiseError(new VoiceError(code, message));

        private void Log(string message) => _log(LogPrefix + message);
    }
}
