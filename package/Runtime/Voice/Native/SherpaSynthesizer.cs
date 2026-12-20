// sherpa-onnx Supertonic 3 음성 합성 엔진입니다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json;

namespace UnityUtils.Voice.Native
{
    /// <summary>Supertonic 3 합성 엔진입니다. 콜백 없이 문장 하나씩 합성합니다(IL2CPP에서 네이티브 콜백을 피함).</summary>
    public sealed class SherpaSynthesizer : ISpeechSynthesizerEngine
    {
        private readonly IntPtr _tts;
        private readonly SherpaVoiceOptions _options;

        private SherpaSynthesizer(IntPtr tts, SherpaVoiceOptions options)
        {
            _tts = tts;
            _options = options;
            SampleRate = SherpaNative.OfflineTtsSampleRate(tts);
        }

        /// <inheritdoc />
        public int SampleRate { get; }

        /// <summary>모델 팩 루트의 파일로 합성기를 만듭니다.</summary>
        public static SherpaSynthesizer Create(SherpaVoiceOptions options)
        {
            // 네이티브가 범위 밖 값을 어떻게 다루는지 알 수 없어(죽을 수 있음) 넘기기 전에 막습니다.
            if (!IsLanguageCode(options.Language))
                throw new VoiceException(VoiceErrorCode.Internal, "합성 언어 코드가 올바르지 않습니다(예: ko, en).");
            if (options.Speaker < 0)
                throw new VoiceException(VoiceErrorCode.Internal, "합성 음색 번호는 0 이상이어야 합니다.");
            var root = options.ModelRoot;
            using var strings = new Utf8Strings();
            var config = new SherpaNative.TtsConfig();
            config.Model.NumThreads = options.NumThreads;
            config.Model.Provider = strings.Add("cpu");
            config.Model.Supertonic.DurationPredictor = strings.Add(Path.Combine(root, SherpaModelLayout.TtsDurationPredictor));
            config.Model.Supertonic.TextEncoder = strings.Add(Path.Combine(root, SherpaModelLayout.TtsTextEncoder));
            config.Model.Supertonic.VectorEstimator = strings.Add(Path.Combine(root, SherpaModelLayout.TtsVectorEstimator));
            config.Model.Supertonic.Vocoder = strings.Add(Path.Combine(root, SherpaModelLayout.TtsVocoder));
            config.Model.Supertonic.TtsJson = strings.Add(Path.Combine(root, SherpaModelLayout.TtsJson));
            config.Model.Supertonic.UnicodeIndexer = strings.Add(Path.Combine(root, SherpaModelLayout.TtsUnicodeIndexer));
            config.Model.Supertonic.VoiceStyle = strings.Add(Path.Combine(root, SherpaModelLayout.TtsVoiceStyle));
            config.MaxNumSentences = 1;
            config.SilenceScale = 0.2f;

            var tts = SherpaNative.CreateOfflineTts(ref config);
            if (tts == IntPtr.Zero)
                throw new VoiceException(VoiceErrorCode.Internal, "음성 합성기를 만들지 못했습니다.");
            try
            {
                // 음색이 하나인 모델은 0을 돌려줄 수 있어 적어도 하나로 봅니다.
                var speakers = Math.Max(SherpaNative.OfflineTtsNumSpeakers(tts), 1);
                if (options.Speaker >= speakers)
                    throw new VoiceException(VoiceErrorCode.Internal,
                        "합성 음색 번호가 범위를 벗어났습니다(이 모델은 0~" + (speakers - 1) + ").");
                return new SherpaSynthesizer(tts, options);
            }
            catch
            {
                SherpaNative.DestroyOfflineTts(tts);
                throw;
            }
        }

        /// <summary>언어 코드 모양(영문자 2~3자, 뒤에 "-"와 영문자·숫자 2~4자가 한 번 붙을 수 있음)이면 참입니다.</summary>
        public static bool IsLanguageCode(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            var dash = value.IndexOf('-');
            var language = dash < 0 ? value : value.Substring(0, dash);
            if (language.Length < 2 || language.Length > 3 || !All(language, false))
                return false;
            if (dash < 0)
                return true;
            var region = value.Substring(dash + 1);
            return region.Length >= 2 && region.Length <= 4 && All(region, true);
        }

        private static bool All(string text, bool digits)
        {
            foreach (var c in text)
            {
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || digits && c >= '0' && c <= '9'))
                    return false;
            }
            return true;
        }

        /// <inheritdoc />
        public float[] Synthesize(string text)
        {
            using var strings = new Utf8Strings();
            var config = new SherpaNative.GenerationConfig
            {
                SilenceScale = 0.2f,
                Speed = _options.Speed,
                Sid = _options.Speaker,
                NumSteps = _options.Steps,
                // Supertonic 3는 언어를 extra의 lang, 난수 seed를 seed로 받습니다(기본 en, seed가 없으면 매번 무작위).
                Extra = strings.Add(ExtraJson(_options)),
            };

            var audio = SherpaNative.OfflineTtsGenerateWithConfig(_tts, strings.Add(text), ref config, IntPtr.Zero, IntPtr.Zero);
            if (audio == IntPtr.Zero)
                throw new InvalidOperationException("음성 합성에 실패했습니다.");
            try
            {
                var generated = Marshal.PtrToStructure<SherpaNative.GeneratedAudio>(audio);
                var samples = new float[Math.Max(0, generated.Count)];
                if (samples.Length > 0)
                    Marshal.Copy(generated.Samples, samples, 0, samples.Length);
                return samples;
            }
            finally
            {
                SherpaNative.DestroyOfflineTtsGeneratedAudio(audio);
            }
        }

        /// <summary>GenerationConfig.extra에 넣을 JSON입니다. Seed가 음수면 seed 키를 넣지 않습니다(매번 무작위).</summary>
        internal static string ExtraJson(SherpaVoiceOptions options)
        {
            var extra = new Dictionary<string, object> { ["lang"] = options.Language };
            if (options.Seed >= 0)
                extra["seed"] = options.Seed;
            return JsonConvert.SerializeObject(extra);
        }

        /// <inheritdoc />
        public void Dispose() => SherpaNative.DestroyOfflineTts(_tts);
    }
}
