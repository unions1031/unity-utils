// 음성 세션 앞의 듣기 판단 시험(권한 결과 기다리기의 진입·허용·거절·Busy·정지·일시 정지, 초점 잃음 듣기 끝내기)
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class VoiceListenFlowTests
    {
        private FakeSession _session;
        private FakeMicrophone _microphone;
        private List<VoiceErrorCode> _errors;
        private List<string> _logs;
        private VoiceListenFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _session = new FakeSession();
            _microphone = new FakeMicrophone();
            _errors = new List<VoiceErrorCode>();
            _logs = new List<string>();
            _flow = new VoiceListenFlow(() => _session, _microphone, e => _errors.Add(e.Code), _logs.Add);
        }

        [Test]
        public void GrantedMicrophoneStartsListeningAtOnce()
        {
            _microphone.IsGranted = true;
            _flow.BeginListening(usesMicrophone: true, now: 1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
            Assert.That(_flow.IsAwaitingPermission, Is.False);
            Assert.That(_microphone.Requests, Is.EqualTo(0));
        }

        [Test]
        public void OtherInputDoesNotWaitForPermission()
        {
            _flow.BeginListening(usesMicrophone: false, now: 1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
            Assert.That(_microphone.Requests, Is.EqualTo(0));
        }

        [Test]
        public void BlockedPermissionLetsSessionFailAtOnce()
        {
            _microphone.IsBlocked = true;
            _flow.BeginListening(usesMicrophone: true, now: 1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }), "세션이 권한 없음으로 바로 끝냅니다(창 없음).");
            Assert.That(_microphone.Requests, Is.EqualTo(0));
        }

        [Test]
        public void NotReadySessionReportsItsOwnError()
        {
            _session.State = VoiceState.Initializing;
            _flow.BeginListening(usesMicrophone: true, now: 1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
            Assert.That(_microphone.Requests, Is.EqualTo(0));
        }

        [Test]
        public void MissingPermissionRequestsAndWaitsWithoutListening()
        {
            var states = new List<VoiceState>();
            _session.StateChanged += states.Add;
            _flow.BeginListening(usesMicrophone: true, now: 1);
            Assert.That(_microphone.Requests, Is.EqualTo(1));
            Assert.That(_flow.IsAwaitingPermission, Is.True);
            Assert.That(_session.Calls, Is.Empty, "권한이 정해지기 전에는 세션 듣기를 시작하지 않습니다.");
            Assert.That(states, Is.Empty, "기다리는 동안은 듣는 중으로 알리지 않습니다.");
        }

        [Test]
        public void SpeakingStopsPlaybackBeforeWaiting()
        {
            _session.State = VoiceState.Speaking;
            _flow.BeginListening(usesMicrophone: true, now: 1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "cancel" }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_flow.IsAwaitingPermission, Is.True);
            Assert.That(_microphone.Requests, Is.EqualTo(1));
        }

        // 재생을 멈출 때 세션이 같은 호출 안에서 Ready를 알리므로, 그 구독자가 다시 부르는 경우입니다.
        [Test]
        public void ListenAgainFromStopNoticeIsBusyAndAsksOnce()
        {
            _session.State = VoiceState.Speaking;
            var awaiting = new List<bool>();
            _session.StateChanged += _ =>
            {
                awaiting.Add(_flow.IsAwaitingPermission);
                _flow.BeginListening(true, 1);
            };
            _flow.BeginListening(true, 1);
            Assert.That(awaiting, Is.EqualTo(new[] { true }), "재생을 멈추는 알림 안에서도 기다리는 중으로 보여야 합니다.");
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.Busy }));
            Assert.That(_microphone.Requests, Is.EqualTo(1));
            Assert.That(_flow.IsAwaitingPermission, Is.True);
        }

        [Test]
        public void SpeakFromStopNoticeIsBusy()
        {
            _session.State = VoiceState.Speaking;
            _session.StateChanged += state =>
            {
                if (state == VoiceState.Ready)
                    _flow.Speak("다시");
            };
            _flow.BeginListening(true, 1);
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.Busy }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready), "기다리는 동안 말하기가 겹치면 안 됩니다.");
            Assert.That(_flow.IsAwaitingPermission, Is.True);
        }

        [TestCase("cancel")]
        [TestCase("end")]
        [TestCase("pause")]
        public void StopFromStopNoticeDoesNotAskForPermission(string how)
        {
            _session.State = VoiceState.Speaking;
            _session.StateChanged += state =>
            {
                if (how == "cancel")
                    _flow.Cancel("취소");
                else if (how == "end")
                    _flow.EndListening();
                else
                    _flow.PauseChanged(true, 1);
            };
            _flow.BeginListening(true, 1);
            Assert.That(_microphone.Requests, Is.EqualTo(0), "멈춘 뒤에는 권한 창을 띄우지 않습니다.");
            Assert.That(_flow.IsAwaitingPermission, Is.False);
            _microphone.IsGranted = true;
            _flow.Update(1.5);
            Assert.That(_session.Calls, Has.No.Member("begin"));
        }

        // 알림 안에서 기다리기를 그만두고 다시 듣기를 시작하면 새 기다리기가 권한 창을 띄우므로, 바깥 기다리기는 또 띄우지 않습니다.
        [TestCase("cancel")]
        [TestCase("end")]
        public void RestartFromStopNoticeAsksOnce(string how)
        {
            _session.State = VoiceState.Speaking;
            var restarted = false;
            _session.StateChanged += _ =>
            {
                if (restarted)
                    return;
                restarted = true;
                if (how == "cancel")
                    _flow.Cancel("취소");
                else
                    _flow.EndListening();
                _flow.BeginListening(true, 1);
            };
            _flow.BeginListening(true, 1);
            Assert.That(_microphone.Requests, Is.EqualTo(1));
            Assert.That(_flow.IsAwaitingPermission, Is.True);
            Assert.That(_errors, Is.Empty);
            _microphone.IsGranted = true;
            _flow.Update(1.5);
            var expected = how == "cancel" ? new[] { "cancel", "cancel", "begin" } : new[] { "cancel", "begin" };
            Assert.That(_session.Calls, Is.EqualTo(expected), "허용 뒤 듣기는 한 번만 시작합니다.");
        }

        [Test]
        public void DestroyFromStopNoticeDoesNotAskForPermission()
        {
            IListeningSession session = _session;
            _session.State = VoiceState.Speaking;
            var flow = new VoiceListenFlow(() => session, _microphone, e => _errors.Add(e.Code), _logs.Add);
            _session.StateChanged += _ =>
            {
                // OnDestroy처럼 기다리기를 멈추고 세션을 버립니다.
                flow.Stop();
                session = null;
            };
            flow.BeginListening(true, 1);
            Assert.That(_microphone.Requests, Is.EqualTo(0));
            Assert.That(flow.IsAwaitingPermission, Is.False);
        }

        [Test]
        public void GrantStartsListeningOnUpdate()
        {
            _flow.BeginListening(true, 1);
            _flow.Update(1.5);
            Assert.That(_session.Calls, Is.Empty);
            _microphone.IsGranted = true;
            _flow.Update(1.6);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Listening));
            Assert.That(_flow.IsAwaitingPermission, Is.False);
            Assert.That(_errors, Is.Empty);
        }

        [Test]
        public void DeniedAnswerRaisesPermissionErrorOnce()
        {
            _flow.BeginListening(true, 1);
            _microphone.DeniedSinceRequest = true;
            _flow.Update(1.5);
            _flow.Update(1.6);
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.MicrophonePermissionDenied }));
            Assert.That(_session.Calls, Is.Empty);
            Assert.That(_flow.IsAwaitingPermission, Is.False);
        }

        [Test]
        public void NoAnswerRaisesPermissionErrorAfterResultSeconds()
        {
            _flow.BeginListening(true, 1);
            _flow.Update(1 + PermissionWait.ResultSeconds - 0.01);
            Assert.That(_errors, Is.Empty);
            _flow.Update(1 + PermissionWait.ResultSeconds);
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.MicrophonePermissionDenied }));
        }

        [Test]
        public void FocusLossWhileWaitingStopsTheClock()
        {
            _flow.BeginListening(true, 1);
            _flow.FocusChanged(false, endListeningOnFocusLoss: false, now: 1.1);
            _flow.Update(10);
            Assert.That(_errors, Is.Empty);
            Assert.That(_flow.IsAwaitingPermission, Is.True);
        }

        [Test]
        public void ListenAndSpeakWhileWaitingAreBusy()
        {
            _flow.BeginListening(true, 1);
            _flow.BeginListening(true, 1.1);
            _flow.Speak("안녕");
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.Busy, VoiceErrorCode.Busy }));
            Assert.That(_microphone.Requests, Is.EqualTo(1));
            Assert.That(_session.Calls, Is.Empty);
            Assert.That(_flow.IsAwaitingPermission, Is.True);
        }

        [Test]
        public void EndListeningWhileWaitingStopsAndIgnoresLateGrant()
        {
            _flow.BeginListening(true, 1);
            _flow.EndListening();
            Assert.That(_flow.IsAwaitingPermission, Is.False);
            _microphone.IsGranted = true;
            _flow.Update(1.5);
            Assert.That(_session.Calls, Is.Empty, "최종 결과도, 늦은 허용 뒤 듣기도 없습니다.");
            Assert.That(_errors, Is.Empty);
        }

        [Test]
        public void CancelWhileWaitingIgnoresLateGrant()
        {
            _flow.BeginListening(true, 1);
            _flow.Cancel("취소");
            _microphone.IsGranted = true;
            _flow.Update(1.5);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "cancel" }));
            Assert.That(_flow.IsAwaitingPermission, Is.False);
        }

        [Test]
        public void PauseFromPermissionDialogKeepsWaiting()
        {
            _flow.BeginListening(true, 1);
            _microphone.RequestedRecently = true;
            _flow.PauseChanged(true, 1.2);
            Assert.That(_flow.IsAwaitingPermission, Is.True);
            _flow.PauseChanged(false, 5);
            _microphone.IsGranted = true;
            _flow.Update(5.1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "cancel", "begin" }));
            Assert.That(_errors, Is.Empty);
        }

        // 기다리는 동안 상태는 Ready 그대로라, 오류가 없으면 구독자는 듣기 요청이 끝난 줄 모릅니다.
        [Test]
        public void OtherPauseStopsWaitingWithPermissionError()
        {
            var awaitingAtError = new List<bool>();
            _flow = new VoiceListenFlow(() => _session, _microphone, e =>
            {
                _errors.Add(e.Code);
                awaitingAtError.Add(_flow.IsAwaitingPermission);
            }, _logs.Add);
            _flow.BeginListening(true, 1);
            _flow.PauseChanged(true, 4);
            Assert.That(_flow.IsAwaitingPermission, Is.False);
            Assert.That(_errors, Is.EqualTo(new[] { VoiceErrorCode.MicrophonePermissionDenied }));
            Assert.That(awaitingAtError, Is.EqualTo(new[] { false }), "오류를 받을 때는 이미 기다리기가 끝나 있어야 합니다.");
            _microphone.IsGranted = true;
            _flow.Update(5);
            _flow.PauseChanged(false, 6);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "cancel" }));
            Assert.That(_errors.Count, Is.EqualTo(1));
        }

        [Test]
        public void PauseWithoutWaitingRaisesNoError()
        {
            _microphone.IsGranted = true;
            _flow.BeginListening(true, 1);
            _flow.PauseChanged(true, 2);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin", "cancel" }));
            Assert.That(_errors, Is.Empty);
        }

        [Test]
        public void FocusLossEndsListeningOnlyWhenEnabled()
        {
            _microphone.IsGranted = true;
            _flow.BeginListening(true, 1);
            _flow.FocusChanged(false, endListeningOnFocusLoss: false, now: 2);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
            _flow.FocusChanged(true, false, 3);
            _flow.FocusChanged(false, endListeningOnFocusLoss: true, now: 4);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin", "end" }));
        }

        [Test]
        public void FocusLossWhileEndingDoesNothing()
        {
            _microphone.IsGranted = true;
            _flow.BeginListening(true, 1);
            _flow.EndListening();
            _logs.Clear();
            _flow.FocusChanged(false, true, 2);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin", "end" }), "이미 끝내는 중이면 다시 끝내지 않습니다.");
            Assert.That(_logs, Is.Empty, "끝낸다는 로그도 다시 남기지 않습니다.");
        }

        [Test]
        public void FocusLossRightAfterRequestIsIgnored()
        {
            _microphone.IsGranted = true;
            _flow.BeginListening(true, 1);
            _microphone.IgnoresFocusLoss = true;
            _flow.FocusChanged(false, true, 1.1);
            Assert.That(_session.Calls, Is.EqualTo(new[] { "begin" }));
        }

        [Test]
        public void FocusChangesArePassedToPermission()
        {
            _flow.FocusChanged(false, true, 1);
            Assert.That(_microphone.FocusLosses, Is.EqualTo(1));
            Assert.That(_microphone.FocusReturns, Is.EqualTo(0));
            _flow.FocusChanged(true, true, 2);
            Assert.That(_microphone.FocusLosses, Is.EqualTo(1));
            Assert.That(_microphone.FocusReturns, Is.EqualTo(1));
        }

        [Test]
        public void MissingSessionIsSkipped()
        {
            var flow = new VoiceListenFlow(() => null, _microphone, e => _errors.Add(e.Code), _logs.Add);
            Assert.DoesNotThrow(() =>
            {
                flow.BeginListening(true, 1);
                flow.EndListening();
                flow.Speak("안녕");
                flow.Cancel("취소");
                flow.PauseChanged(true, 1);
                flow.FocusChanged(false, true, 1);
                flow.Update(2);
            });
            Assert.That(_microphone.Requests, Is.EqualTo(0));
        }

        private sealed class FakeSession : IListeningSession
        {
            public readonly List<string> Calls = new List<string>();

            public VoiceState State { get; set; } = VoiceState.Ready;

            public bool IsEndingListening { get; private set; }

            // VoiceSession처럼 상태가 바뀌면 같은 호출 안에서 바로 알립니다.
            public event Action<VoiceState> StateChanged;

            public void BeginListening()
            {
                Calls.Add("begin");
                IsEndingListening = false;
                if (State == VoiceState.Ready || State == VoiceState.Speaking)
                    SetState(VoiceState.Listening);
            }

            public void EndListening()
            {
                Calls.Add("end");
                if (State == VoiceState.Listening)
                    IsEndingListening = true;
            }

            public void Speak(string text)
            {
                Calls.Add("speak");
                if (State == VoiceState.Ready)
                    SetState(VoiceState.Speaking);
            }

            public void Cancel()
            {
                Calls.Add("cancel");
                if (State == VoiceState.Listening || State == VoiceState.Speaking)
                    SetState(VoiceState.Ready);
            }

            private void SetState(VoiceState state)
            {
                State = state;
                StateChanged?.Invoke(state);
            }
        }

        private sealed class FakeMicrophone : IMicrophoneAccess
        {
            public int Requests;
            public int FocusLosses;
            public int FocusReturns;

            public bool IsGranted { get; set; }

            public bool IsBlocked { get; set; }

            public bool DeniedSinceRequest { get; set; }

            public bool RequestedRecently { get; set; }

            public bool IgnoresFocusLoss { get; set; }

            public void Request() => Requests++;

            public void FocusLost() => FocusLosses++;

            public void FocusReturned() => FocusReturns++;
        }
    }
}
