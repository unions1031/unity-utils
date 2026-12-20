// 누르고 말하기·합성 재생을 다루는 음성 상태 기계입니다(엔진·입출력은 바꿔 끼움).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Voice
{
    /// <summary>
    /// 엔진(인식·합성)과 입출력(마이크·재생)을 묶어 <see cref="IVoiceProvider"/>를 구현합니다.
    /// 공개 함수와 <see cref="Update"/>는 메인 스레드에서 부릅니다. 엔진 호출은 전용 작업 스레드 하나에서 하고,
    /// 결과와 이벤트는 다음 <see cref="Update"/>에서 메인 스레드로 냅니다.
    /// 듣기와 말하기는 동시에 하지 않습니다(말하는 중 듣기를 시작하면 재생을 멈춤).
    /// </summary>
    public sealed class VoiceSession : IVoiceProvider, IListeningSession, IDisposable
    {
        /// <summary>Speak 한 번에 받는 최대 글자 수입니다.</summary>
        public const int MaxTextLength = 1000;

        private readonly Func<CancellationToken, VoiceEngines> _load;
        private readonly IAudioInput _input;
        private readonly IAudioOutput _output;
        private readonly VoiceWorker _worker = new VoiceWorker("UnityUtils.Voice");
        private readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        private readonly float[] _readBuffer = new float[8192];
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        // 메인 스레드 상태
        private TaskCompletionSource<bool> _init;
        private int _op;
        private bool _finishing;
        private bool _synthesisDone;
        private bool _disposed;
        private VoiceState _reported;
        private bool _notifying;

        // 작업 스레드 상태
        private VoiceEngines _engines;
        private int _utterance;
        private string _lastText;
        private volatile bool _synthesizing;

        /// <summary>세션을 만듭니다. <paramref name="loadEngines"/>는 작업 스레드에서 불립니다.</summary>
        public VoiceSession(Func<CancellationToken, VoiceEngines> loadEngines, IAudioInput input, IAudioOutput output)
        {
            _load = loadEngines ?? throw new ArgumentNullException(nameof(loadEngines));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _output = output ?? throw new ArgumentNullException(nameof(output));
        }

        /// <inheritdoc />
        public VoiceState State { get; private set; }

        /// <inheritdoc />
        public bool IsReady => State == VoiceState.Ready || State == VoiceState.Listening || State == VoiceState.Speaking;

        bool IListeningSession.IsEndingListening => State == VoiceState.Listening && _finishing;

        /// <inheritdoc />
        public event Action Initialized;

        /// <inheritdoc />
        public event Action<string> PartialTranscript;

        /// <inheritdoc />
        public event Action<string> FinalTranscript;

        /// <inheritdoc />
        public event Action<VoiceError> Error;

        /// <inheritdoc />
        public event Action PlaybackFinished;

        /// <inheritdoc />
        public event Action<VoiceState> StateChanged;

        /// <inheritdoc />
        public Task InitializeVoice(CancellationToken cancellationToken = default)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(VoiceSession));
            if (IsReady)
                return Task.CompletedTask;
            if (State == VoiceState.Initializing)
                return _init.Task;

            State = VoiceState.Initializing;
            var init = _init = new TaskCompletionSource<bool>();
            // Dispose하면 진행 중인 불러오기(Android 팩 복사 포함)도 멈추게 세션 수명 토큰과 묶습니다.
            var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            _worker.Post(() =>
            {
                using (linked)
                    LoadOnWorker(init, linked.Token);
            });
            NotifyState();
            return init.Task;
        }

        /// <inheritdoc />
        public void BeginListening()
        {
            if (_disposed)
                return;
            switch (State)
            {
                case VoiceState.Ready:
                    break;
                case VoiceState.Speaking:
                    StopSpeaking();
                    break;
                case VoiceState.Listening:
                    RaiseError(VoiceErrorCode.Busy, "이미 듣는 중입니다.");
                    return;
                default:
                    RaiseError(VoiceErrorCode.NotReady, "음성이 아직 준비되지 않았습니다.");
                    return;
            }

            if (!_input.TryStart(out var error))
            {
                // 말하던 중이었으면 이미 Ready로 바뀌었으므로 알립니다.
                RaiseError(error ?? new VoiceError(VoiceErrorCode.MicrophoneFailed, "마이크를 시작하지 못했습니다."));
                NotifyState();
                return;
            }

            var id = NextOp();
            _finishing = false;
            State = VoiceState.Listening;
            PostWork(id, () =>
            {
                _utterance = id;
                _lastText = string.Empty;
                _engines.Recognizer.Begin();
            });
            NotifyState();
        }

        /// <inheritdoc />
        public void EndListening()
        {
            if (_disposed || State != VoiceState.Listening || _finishing)
                return;

            if (!PumpInput())
            {
                NotifyState();
                return;
            }
            _input.Stop();
            _finishing = true;
            var id = _op;
            PostWork(id, () => FinishOnWorker(id));
        }

        /// <inheritdoc />
        public void Speak(string text)
        {
            if (_disposed)
                return;
            switch (State)
            {
                case VoiceState.Ready:
                    break;
                case VoiceState.Listening:
                case VoiceState.Speaking:
                    RaiseError(VoiceErrorCode.Busy, "듣거나 말하는 중입니다.");
                    return;
                default:
                    RaiseError(VoiceErrorCode.NotReady, "음성이 아직 준비되지 않았습니다.");
                    return;
            }

            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength)
            {
                RaiseError(VoiceErrorCode.InvalidText, "문장이 비었거나 " + MaxTextLength + "자를 넘습니다.");
                return;
            }

            var sentences = SentenceSplitter.Split(text);
            var id = NextOp();
            _synthesisDone = false;
            State = VoiceState.Speaking;
            PostWork(id, () => SynthesizeOnWorker(id, sentences));
            NotifyState();
        }

        /// <inheritdoc />
        public void Cancel()
        {
            if (_disposed)
                return;
            if (State == VoiceState.Listening)
                StopListening();
            else if (State == VoiceState.Speaking)
                StopSpeaking();
            NotifyState();
        }

        /// <summary>마이크 입력을 엔진으로 넘기고, 재생 끝을 확인하고, 작업 스레드 결과를 이벤트로 냅니다. 매 프레임 부릅니다.</summary>
        public void Update()
        {
            if (_disposed)
                return;
            // 마이크가 끊겨 오류를 알릴 때 구독자가 Dispose할 수 있습니다.
            if (State == VoiceState.Listening && !_finishing && !PumpInput() && _disposed)
                return;

            _output.Update();
            while (_main.TryDequeue(out var action))
                action();

            if (State == VoiceState.Speaking && _synthesisDone && !_output.IsPlaying)
            {
                State = VoiceState.Ready;
                PlaybackFinished?.Invoke();
            }
            NotifyState();
        }

        /// <summary>듣기·재생을 멈추고 작업 스레드에서 엔진을 정리합니다.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            NextOp();
            if (State == VoiceState.Listening)
                _input.Stop();
            else if (State == VoiceState.Speaking)
                _output.Stop();
            State = VoiceState.Uninitialized;

            var init = _init;
            _init = null;
            init?.TrySetCanceled();
            _lifetime.Cancel();

            _worker.Post(() =>
            {
                _engines?.Dispose();
                _engines = null;
            });
            // 합성은 중간에 멈출 수 없어 문장 하나가 끝날 때까지 걸립니다. 그동안 메인 스레드를 막지 않고, 작업 스레드가 끝난 뒤 스스로 엔진을 정리하게 둡니다.
            _worker.Complete(_synthesizing ? TimeSpan.Zero : TimeSpan.FromSeconds(3));
            // 정리를 마친 뒤 알립니다(구독자가 예외를 던져도 엔진·작업 스레드는 정리됨).
            NotifyState();
        }

        private int NextOp() => Interlocked.Increment(ref _op);

        // 상태 알림은 공개 함수가 할 일을 마친 뒤 냅니다. 구독자가 그 안에서 다른 함수를 불러도 진행 중인 전이가 어긋나지 않게 하려는 것입니다.
        // 알리는 중 구독자가 상태를 또 바꾸면 지금 알림을 모든 구독자에게 마친 뒤 다음 상태를 이어서 알립니다(모두 같은 순서로 받음).
        private void NotifyState()
        {
            if (_notifying)
                return;
            _notifying = true;
            try
            {
                while (State != _reported)
                {
                    _reported = State;
                    StateChanged?.Invoke(_reported);
                }
            }
            finally
            {
                _notifying = false;
            }
        }

        private bool IsCurrent(int id) => Volatile.Read(ref _op) == id;

        private void StopListening()
        {
            NextOp();
            _input.Stop();
            _finishing = false;
            State = VoiceState.Ready;
        }

        private void StopSpeaking()
        {
            NextOp();
            _output.Stop();
            _synthesisDone = false;
            State = VoiceState.Ready;
        }

        // 장치가 끊겨 듣기를 멈췄으면 거짓을 돌려줍니다.
        private bool PumpInput()
        {
            var id = _op;
            var rate = _input.SampleRate;
            int count;
            while ((count = _input.Read(_readBuffer)) > 0)
            {
                var chunk = new float[count];
                Array.Copy(_readBuffer, chunk, count);
                PostWork(id, () => AcceptOnWorker(id, chunk, rate));
            }

            if (count == 0)
                return true;
            StopListening();
            // 오류 구독자가 바로 다시 듣기를 시작해도 Ready 전이를 건너뛰지 않게 상태를 먼저 알립니다.
            NotifyState();
            if (_disposed)
                return false;
            RaiseError(VoiceErrorCode.MicrophoneNotFound, "듣는 중 마이크 연결이 끊겼습니다.");
            return false;
        }

        // 작업 스레드에서 엔진 예외가 나면 그 작업이 아직 현재일 때만 멈추고 Internal 오류를 냅니다.
        private void PostWork(int id, Action work)
        {
            _worker.Post(() =>
            {
                if (_engines == null)
                    return;
                try
                {
                    work();
                }
                catch (Exception e)
                {
                    var name = e.GetType().Name;
                    _main.Enqueue(() =>
                    {
                        if (_op != id)
                            return;
                        if (State == VoiceState.Listening)
                            StopListening();
                        else if (State == VoiceState.Speaking)
                            StopSpeaking();
                        RaiseError(VoiceErrorCode.Internal, "음성 엔진 오류입니다(" + name + ").");
                    });
                }
            });
        }

        private void LoadOnWorker(TaskCompletionSource<bool> init, CancellationToken cancellationToken)
        {
            VoiceEngines engines = null;
            VoiceError error = null;
            var cancelled = false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                engines = _load(cancellationToken) ?? throw new InvalidOperationException("엔진이 없습니다.");
                if (cancellationToken.IsCancellationRequested)
                {
                    // 정리 중 예외가 나도 정리한 엔진을 _engines에 넣지 않게 먼저 비웁니다.
                    var loaded = engines;
                    engines = null;
                    cancelled = true;
                    loaded.Dispose();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                cancelled = true;
            }
            catch (Exception e)
            {
                error = ToError(e);
            }

            if (engines != null)
            {
                _engines?.Dispose();
                _engines = engines;
            }

            _main.Enqueue(() =>
            {
                if (_init != init)
                    return;
                _init = null;
                try
                {
                    if (cancelled)
                    {
                        State = VoiceState.Uninitialized;
                    }
                    else if (error != null)
                    {
                        State = VoiceState.Failed;
                        RaiseError(error);
                    }
                    else
                    {
                        State = VoiceState.Ready;
                        Initialized?.Invoke();
                    }
                }
                finally
                {
                    if (cancelled)
                        init.TrySetCanceled();
                    else
                        init.TrySetResult(true);
                }
            });
        }

        private void AcceptOnWorker(int id, float[] chunk, int sampleRate)
        {
            // Cancel 뒤 큐에 남은 조각은 디코딩하지 않습니다.
            if (_utterance != id || !IsCurrent(id))
                return;
            var recognizer = _engines.Recognizer;
            recognizer.Accept(chunk, chunk.Length, sampleRate);
            var text = recognizer.Text ?? string.Empty;
            if (text != _lastText)
            {
                _lastText = text;
                _main.Enqueue(() =>
                {
                    if (_op == id && State == VoiceState.Listening)
                        PartialTranscript?.Invoke(text);
                });
            }

            if (recognizer.IsEndpoint)
                FinishOnWorker(id);
        }

        private void FinishOnWorker(int id)
        {
            if (_utterance != id || !IsCurrent(id))
                return;
            _utterance = 0;
            var text = _engines.Recognizer.Finish() ?? string.Empty;
            _main.Enqueue(() =>
            {
                if (_op != id || State != VoiceState.Listening)
                    return;
                _input.Stop();
                _finishing = false;
                State = VoiceState.Ready;
                FinalTranscript?.Invoke(text);
            });
        }

        private void SynthesizeOnWorker(int id, IReadOnlyList<string> sentences)
        {
            var synthesizer = _engines.Synthesizer;
            var rate = synthesizer.SampleRate;
            foreach (var sentence in sentences)
            {
                float[] samples;
                // 표시를 먼저 쓰고 나서 현재 작업인지 봅니다. Dispose는 작업 번호를 올린 뒤 표시를 읽으므로, 둘 중 하나는 반드시 상대를 봅니다.
                _synthesizing = true;
                try
                {
                    Thread.MemoryBarrier();
                    if (!IsCurrent(id))
                        return;
                    samples = synthesizer.Synthesize(sentence);
                }
                finally
                {
                    _synthesizing = false;
                }
                _main.Enqueue(() =>
                {
                    if (_op == id && State == VoiceState.Speaking && samples != null && samples.Length > 0)
                        _output.Enqueue(samples, rate);
                });
            }

            _main.Enqueue(() =>
            {
                if (_op == id && State == VoiceState.Speaking)
                    _synthesisDone = true;
            });
        }

        private static VoiceError ToError(Exception e)
        {
            switch (e)
            {
                case VoiceException voice:
                    return new VoiceError(voice.Code, voice.Message);
                case DllNotFoundException _:
                case EntryPointNotFoundException _:
                case BadImageFormatException _:
                    return new VoiceError(VoiceErrorCode.RuntimeMissing, "네이티브 런타임을 불러오지 못했습니다(" + e.GetType().Name + ").");
                default:
                    return new VoiceError(VoiceErrorCode.Internal, "음성 엔진을 불러오지 못했습니다(" + e.GetType().Name + ").");
            }
        }

        private void RaiseError(VoiceErrorCode code, string message) => RaiseError(new VoiceError(code, message));

        private void RaiseError(VoiceError error) => Error?.Invoke(error);
    }
}
