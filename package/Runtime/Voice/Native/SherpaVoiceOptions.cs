// sherpa-onnx 음성 엔진 설정과 모델 팩 안 파일 위치입니다.
namespace UnityUtils.Voice.Native
{
    /// <summary>sherpa-onnx 엔진(Zipformer 한국어 STT, Silero VAD, Supertonic 3 TTS) 설정입니다.</summary>
    public sealed class SherpaVoiceOptions
    {
        /// <summary>모델 팩 루트(manifest.json이 있는 폴더)입니다.</summary>
        public string ModelRoot { get; set; }

        /// <summary>불러오기 전 확인 강도입니다.</summary>
        public PackCheck Check { get; set; } = PackCheck.Full;

        /// <summary>엔진마다 쓰는 ONNX Runtime 스레드 수입니다(1~4).</summary>
        public int NumThreads { get; set; } = 2;

        /// <summary>참이면 Silero VAD로 말 끝을 감지하고, 거짓이면 인식기 끝점 규칙만 씁니다.</summary>
        public bool UseVad { get; set; } = true;

        /// <summary>말이 끝난 뒤 이만큼(초) 조용하면 듣기를 끝냅니다.</summary>
        public float EndSilenceSeconds { get; set; } = ListenLimits.DefaultEndSilenceSeconds;

        /// <summary>말을 시작하지 않은 채 이만큼(초) 지나면 듣기를 끝냅니다(빈 최종 결과).</summary>
        public float NoSpeechSeconds { get; set; } = ListenLimits.DefaultNoSpeechSeconds;

        /// <summary>말을 시작한 뒤 이만큼(초) 지나면 듣기를 끝냅니다.</summary>
        public float MaxSpeechSeconds { get; set; } = ListenLimits.DefaultMaxSpeechSeconds;

        /// <summary>합성 언어 코드입니다(Supertonic 3, 예: ko, en).</summary>
        public string Language { get; set; } = "ko";

        /// <summary>합성 음색 번호(0부터)입니다. Supertonic 3 voice.bin은 0~4가 F1~F5, 5~9가 M1~M5이고 기본 0은 F1입니다.</summary>
        public int Speaker { get; set; }

        /// <summary>
        /// 합성 난수 seed입니다. Supertonic은 무작위 잡음에서 합성을 시작하므로, 고정하면 같은 문장이 늘 같은 소리가 나고
        /// 문장 사이 음색 흔들림이 줄어듭니다. 음수면 매번 무작위입니다.
        /// </summary>
        public int Seed { get; set; } = DefaultSeed;

        /// <summary><see cref="Seed"/> 기본값입니다(다른 엔진 구현과 같은 값).</summary>
        public const int DefaultSeed = 42;

        /// <summary>합성 속도입니다(1이 보통).</summary>
        public float Speed { get; set; } = 1f;

        /// <summary>합성 단계 수입니다. 클수록 느리고 곱습니다.</summary>
        public int Steps { get; set; } = 5;
    }

    /// <summary>모델 팩 안 파일 위치('/' 구분)입니다. tools/voice-packs/model-ko.json과 같아야 합니다.</summary>
    public static class SherpaModelLayout
    {
        public const string SttEncoder = "stt/encoder-epoch-99-avg-1.int8.onnx";
        public const string SttDecoder = "stt/decoder-epoch-99-avg-1.int8.onnx";
        public const string SttJoiner = "stt/joiner-epoch-99-avg-1.int8.onnx";
        public const string SttTokens = "stt/tokens.txt";
        public const string Vad = "vad/silero_vad.onnx";
        public const string TtsDurationPredictor = "tts/duration_predictor.int8.onnx";
        public const string TtsTextEncoder = "tts/text_encoder.int8.onnx";
        public const string TtsVectorEstimator = "tts/vector_estimator.int8.onnx";
        public const string TtsVocoder = "tts/vocoder.int8.onnx";
        public const string TtsJson = "tts/tts.json";
        public const string TtsUnicodeIndexer = "tts/unicode_indexer.bin";
        public const string TtsVoiceStyle = "tts/voice.bin";
    }
}
