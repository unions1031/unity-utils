// 가짜 엔진·입출력으로 VoiceSession 상태 전이를 확인하는 시험입니다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class VoiceSessionTests
    {
        private FakeRecognizer _recognizer;
        private FakeSynthesizer _synthesizer;
        private FakeInput _input;
        private FakeOutput _output;
        private VoiceSession _session;
        private List<string> _log;

        [SetUp]
        public void SetUp()
        {
            _recognizer = new FakeRecognizer();
            _synthesizer = new FakeSynthesizer();
            _input = new FakeInput();
            _output = new FakeOutput();
            _log = new List<string>();
            _session = Create(_ => new VoiceEngines(_recognizer, _synthesizer));
        }

        [TearDown]
        public void TearDown()
        {
            _synthesizer.Gate.Set();
            _session.Dispose();
        }

        private VoiceSession Create(Func<CancellationToken, VoiceEngines> load)
        {
            var session = new VoiceSession(load, _input, _output);
            session.Initialized += () => _log.Add("init");
            session.PartialTranscript += t => _log.Add("partial:" + t);
            session.FinalTranscript += t => _log.Add("final:" + t);
            session.Error += e => _log.Add("error:" + e.Code);
            session.PlaybackFinished += () => _log.Add("played");
            return session;
        }

        private void Pump(Func<bool> until)
        {
            var watch = Stopwatch.StartNew();
            while (!until())
            {
                Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)), "시간 초과: " + string.Join(",", _log));
                _session.Update();
                Thread.Sleep(1);
            }
        }

        // 작업 스레드가 지금까지 넣은 일을 다 처리하고 결과를 메인으로 넘길 때까지 돌립니다.
        private void Settle()
        {
            for (var i = 0; i < 20; i++)
            {
                _session.Update();
                Thread.Sleep(2);
            }
        }

        private void Initialize()
        {
            var task = _session.InitializeVoice();
            Pump(() => task.IsCompleted);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            _log.Clear();
        }

        [Test]
        public void InitializeLoadsEnginesOnceAndRaisesInitialized()
        {
            Assert.That(_session.State, Is.EqualTo(VoiceState.Uninitialized));
            var task = _session.InitializeVoice();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Initializing));
            Assert.That(_session.InitializeVoice(), Is.SameAs(task));
            Pump(() => task.IsCompleted);

            Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_session.IsReady, Is.True);
            Assert.That(_log, Is.EqualTo(new[] { "init" }));
            Assert.That(_session.InitializeVoice().IsCompleted, Is.True);
        }

        [Test]
        public void InitializeFailureReportsCodeAndCanRetry()
        {
            var fail = true;
            _session.Dispose();
            _session = Create(_ =>
            {
                if (fail)
                    throw new VoiceException(VoiceErrorCode.ModelMissing, "모델 없음");
                return new VoiceEngines(_recognizer, _synthesizer);
            });

            var task = _session.InitializeVoice();
            Pump(() => task.IsCompleted);
            Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Failed));
            Assert.That(_log, Is.EqualTo(new[] { "error:ModelMissing" }));

            fail = false;
            task = _session.InitializeVoice();
            Pump(() => task.IsCompleted);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
        }

        [Test]
        public void MissingNativeLibraryBecomesRuntimeMissing()
        {
            _session.Dispose();
            _session = Create(_ => throw new DllNotFoundException("lib"));
            var task = _session.InitializeVoice();
            Pump(() => task.IsCompleted);
            Assert.That(_log, Is.EqualTo(new[] { "error:RuntimeMissing" }));
        }

        [Test]
        public void CancelledInitializeReturnsToUninitialized()
        {
            using var started = new ManualResetEventSlim();
            _session.Dispose();
            _session = Create(ct =>
            {
                started.Set();
                ct.WaitHandle.WaitOne();
                ct.ThrowIfCancellationRequested();
                return null;
            });
            using var cts = new CancellationTokenSource();
            var task = _session.InitializeVoice(cts.Token);
            Assert.That(started.Wait(TimeSpan.FromSeconds(5)), Is.True);
            cts.Cancel();
            Pump(() => task.IsCompleted);
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Uninitialized));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void StateChangedReportsSettledStatesOnce()
        {
            var states = new List<VoiceState>();
            _session.StateChanged += s => states.Add(s);
            var task = _session.InitializeVoice();
            Pump(() => task.IsCompleted);
            _session.Speak("안녕하세요.");
            // 말하는 중 듣기를 시작하면 Ready를 거치지만 마지막 상태(Listening)만 한 번 옵니다.
            _session.BeginListening();
            _session.Cancel();
            _session.Cancel();
            Assert.That(states, Is.EqualTo(new[]
            {
                VoiceState.Initializing, VoiceState.Ready, VoiceState.Speaking, VoiceState.Listening, VoiceState.Ready
            }));
        }

        [Test]
        public void StateChangedSubscriberCanCallBack()
        {
            Initialize();
            var first = new List<VoiceState>();
            var second = new List<VoiceState>();
            _session.StateChanged += s =>
            {
                first.Add(s);
                if (s == VoiceState.Listening)
                    _session.Cancel();
            };
            _session.StateChanged += second.Add;
            _session.BeginListening();
            // 뒤 구독자도 같은 순서로 받아 마지막 상태가 실제 상태와 같아야 합니다.
            Assert.That(first, Is.EqualTo(new[] { VoiceState.Listening, VoiceState.Ready }));
            Assert.That(second, Is.EqualTo(new[] { VoiceState.Listening, VoiceState.Ready }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_input.Started, Is.False);
        }

        [Test]
        public void MicrophoneFailureWhileSpeakingReportsReady()
        {
            Initialize();
            var states = new List<VoiceState>();
            _session.StateChanged += states.Add;
            _session.Speak("안녕하세요.");
            _input.StartError = new VoiceError(VoiceErrorCode.MicrophonePermissionDenied, "권한 없음");
            _session.BeginListening();
            Assert.That(states, Is.EqualTo(new[] { VoiceState.Speaking, VoiceState.Ready }));
        }

        [Test]
        public void ThrowingSubscriberDoesNotBreakInitializeOrDispose()
        {
            _session.StateChanged += s =>
            {
                if (s == VoiceState.Initializing || s == VoiceState.Uninitialized)
                    throw new InvalidOperationException("구독자 오류");
            };
            Assert.Throws<InvalidOperationException>(() => _session.InitializeVoice());
            // 불러오기는 이미 맡겨졌으므로 끝까지 갑니다.
            Pump(() => _session.State == VoiceState.Ready);
            Assert.Throws<InvalidOperationException>(() => _session.Dispose());
            Assert.That(_session.State, Is.EqualTo(VoiceState.Uninitialized));
        }

        [Test]
        public void CallsBeforeInitializeReportNotReady()
        {
            _session.BeginListening();
            _session.Speak("안녕");
            Assert.That(_log, Is.EqualTo(new[] { "error:NotReady", "error:NotReady" }));
            Assert.That(_input.Started, Is.False);
        }

        [Test]
        public void PushToTalkGivesPartialsThenOneFinal()
        {
            Initialize();
            _session.BeginListening();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Listening));
            Assert.That(_input.Started, Is.True);

            _input.Feed(160);
            Pump(() => _log.Contains("partial:가"));
            _input.Feed(160);
            Pump(() => _log.Contains("partial:가가"));

            _input.Feed(160);
            _session.EndListening();
            Assert.That(_input.Started, Is.False);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Listening));
            Pump(() => _session.State == VoiceState.Ready);

            Assert.That(_log, Is.EqualTo(new[] { "partial:가", "partial:가가", "partial:가가가", "final:가가가." }));
            Assert.That(_recognizer.SampleRates, Is.All.EqualTo(48000));
            Assert.That(_recognizer.Begins, Is.EqualTo(1));
        }

        // 초점 잃음 끝내기가 이미 끝내는 중인 듣기를 다시 끝내지 않으려고 보는 값입니다.
        [Test]
        public void EndingListeningIsSeenUntilFinal()
        {
            IListeningSession session = _session;
            Initialize();
            Assert.That(session.IsEndingListening, Is.False);
            _session.BeginListening();
            Assert.That(session.IsEndingListening, Is.False);
            _input.Feed(160);
            _session.EndListening();
            Assert.That(session.IsEndingListening, Is.True);
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(session.IsEndingListening, Is.False);
        }

        [Test]
        public void EndpointFinishesWithoutEndListening()
        {
            Initialize();
            _recognizer.EndpointAfter = 2;
            _session.BeginListening();
            _input.Feed(160);
            _input.Feed(160);
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(_log[_log.Count - 1], Is.EqualTo("final:가가."));
            Assert.That(_input.Started, Is.False);

            _session.EndListening();
            Settle();
            Assert.That(_log.FindAll(x => x.StartsWith("final")).Count, Is.EqualTo(1));
        }

        [Test]
        public void EmptyUtteranceGivesEmptyFinal()
        {
            Initialize();
            _recognizer.FinalSuffix = string.Empty;
            _session.BeginListening();
            _session.EndListening();
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(_log, Is.EqualTo(new[] { "final:" }));
        }

        [Test]
        public void SecondBeginWhileListeningIsBusy()
        {
            Initialize();
            _session.BeginListening();
            _session.BeginListening();
            Assert.That(_log, Is.EqualTo(new[] { "error:Busy" }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Listening));
        }

        [Test]
        public void CancelWhileListeningDropsFinal()
        {
            Initialize();
            _session.BeginListening();
            _input.Feed(160);
            _session.Cancel();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_input.Started, Is.False);
            Settle();
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void MicrophoneErrorsAreReported()
        {
            Initialize();
            _input.StartError = new VoiceError(VoiceErrorCode.MicrophonePermissionDenied, "권한");
            _session.BeginListening();
            _input.StartError = new VoiceError(VoiceErrorCode.MicrophoneNotFound, "장치");
            _session.BeginListening();
            Assert.That(_log, Is.EqualTo(new[] { "error:MicrophonePermissionDenied", "error:MicrophoneNotFound" }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
        }

        [Test]
        public void MicrophoneStartFailureWithoutReasonIsReportedAsMicrophoneFailed()
        {
            // 입력이 까닭을 알리지 않고 시작에 실패해도, 받는 쪽이 마이크 문제로 알 수 있어야 합니다.
            Initialize();
            _input.FailStart = true;
            _session.BeginListening();
            Assert.That(_log, Is.EqualTo(new[] { "error:MicrophoneFailed" }));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
        }

        [Test]
        public void SpeakPlaysEachSentenceThenFinishes()
        {
            Initialize();
            _session.Speak("안녕하세요. 반갑습니다!");
            Assert.That(_session.State, Is.EqualTo(VoiceState.Speaking));
            Pump(() => _output.Chunks.Count == 2);
            Assert.That(_synthesizer.Texts, Is.EqualTo(new[] { "안녕하세요.", "반갑습니다!" }));
            Assert.That(_output.Rates, Is.All.EqualTo(44100));
            Settle();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Speaking), "재생 중에는 끝나지 않음");

            _output.Finish();
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(_log, Is.EqualTo(new[] { "played" }));
        }

        [Test]
        public void SpeakRejectsBusyAndInvalidText()
        {
            Initialize();
            _session.Speak(" ");
            _session.Speak(new string('가', VoiceSession.MaxTextLength + 1));
            _session.BeginListening();
            _session.Speak("안녕");
            Assert.That(_log, Is.EqualTo(new[] { "error:InvalidText", "error:InvalidText", "error:Busy" }));
            _session.Cancel();
            _session.Speak("하나.");
            _session.Speak("둘.");
            Assert.That(_log[_log.Count - 1], Is.EqualTo("error:Busy"));
        }

        [Test]
        public void ListeningInterruptsSpeakingWithoutPlaybackFinished()
        {
            Initialize();
            _session.Speak("하나. 둘.");
            Pump(() => _output.Chunks.Count >= 1);
            _session.BeginListening();
            Assert.That(_output.Stopped, Is.True);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Listening));
            Settle();
            Assert.That(_output.Chunks.Count, Is.EqualTo(0));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void CancelStopsSynthesisBetweenSentences()
        {
            Initialize();
            _synthesizer.Gate.Reset();
            _session.Speak("하나. 둘. 셋.");
            Assert.That(_synthesizer.Entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
            _session.Cancel();
            _synthesizer.Gate.Set();
            Settle();
            Assert.That(_synthesizer.Texts, Is.EqualTo(new[] { "하나." }));
            Assert.That(_output.Chunks.Count, Is.EqualTo(0));
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void EngineExceptionStopsAndReportsInternal()
        {
            Initialize();
            _recognizer.ThrowOnAccept = true;
            _session.BeginListening();
            _input.Feed(160);
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(_log, Is.EqualTo(new[] { "error:Internal" }));
            Assert.That(_input.Started, Is.False);

            _recognizer.ThrowOnAccept = false;
            _session.BeginListening();
            _session.EndListening();
            Pump(() => _session.State == VoiceState.Ready);
            Assert.That(_log[_log.Count - 1], Is.EqualTo("final:."));
        }

        [Test]
        public void LostMicrophoneStopsListeningWithError()
        {
            Initialize();
            _session.BeginListening();
            _input.Feed(100);
            _session.Update();
            _input.Lost = true;
            _session.Update();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_input.Started, Is.False);
            Settle();
            Assert.That(_log, Does.Contain("error:MicrophoneNotFound"));
            Assert.That(_log.Exists(l => l.StartsWith("final:")), Is.False, "끊긴 듣기는 최종 결과를 내지 않습니다.");
        }

        [Test]
        public void LostMicrophoneAtEndListeningReportsErrorOnce()
        {
            Initialize();
            _session.BeginListening();
            _input.Lost = true;
            _session.EndListening();
            Settle();
            Assert.That(_session.State, Is.EqualTo(VoiceState.Ready));
            Assert.That(_log.FindAll(l => l == "error:MicrophoneNotFound").Count, Is.EqualTo(1));
        }

        [Test]
        public void DisposeDuringSynthesisDoesNotWaitForTheSentence()
        {
            Initialize();
            _synthesizer.Gate.Reset();
            _session.Speak("문장.");
            Assert.That(_synthesizer.Entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
            var watch = Stopwatch.StartNew();
            _session.Dispose();
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)), "합성이 끝나기를 기다리며 막으면 안 됩니다.");
            Assert.That(_recognizer.Disposed.IsSet, Is.False);
            _synthesizer.Gate.Set();
            Assert.That(_recognizer.Disposed.Wait(TimeSpan.FromSeconds(5)), Is.True, "합성이 끝나면 작업 스레드가 엔진을 정리해야 합니다.");
        }

        [Test]
        public void ErrorSubscriberCanDisposeWhenMicrophoneIsLost()
        {
            Initialize();
            _session.Error += _ => _session.Dispose();
            _session.BeginListening();
            _input.Lost = true;
            Assert.DoesNotThrow(() => _session.Update());
            Assert.That(_session.State, Is.EqualTo(VoiceState.Uninitialized));
        }

        [Test]
        public void DisposeReleasesEngines()
        {
            Initialize();
            _session.Dispose();
            Assert.That(_recognizer.Disposed.Wait(TimeSpan.FromSeconds(5)), Is.True);
            Assert.That(_synthesizer.Disposed, Is.True);
            Assert.That(_session.State, Is.EqualTo(VoiceState.Uninitialized));
        }

        private sealed class FakeRecognizer : ISpeechRecognizerEngine
        {
            private int _chunks;
            public readonly List<int> SampleRates = new List<int>();
            public readonly ManualResetEventSlim Disposed = new ManualResetEventSlim();
            public int Begins;
            public int EndpointAfter = int.MaxValue;
            public string FinalSuffix = ".";
            public volatile bool ThrowOnAccept;

            public string Text { get; private set; } = string.Empty;
            public bool IsEndpoint => _chunks >= EndpointAfter;

            public void Begin()
            {
                Begins++;
                _chunks = 0;
                Text = string.Empty;
            }

            public void Accept(float[] samples, int count, int sampleRate)
            {
                if (ThrowOnAccept)
                    throw new InvalidOperationException("엔진 실패");
                SampleRates.Add(sampleRate);
                _chunks++;
                Text += "가";
            }

            public string Finish() => Text.Length == 0 && FinalSuffix.Length == 0 ? string.Empty : Text + FinalSuffix;

            public void Dispose() => Disposed.Set();
        }

        private sealed class FakeSynthesizer : ISpeechSynthesizerEngine
        {
            public readonly List<string> Texts = new List<string>();
            public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(true);
            public readonly ManualResetEventSlim Entered = new ManualResetEventSlim();
            public bool Disposed;

            public int SampleRate => 44100;

            public float[] Synthesize(string text)
            {
                lock (Texts)
                    Texts.Add(text);
                Entered.Set();
                Gate.Wait();
                return new float[100];
            }

            public void Dispose() => Disposed = true;
        }

        private sealed class FakeInput : IAudioInput
        {
            private readonly Queue<int> _pending = new Queue<int>();
            public bool Started;
            public bool Lost;
            public VoiceError StartError;
            public bool FailStart;

            public int SampleRate => 48000;

            public void Feed(int samples) => _pending.Enqueue(samples);

            public bool TryStart(out VoiceError error)
            {
                error = StartError;
                Started = error == null && !FailStart;
                return Started;
            }

            public void Stop() => Started = false;

            public int Read(float[] buffer)
            {
                if (Started && Lost)
                    return -1;
                if (!Started || _pending.Count == 0)
                    return 0;
                return Math.Min(_pending.Dequeue(), buffer.Length);
            }
        }

        private sealed class FakeOutput : IAudioOutput
        {
            public readonly List<float[]> Chunks = new List<float[]>();
            public readonly List<int> Rates = new List<int>();
            public bool Stopped;

            public bool IsPlaying => Chunks.Count > 0;

            public void Enqueue(float[] samples, int sampleRate)
            {
                Chunks.Add(samples);
                Rates.Add(sampleRate);
            }

            public void Finish() => Chunks.Clear();

            public void Stop()
            {
                Stopped = true;
                Chunks.Clear();
            }

            public void Update()
            {
            }
        }
    }
}
