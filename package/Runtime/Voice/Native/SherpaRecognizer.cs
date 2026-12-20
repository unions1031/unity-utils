// sherpa-onnx 스트리밍 Zipformer 인식기와 Silero VAD 끝점 감지를 묶은 인식 엔진입니다.
using System;
using System.Collections.Generic;
using System.IO;

namespace UnityUtils.Voice.Native
{
    /// <summary>
    /// 스트리밍 인식 엔진입니다. 인식기에는 들어온 소리를 그대로(샘플레이트 변환은 sherpa가) 넣어 중간 결과를 내고,
    /// VAD를 쓰면 16 kHz로 바꾼 소리로 말 끝을 판단합니다.
    /// </summary>
    public sealed class SherpaRecognizer : ISpeechRecognizerEngine
    {
        private const int VadRate = 16000;
        private const int VadWindow = 512;
        private const float TailPaddingSeconds = 0.3f;

        private readonly IntPtr _recognizer;
        private readonly IntPtr _vad;
        private readonly float[] _window = new float[VadWindow];
        private readonly List<float> _resampled = new List<float>();
        private IntPtr _stream;
        private LinearResampler _resampler;
        private int _resamplerRate;
        private int _windowFill;
        private bool _speechSeen;
        private bool _vadEnded;
        private int _lastRate = VadRate;
        private readonly float _noSpeechSeconds;
        private readonly float _maxSpeechSeconds;
        private double _heardSeconds;
        private double _speechStartSeconds = ListenLimits.NoSpeech;

        private SherpaRecognizer(IntPtr recognizer, IntPtr vad, float noSpeechSeconds, float maxSpeechSeconds)
        {
            _recognizer = recognizer;
            _vad = vad;
            _noSpeechSeconds = noSpeechSeconds;
            _maxSpeechSeconds = maxSpeechSeconds;
        }

        /// <inheritdoc />
        public string Text { get; private set; } = string.Empty;

        /// <inheritdoc />
        // 무발화 상한과 말 시작 기준 최대 발화는 두 경로 모두 C#에서 잽니다(ListenLimits).
        public bool IsEndpoint =>
            (_vad != IntPtr.Zero
                ? _vadEnded
                : _stream != IntPtr.Zero && SherpaNative.OnlineStreamIsEndpoint(_recognizer, _stream) != 0) ||
            _stream != IntPtr.Zero && ListenLimits.IsOver(_heardSeconds, _speechStartSeconds, _noSpeechSeconds, _maxSpeechSeconds);

        /// <summary>모델 팩 루트의 파일로 인식기(와 VAD)를 만듭니다.</summary>
        public static SherpaRecognizer Create(SherpaVoiceOptions options)
        {
            var root = options.ModelRoot;
            // 0 이하·NaN 같은 시간 값은 엔진에 넘기지 않고 기본값으로 되돌립니다(경고 로그는 Unity 컴포넌트가 남김).
            var endSilence = ListenLimits.OrDefault(options.EndSilenceSeconds, ListenLimits.DefaultEndSilenceSeconds);
            var noSpeech = ListenLimits.OrDefault(options.NoSpeechSeconds, ListenLimits.DefaultNoSpeechSeconds);
            var maxSpeech = ListenLimits.OrDefault(options.MaxSpeechSeconds, ListenLimits.DefaultMaxSpeechSeconds);
            using var strings = new Utf8Strings();
            var config = new SherpaNative.OnlineRecognizerConfig();
            config.FeatConfig.SampleRate = VadRate;
            config.FeatConfig.FeatureDim = 80;
            config.ModelConfig.Transducer.Encoder = strings.Add(Path.Combine(root, SherpaModelLayout.SttEncoder));
            config.ModelConfig.Transducer.Decoder = strings.Add(Path.Combine(root, SherpaModelLayout.SttDecoder));
            config.ModelConfig.Transducer.Joiner = strings.Add(Path.Combine(root, SherpaModelLayout.SttJoiner));
            config.ModelConfig.Tokens = strings.Add(Path.Combine(root, SherpaModelLayout.SttTokens));
            config.ModelConfig.NumThreads = options.NumThreads;
            config.ModelConfig.Provider = strings.Add("cpu");
            config.DecodingMethod = strings.Add("greedy_search");
            config.MaxActivePaths = 4;
            config.EnableEndpoint = 1;
            // 규칙 1(말 없이 무음)은 무발화 상한, 규칙 3(듣기 시작부터 센 길이)은 무발화 상한 끝에 말을 시작해도
            // 최대 발화를 다 말할 수 있는 절대 상한입니다. 말 시작 기준 최대 발화는 C#에서 잽니다.
            config.Rule1MinTrailingSilence = noSpeech;
            config.Rule2MinTrailingSilence = endSilence;
            config.Rule3MinUtteranceLength = ListenLimits.RecognizerCap(noSpeech, maxSpeech);

            var recognizer = SherpaNative.CreateOnlineRecognizer(ref config);
            if (recognizer == IntPtr.Zero)
                throw new VoiceException(VoiceErrorCode.Internal, "음성 인식기를 만들지 못했습니다.");

            var vad = IntPtr.Zero;
            if (options.UseVad)
            {
                var vadConfig = new SherpaNative.VadModelConfig();
                vadConfig.SileroVad.Model = strings.Add(Path.Combine(root, SherpaModelLayout.Vad));
                vadConfig.SileroVad.Threshold = 0.5f;
                vadConfig.SileroVad.MinSilenceDuration = endSilence;
                vadConfig.SileroVad.MinSpeechDuration = 0.25f;
                vadConfig.SileroVad.WindowSize = VadWindow;
                vadConfig.SileroVad.MaxSpeechDuration = maxSpeech;
                vadConfig.SampleRate = VadRate;
                vadConfig.NumThreads = 1;
                vadConfig.Provider = strings.Add("cpu");
                // 말하는 동안의 소리를 담는 버퍼라 최대 발화보다 길게 둡니다(끝난 구간은 창마다 비움).
                vad = SherpaNative.CreateVoiceActivityDetector(ref vadConfig, maxSpeech + 10f);
                if (vad == IntPtr.Zero)
                {
                    SherpaNative.DestroyOnlineRecognizer(recognizer);
                    throw new VoiceException(VoiceErrorCode.Internal, "끝점 감지기를 만들지 못했습니다.");
                }
            }

            return new SherpaRecognizer(recognizer, vad, noSpeech, maxSpeech);
        }

