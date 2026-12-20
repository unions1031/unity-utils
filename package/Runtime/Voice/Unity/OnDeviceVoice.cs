// 장면에 놓고 쓰는 기기 안 음성 컴포넌트(sherpa-onnx STT·VAD·TTS, 마이크, AudioSource)입니다.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using UnityUtils.Voice.Native;

namespace UnityUtils.Voice
{
    /// <summary>
    /// <see cref="IVoiceProvider"/>의 기본 구현입니다. 모델 팩은 StreamingAssets/UnityUtilsVoice/&lt;팩 이름&gt;에서 읽고,
    /// Android는 앱 안의 팩을 persistentDataPath로 복사해 확인한 뒤 읽습니다. 네이티브 런타임은 프로젝트에 설치된 플러그인을 씁니다.
    /// 상위 계층은 이 컴포넌트 대신 다른 IVoiceProvider를 끼울 수 있습니다.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("UnityUtils/On-device Voice")]
    public sealed class OnDeviceVoice : MonoBehaviour, IVoiceProvider
    {
        /// <summary>StreamingAssets(와 Android 복사본) 아래 팩 폴더 이름입니다.</summary>
        public const string StreamingFolder = "UnityUtilsVoice";

        [Tooltip("StreamingAssets/UnityUtilsVoice 아래 모델 팩 폴더 이름")]
        [SerializeField] private string modelPack = "voice-model-ko";

        [Tooltip("Start에서 InitializeVoice를 부릅니다.")]
        [SerializeField] private bool initializeOnStart = true;

        [Tooltip("InitializeVoice 때 마이크 권한 창을 띄웁니다(Android). 끄면 듣기를 시작할 때만 띄웁니다.")]
        [SerializeField] private bool requestPermissionOnInitialize = true;

        [Tooltip("Silero VAD로 말 끝을 감지합니다. 끄면 인식기의 끝점 규칙만 씁니다.")]
        [SerializeField] private bool useVad = true;

        [Tooltip("말이 끝난 뒤 이만큼(초) 조용하면 버튼을 누르고 있어도 최종 결과를 냅니다.")]
        [SerializeField, Range(0.3f, 3f)] private float endSilenceSeconds = ListenLimits.DefaultEndSilenceSeconds;

        [Tooltip("말을 시작하지 않은 채 이만큼(초) 지나면 빈 최종 결과로 듣기를 끝냅니다.")]
        [SerializeField, Range(5f, 120f)] private float noSpeechSeconds = ListenLimits.DefaultNoSpeechSeconds;

        [Tooltip("말을 시작한 뒤 이만큼(초) 지나면 버튼을 누르고 있어도 최종 결과를 냅니다.")]
        [SerializeField, Range(5f, 120f)] private float maxSpeechSeconds = ListenLimits.DefaultMaxSpeechSeconds;

        [Tooltip("듣는 중 앱이 초점을 잃으면(XR 시스템 메뉴 등) 듣기를 끝내고 그때까지 인식한 말을 최종 결과로 냅니다. 마이크 권한 창 때문의 초점 잃음은 무시합니다. 데스크톱에서 켜면 다른 창으로 갈 때마다 듣기가 끝납니다.")]
        [SerializeField] private bool endListeningOnFocusLoss;

        [Tooltip("엔진마다 쓰는 CPU 스레드 수")]
        [SerializeField, Range(1, 4)] private int numThreads = 2;

        [Tooltip("합성 언어 코드(Supertonic 3, 예: ko, en)")]
        [SerializeField] private string language = "ko";

        [Tooltip("합성 음색 번호(0부터)")]
        [SerializeField, Min(0)] private int speaker;

        [Tooltip("합성 속도(1이 보통)")]
        [SerializeField, Range(0.5f, 2f)] private float speed = 1f;

        [Tooltip("합성 단계 수. 클수록 느리고 곱습니다.")]
        [SerializeField, Range(1, 16)] private int steps = 5;

        [Tooltip("마이크 장치 이름. 비우면 기본 장치")]
        [SerializeField] private string microphoneDevice = "";

        [Tooltip("합성한 소리를 낼 AudioSource. 비우면 같은 오브젝트에 만듭니다.")]
        [SerializeField] private AudioSource audioSource;

        [SerializeField] private UnityEvent onInitialized = new UnityEvent();
        [SerializeField] private UnityEvent<string> onPartialTranscript = new UnityEvent<string>();
        [SerializeField] private UnityEvent<string> onFinalTranscript = new UnityEvent<string>();
        [Tooltip("오류 코드와 설명(\"Code: 설명\")")]
        [SerializeField] private UnityEvent<string> onError = new UnityEvent<string>();
        [SerializeField] private UnityEvent onPlaybackFinished = new UnityEvent();
        [SerializeField] private UnityEvent<VoiceState> onStateChanged = new UnityEvent<VoiceState>();

