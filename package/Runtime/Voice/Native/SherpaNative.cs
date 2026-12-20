// sherpa-onnx v2.0.3 C API(c-api.h) 중 이 패키지가 쓰는 함수와 구조체의 P/Invoke 선언입니다.
using System;
using System.Runtime.InteropServices;

namespace UnityUtils.Voice.Native
{
    // 구조체의 문자열 필드는 IntPtr(널 종료 UTF-8)로 둡니다. Windows 한글 경로와 IL2CPP 마샬링을 함께 맞추려는 것입니다.
    // 네이티브 콜백은 쓰지 않습니다(IL2CPP 제약). 필드 순서는 c-api.h v2.0.3과 같아야 합니다(SherpaNativeTests가 크기를 확인).
    internal static class SherpaNative
    {
        public const string Library = "sherpa-onnx-c-api";

        /// <summary>이 래퍼가 구조체 배치를 맞춘 sherpa-onnx 버전입니다.</summary>
        public const string ExpectedVersion = "2.0.3";

        /// <summary>sherpa-onnx 2.0.3 공식 배포물에 든 ONNX Runtime 버전입니다.</summary>
        public const string ExpectedOnnxRuntimeVersion = "1.28.2";

        [StructLayout(LayoutKind.Sequential)]
        public struct OnlineTransducerModelConfig
        {
            public IntPtr Encoder;
            public IntPtr Decoder;
            public IntPtr Joiner;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OnlineParaformerModelConfig
        {
            public IntPtr Encoder;
            public IntPtr Decoder;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OnlineModelConfig
        {
            public OnlineTransducerModelConfig Transducer;
            public OnlineParaformerModelConfig Paraformer;
            public IntPtr Zipformer2CtcModel;
            public IntPtr Tokens;
            public int NumThreads;
            public IntPtr Provider;
            public int Debug;
            public IntPtr ModelType;
            public IntPtr ModelingUnit;
            public IntPtr BpeVocab;
            public IntPtr TokensBuf;
            public int TokensBufSize;
            public IntPtr NemoCtcModel;
            public IntPtr ToneCtcModel;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct FeatureConfig
        {
            public int SampleRate;
            public int FeatureDim;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CtcFstDecoderConfig
        {
            public IntPtr Graph;
            public int MaxActive;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HomophoneReplacerConfig
        {
            public IntPtr DictDir;
            public IntPtr Lexicon;
            public IntPtr RuleFsts;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OnlineRecognizerConfig
        {
            public FeatureConfig FeatConfig;
            public OnlineModelConfig ModelConfig;
            public IntPtr DecodingMethod;
            public int MaxActivePaths;
            public int EnableEndpoint;
            public float Rule1MinTrailingSilence;
            public float Rule2MinTrailingSilence;
            public float Rule3MinUtteranceLength;
            public IntPtr HotwordsFile;
            public float HotwordsScore;
            public CtcFstDecoderConfig CtcFstDecoderConfig;
            public IntPtr RuleFsts;
            public IntPtr RuleFars;
            public float BlankPenalty;
            public IntPtr HotwordsBuf;
            public int HotwordsBufSize;
            public HomophoneReplacerConfig Hr;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SileroVadModelConfig
        {
            public IntPtr Model;
            public float Threshold;
            public float MinSilenceDuration;
            public float MinSpeechDuration;
            public int WindowSize;
            public float MaxSpeechDuration;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct VadModelConfig
        {
            public SileroVadModelConfig SileroVad;
            public int SampleRate;
            public int NumThreads;
            public IntPtr Provider;
            public int Debug;
            public SileroVadModelConfig TenVad; // TEN VAD 설정도 같은 배치입니다.
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsVitsModelConfig
        {
            public IntPtr Model;
            public IntPtr Lexicon;
            public IntPtr Tokens;
            public IntPtr DataDir;
            public float NoiseScale;
            public float NoiseScaleW;
            public float LengthScale;
            public IntPtr DictDir;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsMatchaModelConfig
        {
            public IntPtr AcousticModel;
            public IntPtr Vocoder;
            public IntPtr Lexicon;
            public IntPtr Tokens;
            public IntPtr DataDir;
            public float NoiseScale;
            public float LengthScale;
            public IntPtr DictDir;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsKokoroModelConfig
        {
            public IntPtr Model;
            public IntPtr Voices;
            public IntPtr Tokens;
            public IntPtr DataDir;
            public float LengthScale;
            public IntPtr DictDir;
            public IntPtr Lexicon;
            public IntPtr Lang;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsKittenModelConfig
        {
            public IntPtr Model;
            public IntPtr Voices;
            public IntPtr Tokens;
            public IntPtr DataDir;
            public float LengthScale;
            public IntPtr Lexicon;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsZipvoiceModelConfig
        {
            public IntPtr Tokens;
            public IntPtr Encoder;
            public IntPtr Decoder;
            public IntPtr Vocoder;
            public IntPtr DataDir;
            public IntPtr Lexicon;
            public float FeatScale;
            public float TShift;
            public float TargetRms;
            public float GuidanceScale;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsPocketModelConfig
        {
            public IntPtr LmFlow;
            public IntPtr LmMain;
            public IntPtr Encoder;
            public IntPtr Decoder;
            public IntPtr TextConditioner;
            public IntPtr VocabJson;
            public IntPtr TokenScoresJson;
            public int VoiceEmbeddingCacheCapacity;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsSupertonicModelConfig
        {
            public IntPtr DurationPredictor;
            public IntPtr TextEncoder;
            public IntPtr VectorEstimator;
            public IntPtr Vocoder;
            public IntPtr TtsJson;
            public IntPtr UnicodeIndexer;
            public IntPtr VoiceStyle;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsModelConfig
        {
            public TtsVitsModelConfig Vits;
            public int NumThreads;
            public int Debug;
            public IntPtr Provider;
            public TtsMatchaModelConfig Matcha;
            public TtsKokoroModelConfig Kokoro;
            public TtsKittenModelConfig Kitten;
            public TtsZipvoiceModelConfig Zipvoice;
            public TtsPocketModelConfig Pocket;
            public TtsSupertonicModelConfig Supertonic;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TtsConfig
        {
            public TtsModelConfig Model;
            public IntPtr RuleFsts;
            public int MaxNumSentences;
            public IntPtr RuleFars;
            public float SilenceScale;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GeneratedAudio
        {
            public IntPtr Samples;
            public int Count;
            public int SampleRate;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GenerationConfig
        {
            public float SilenceScale;
            public float Speed;
            public int Sid;
            public IntPtr ReferenceAudio;
            public int ReferenceAudioLen;
            public int ReferenceSampleRate;
            public IntPtr ReferenceText;
            public int NumSteps;
            public IntPtr Extra;
            public IntPtr PhonemeCodepoints;
            public IntPtr PhonemeCodepointsLens;
            public int PhonemeCodepointsNumSentences;
            public IntPtr Tokens;
            public IntPtr TokensLens;
            public int TokensNumSentences;
        }

        [DllImport(Library, EntryPoint = "SherpaOnnxGetVersionStr")]
        public static extern IntPtr GetVersion();

        [DllImport(Library, EntryPoint = "SherpaOnnxGetOnnxruntimeVersionStr")]
        public static extern IntPtr GetOnnxruntimeVersion();

        [DllImport(Library, EntryPoint = "SherpaOnnxCreateOnlineRecognizer")]
        public static extern IntPtr CreateOnlineRecognizer(ref OnlineRecognizerConfig config);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyOnlineRecognizer")]
        public static extern void DestroyOnlineRecognizer(IntPtr recognizer);

        [DllImport(Library, EntryPoint = "SherpaOnnxCreateOnlineStream")]
        public static extern IntPtr CreateOnlineStream(IntPtr recognizer);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyOnlineStream")]
        public static extern void DestroyOnlineStream(IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxOnlineStreamAcceptWaveform")]
        public static extern void OnlineStreamAcceptWaveform(IntPtr stream, int sampleRate, float[] samples, int count);

        [DllImport(Library, EntryPoint = "SherpaOnnxIsOnlineStreamReady")]
        public static extern int IsOnlineStreamReady(IntPtr recognizer, IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxDecodeOnlineStream")]
        public static extern void DecodeOnlineStream(IntPtr recognizer, IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxGetOnlineStreamResult")]
        public static extern IntPtr GetOnlineStreamResult(IntPtr recognizer, IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyOnlineRecognizerResult")]
        public static extern void DestroyOnlineRecognizerResult(IntPtr result);

        [DllImport(Library, EntryPoint = "SherpaOnnxOnlineStreamInputFinished")]
        public static extern void OnlineStreamInputFinished(IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxOnlineStreamIsEndpoint")]
        public static extern int OnlineStreamIsEndpoint(IntPtr recognizer, IntPtr stream);

        [DllImport(Library, EntryPoint = "SherpaOnnxCreateVoiceActivityDetector")]
        public static extern IntPtr CreateVoiceActivityDetector(ref VadModelConfig config, float bufferSizeInSeconds);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyVoiceActivityDetector")]
        public static extern void DestroyVoiceActivityDetector(IntPtr vad);

        [DllImport(Library, EntryPoint = "SherpaOnnxVoiceActivityDetectorAcceptWaveform")]
        public static extern void VoiceActivityDetectorAcceptWaveform(IntPtr vad, float[] samples, int count);

        [DllImport(Library, EntryPoint = "SherpaOnnxVoiceActivityDetectorDetected")]
        public static extern int VoiceActivityDetectorDetected(IntPtr vad);

        [DllImport(Library, EntryPoint = "SherpaOnnxVoiceActivityDetectorClear")]
        public static extern void VoiceActivityDetectorClear(IntPtr vad);

        [DllImport(Library, EntryPoint = "SherpaOnnxVoiceActivityDetectorReset")]
        public static extern void VoiceActivityDetectorReset(IntPtr vad);

        [DllImport(Library, EntryPoint = "SherpaOnnxCreateOfflineTts")]
        public static extern IntPtr CreateOfflineTts(ref TtsConfig config);

        [DllImport(Library, EntryPoint = "SherpaOnnxOfflineTtsNumSpeakers")]
        public static extern int OfflineTtsNumSpeakers(IntPtr tts);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyOfflineTts")]
        public static extern void DestroyOfflineTts(IntPtr tts);

        [DllImport(Library, EntryPoint = "SherpaOnnxOfflineTtsSampleRate")]
        public static extern int OfflineTtsSampleRate(IntPtr tts);

        [DllImport(Library, EntryPoint = "SherpaOnnxOfflineTtsGenerateWithConfig")]
        public static extern IntPtr OfflineTtsGenerateWithConfig(IntPtr tts, IntPtr text, ref GenerationConfig config, IntPtr callback, IntPtr arg);

        [DllImport(Library, EntryPoint = "SherpaOnnxDestroyOfflineTtsGeneratedAudio")]
        public static extern void DestroyOfflineTtsGeneratedAudio(IntPtr audio);
    }
}