        /// <inheritdoc />
        public void Begin()
        {
            // 입력 끝을 알린 스트림은 다시 쓰지 않고 새로 만듭니다.
            DestroyStream();
            _stream = SherpaNative.CreateOnlineStream(_recognizer);
            if (_stream == IntPtr.Zero)
                throw new InvalidOperationException("인식 스트림을 만들지 못했습니다.");
            Text = string.Empty;
            _windowFill = 0;
            _speechSeen = false;
            _vadEnded = false;
            _heardSeconds = 0;
            _speechStartSeconds = ListenLimits.NoSpeech;
            _resampler?.Reset();
            if (_vad != IntPtr.Zero)
                SherpaNative.VoiceActivityDetectorReset(_vad);
        }

        /// <inheritdoc />
        public void Accept(float[] samples, int count, int sampleRate)
        {
            if (_stream == IntPtr.Zero)
                throw new InvalidOperationException("Begin 전에 소리를 넣었습니다.");
            if (count <= 0)
                return;
            _lastRate = sampleRate;
            var chunkStart = _heardSeconds;
            _heardSeconds += count / (double)sampleRate;
            SherpaNative.OnlineStreamAcceptWaveform(_stream, sampleRate, samples, count);
            Decode();
            if (_vad != IntPtr.Zero)
                FeedVad(samples, count, sampleRate, chunkStart);
            // 말 시작은 VAD가 말소리를 처음 잡거나 인식 글자가 처음 나온 위치입니다(VAD를 끄면 글자만).
            if (_speechStartSeconds < 0 && Text.Length > 0)
                _speechStartSeconds = chunkStart;
        }

        /// <inheritdoc />
        public string Finish()
        {
            if (_stream == IntPtr.Zero)
                return Text;
            // 마지막 글자가 남지 않게 짧은 무음을 붙인 뒤 입력 끝을 알립니다.
            var padding = new float[(int)(_lastRate * TailPaddingSeconds)];
            SherpaNative.OnlineStreamAcceptWaveform(_stream, _lastRate, padding, padding.Length);
            SherpaNative.OnlineStreamInputFinished(_stream);
            Decode();
            DestroyStream();
            return Text;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            DestroyStream();
            if (_vad != IntPtr.Zero)
                SherpaNative.DestroyVoiceActivityDetector(_vad);
            SherpaNative.DestroyOnlineRecognizer(_recognizer);
        }

        private void Decode()
        {
            while (SherpaNative.IsOnlineStreamReady(_recognizer, _stream) != 0)
                SherpaNative.DecodeOnlineStream(_recognizer, _stream);

            var result = SherpaNative.GetOnlineStreamResult(_recognizer, _stream);
            if (result == IntPtr.Zero)
                return;
            try
            {
                // SherpaOnnxOnlineRecognizerResult의 첫 필드가 text입니다.
                Text = (Utf8Strings.Read(System.Runtime.InteropServices.Marshal.ReadIntPtr(result)) ?? string.Empty).Trim();
            }
            finally
            {
                SherpaNative.DestroyOnlineRecognizerResult(result);
            }
        }

        private void FeedVad(float[] samples, int count, int sampleRate, double chunkStart)
        {
            _resampled.Clear();
            if (sampleRate == VadRate)
            {
                for (var i = 0; i < count; i++)
                    _resampled.Add(samples[i]);
            }
            else
            {
                if (_resampler == null || _resamplerRate != sampleRate)
                {
                    _resampler = new LinearResampler(sampleRate, VadRate);
                    _resamplerRate = sampleRate;
                }

                _resampler.Process(samples, count, _resampled);
            }

            foreach (var sample in _resampled)
            {
                _window[_windowFill++] = sample;
                if (_windowFill < VadWindow)
                    continue;
                _windowFill = 0;
                SherpaNative.VoiceActivityDetectorAcceptWaveform(_vad, _window, VadWindow);
                if (SherpaNative.VoiceActivityDetectorDetected(_vad) != 0)
                {
                    _speechSeen = true;
                    if (_speechStartSeconds < 0)
                        _speechStartSeconds = chunkStart;
                }
                else if (_speechSeen)
                    _vadEnded = true;
                // 잘라 둔 말소리 구간은 쓰지 않으므로 바로 비웁니다.
                SherpaNative.VoiceActivityDetectorClear(_vad);
            }
        }

        private void DestroyStream()
        {
            if (_stream == IntPtr.Zero)
                return;
            SherpaNative.DestroyOnlineStream(_stream);
            _stream = IntPtr.Zero;
        }
    }
}