        private VoiceSession _session;
        private IAudioInput _input;
        private AudioSourceOutput _output;
        private LoadPlan _plan;
        private bool _destroyed;
        private VoiceListenFlow _flow;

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

        /// <summary>
        /// 모델 팩 루트(manifest.json이 있는 폴더)를 직접 정합니다. 비우면 StreamingAssets(Android는 복사본)를 씁니다.
        /// 앱이 실행 중 팩을 받아 persistentDataPath에 두는 경우에 씁니다. InitializeVoice 전에 정합니다.
        /// </summary>
        public string ModelRoot { get; set; }

        /// <summary>Start에서 <see cref="InitializeVoice"/>를 부를지입니다(기본 켬). 끄면 앱이 직접 부릅니다. Start 전에 정합니다.</summary>
        public bool InitializeOnStart
        {
            get => initializeOnStart;
            set => initializeOnStart = value;
        }

        /// <summary>
        /// <see cref="InitializeVoice"/> 때 마이크 권한 창을 띄울지입니다(Android, 기본 켬). 끄면 권한이 없을 때 듣기를 시작하는 순간에만 띄웁니다.
        /// 음성을 미리 올리면서 권한 창은 마이크를 처음 누를 때 보이려는 앱이 끕니다. InitializeVoice 전에 정합니다.
        /// </summary>
        public bool RequestPermissionOnInitialize
        {
            get => requestPermissionOnInitialize;
            set => requestPermissionOnInitialize = value;
        }

        /// <summary>모델 팩 폴더 이름입니다. InitializeVoice 전에 바꿉니다.</summary>
        public string ModelPack
        {
            get => modelPack;
            set => modelPack = value;
        }

        /// <summary>말이 끝난 뒤 이만큼(초) 조용하면 듣기를 끝냅니다(기본 2초). InitializeVoice 전에 정합니다.</summary>
        public float EndSilenceSeconds
        {
            get => endSilenceSeconds;
            set => endSilenceSeconds = value;
        }

        /// <summary>말을 시작하지 않은 채 이만큼(초) 지나면 빈 최종 결과로 듣기를 끝냅니다(기본 30초). InitializeVoice 전에 정합니다.</summary>
        public float NoSpeechSeconds
        {
            get => noSpeechSeconds;
            set => noSpeechSeconds = value;
        }

        /// <summary>말을 시작한 뒤 이만큼(초) 지나면 듣기를 끝냅니다(기본 60초). InitializeVoice 전에 정합니다.</summary>
        public float MaxSpeechSeconds
        {
            get => maxSpeechSeconds;
            set => maxSpeechSeconds = value;
        }

        /// <summary>
        /// 켜면 듣는 중 앱이 초점을 잃을 때(XR 시스템 메뉴 등) <see cref="EndListening"/>처럼 듣기를 끝내 그때까지 인식한 말을 최종 결과로 냅니다(기본 꺼짐).
        /// 마이크 권한 창을 요청한 직후의 초점 잃음은 무시하고, 권한 창에서 초점이 돌아온 뒤에는 다시 끝냅니다. 말하기는 건드리지 않습니다.
        /// 데스크톱에서 켜면 다른 창으로 갈 때마다 듣기가 끝나므로 보통 XR에서만 켭니다.
        /// </summary>
        public bool EndListeningOnFocusLoss
        {
            get => endListeningOnFocusLoss;
            set => endListeningOnFocusLoss = value;
        }

        /// <summary>합성 소리를 내는 출력입니다.</summary>
        public AudioSourceOutput Output => _output;

        /// <inheritdoc />
        public VoiceState State => _session?.State ?? VoiceState.Uninitialized;

        /// <inheritdoc />
        public bool IsReady => _session != null && _session.IsReady;

        /// <summary>
        /// 마이크 권한이 없어 <see cref="BeginListening"/>이 권한 창을 띄우고 결과를 기다리는 중이면 참입니다(Android).
        /// 이 동안 <see cref="State"/>는 Ready 그대로라 듣는 중으로 알리지 않습니다. 허용되면 듣기를 시작해 Listening이 되고,
        /// 거절·막힘·결과 제한 시간이면 MicrophonePermissionDenied 오류로 끝납니다. 권한 창 때문이 아닌 앱 일시 정지로 기다리기를 그만둘 때도
        /// 같은 오류를 냅니다(<see cref="Cancel"/>·<see cref="EndListening"/>로 그만두면 오류 없음).
        /// </summary>
        public bool IsAwaitingPermission => _flow != null && _flow.IsAwaitingPermission;

        /// <summary>마이크 대신 쓸 입력을 정합니다(시험·녹음 파일 재생). 초기화 전에 부릅니다.</summary>
        public void SetAudioInput(IAudioInput input)
        {
            if (_session != null)
                throw new InvalidOperationException("세션을 만든 뒤에는 입력을 바꿀 수 없습니다.");
            _input = input ?? throw new ArgumentNullException(nameof(input));
        }

        private void Start()
        {
            if (initializeOnStart)
                _ = InitializeVoice();
        }

        // 권한 기다리기·초점 잃음 판단은 순수 규칙(VoiceListenFlow)이 하고, 여기서는 Unity 알림과 시각을 넘깁니다.
        private VoiceListenFlow Flow => _flow ??= new VoiceListenFlow(
            () => _session, MicrophoneAccess.Instance, RaiseError, message => Debug.Log(message, this));

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private void Update()
        {
            Flow.Update(Now);
            _session?.Update();
        }

        // 꺼지거나 앱이 멈추면 Update가 돌지 않아 마이크가 켜진 채 남으므로 듣기·재생을 멈춥니다.
        private void OnDisable() => Flow.Cancel("컴포넌트가 꺼짐");

        private void OnApplicationPause(bool paused) => Flow.PauseChanged(paused, Now);

        // Quest의 시스템 메뉴는 앱을 일시 정지하지 않고 초점만 가져가 마이크가 메뉴에서 한 말까지 받으므로, 켜 두면 듣기를 끝냅니다.
        private void OnApplicationFocus(bool focused) => Flow.FocusChanged(focused, endListeningOnFocusLoss, Now);

        private void OnDestroy()
        {
            _destroyed = true;
            _flow?.Stop();
            _session?.Dispose();
            _session = null;
        }

        /// <inheritdoc />
        public Task InitializeVoice(CancellationToken cancellationToken = default)
        {
            if (_destroyed)
                return Task.CompletedTask;
            EnsureSession();
            if (_session.State == VoiceState.Uninitialized || _session.State == VoiceState.Failed)
            {
                // Android 권한 창은 초기화 때 미리 띄웁니다(끄면 듣기를 시작할 때). 거절해도 TTS는 씁니다.
                if (requestPermissionOnInitialize)
                    MicrophonePermission.Request();
                _plan = CreatePlan();
            }

            return _session.InitializeVoice(cancellationToken);
        }

        /// <summary>
        /// 듣기를 시작합니다(누르기). 말하는 중이면 재생을 멈추고 듣습니다. 중간 결과는 <see cref="PartialTranscript"/>로 옵니다.
        /// Android에서 마이크 권한이 없고 막히지 않았으면 권한 창을 띄우고 결과를 기다립니다(<see cref="IsAwaitingPermission"/>).
        /// 허용이면 그때 듣기를 시작하고, 거절·결과 제한 시간이면 MicrophonePermissionDenied 오류로 끝납니다.
        /// 기다리는 중 다시 부르면 Busy 오류입니다.
        /// </summary>
        public void BeginListening()
        {
            if (_destroyed)
                return;
            EnsureSession();
            // 시험 입력(SetAudioInput)은 마이크 권한과 상관없어 기다리지 않습니다.
            Flow.BeginListening(_input is MicrophoneInput, Now);
        }

        /// <summary>
        /// 듣기를 끝냅니다(떼기). 남은 소리를 처리한 뒤 <see cref="FinalTranscript"/>가 한 번 옵니다.
        /// 권한 결과를 기다리는 중이면 기다리기를 그만두고 최종 결과는 내지 않습니다(그 뒤 허용돼도 듣지 않음).
        /// </summary>
        public void EndListening()
        {
            if (_destroyed)
                return;
            Flow.EndListening();
        }

        /// <inheritdoc />
        public void Speak(string text)
        {
            if (_destroyed)
                return;
            EnsureSession();
            Flow.Speak(text);
        }

        /// <summary>듣기·합성·재생과 권한 결과 기다리기를 멈춥니다. 최종 결과와 PlaybackFinished는 오지 않습니다.</summary>
        public void Cancel()
        {
            if (_destroyed)
                return;
            Flow.Cancel("취소");
        }

        private void RaiseError(VoiceError error)
        {
            Error?.Invoke(error);
            onError.Invoke(error.ToString());
        }

        private void EnsureSession()
        {
            if (_session != null)
                return;
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }

            // 조각 끝을 isPlaying으로 보므로 반복 재생을 끕니다.
            audioSource.loop = false;

            _input ??= new MicrophoneInput(microphoneDevice);
            _output = new AudioSourceOutput(audioSource);
            _session = new VoiceSession(ct => Load(_plan, ct), _input, _output);
            _session.Initialized += () =>
            {
                Initialized?.Invoke();
                onInitialized.Invoke();
            };
            _session.PartialTranscript += text =>
            {
                PartialTranscript?.Invoke(text);
                onPartialTranscript.Invoke(text);
            };
            _session.FinalTranscript += text =>
            {
                FinalTranscript?.Invoke(text);
                onFinalTranscript.Invoke(text);
            };
            _session.Error += RaiseError;
            _session.PlaybackFinished += () =>
            {
                PlaybackFinished?.Invoke();
                onPlaybackFinished.Invoke();
            };
            _session.StateChanged += state =>
            {
                StateChanged?.Invoke(state);
                onStateChanged.Invoke(state);
            };
        }

        // 메인 스레드에서만 읽을 수 있는 경로와 인스펙터 값을 잡아 작업 스레드로 넘깁니다.
        private LoadPlan CreatePlan()
        {
            WarnInvalidSeconds(nameof(EndSilenceSeconds), endSilenceSeconds, ListenLimits.DefaultEndSilenceSeconds);
            WarnInvalidSeconds(nameof(NoSpeechSeconds), noSpeechSeconds, ListenLimits.DefaultNoSpeechSeconds);
            WarnInvalidSeconds(nameof(MaxSpeechSeconds), maxSpeechSeconds, ListenLimits.DefaultMaxSpeechSeconds);
            var options = new SherpaVoiceOptions
            {
                NumThreads = numThreads,
                UseVad = useVad,
                EndSilenceSeconds = endSilenceSeconds,
                NoSpeechSeconds = noSpeechSeconds,
                MaxSpeechSeconds = maxSpeechSeconds,
                Language = language,
                Speaker = speaker,
                Speed = speed,
                Steps = steps,
                Check = PackCheck.Full,
            };
            var plan = new LoadPlan { Options = options, WindowsOnnxRuntime = WindowsOnnxRuntime.BundledPath() };
            if (!string.IsNullOrEmpty(ModelRoot))
            {
                options.ModelRoot = ModelRoot;
            }
            else
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                // APK 안 StreamingAssets는 파일 경로로 열 수 없어 앱 전용 폴더로 복사합니다.
                plan.ApkPath = Application.dataPath;
                plan.ApkPrefix = "assets/" + StreamingFolder + "/" + modelPack + "/";
                options.ModelRoot = Path.Combine(Application.persistentDataPath, StreamingFolder, modelPack);
#else
                options.ModelRoot = Path.Combine(Application.streamingAssetsPath, StreamingFolder, modelPack);
#endif
            }

            return plan;
        }

        // 코드로 넣은 값은 인스펙터 범위가 막지 않으므로, 쓸 수 없는 값이면 인식기가 기본값으로 되돌린다고 알립니다.
        private void WarnInvalidSeconds(string name, float value, float fallback)
        {
            if (!ListenLimits.IsValidSeconds(value))
                Debug.LogWarning("[UnityUtils] " + name + " 값(" + value + ")은 쓸 수 없어 기본값 " + fallback + "초를 씁니다.", this);
        }

        // 작업 스레드에서 불립니다.
        private static VoiceEngines Load(LoadPlan plan, CancellationToken cancellationToken)
        {
            WindowsOnnxRuntime.Preload(plan.WindowsOnnxRuntime);
            if (plan.ApkPath != null)
            {
                // 복사할 때 전체 SHA-256을 확인하고 표식을 남기므로, 불러오기 전에는 크기만 봅니다.
                PackInstaller.CopyAsync(PackInstaller.ZipSource(plan.ApkPath, plan.ApkPrefix), plan.Options.ModelRoot, cancellationToken)
                    .GetAwaiter().GetResult();
                plan.Options.Check = PackCheck.Size;
            }

            return SherpaVoice.Load(plan.Options, cancellationToken);
        }

        // 듣기 흐름에 MicrophonePermission을 넘깁니다.
        private sealed class MicrophoneAccess : IMicrophoneAccess
        {
            public static readonly MicrophoneAccess Instance = new MicrophoneAccess();

            public bool IsGranted => MicrophonePermission.IsGranted;

            public bool IsBlocked => MicrophonePermission.IsBlocked;

            public bool DeniedSinceRequest => MicrophonePermission.DeniedSinceRequest;

            public bool RequestedRecently => MicrophonePermission.RequestedRecently;

            public bool IgnoresFocusLoss => MicrophonePermission.IgnoresFocusLoss;

            public void Request() => MicrophonePermission.Request();

            public void FocusLost() => MicrophonePermission.NoteFocusLost();

            public void FocusReturned() => MicrophonePermission.NoteFocusReturned();
        }

        private sealed class LoadPlan
        {
            public SherpaVoiceOptions Options;
            public string ApkPath;
            public string ApkPrefix;
            public string WindowsOnnxRuntime;
        }
    }
}
