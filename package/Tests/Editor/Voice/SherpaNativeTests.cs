// sherpa-onnx 네이티브 래퍼 시험입니다. 구조체 배치는 늘, 실제 STT·VAD·TTS는 라이브러리와 모델 팩이 있을 때만 돕니다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NUnit.Framework;
using UnityUtils.Voice;
using UnityUtils.Voice.Native;

namespace UnityUtils.Tests.Voice
{
    // c-api.h v2.0.3을 clang으로 컴파일해 얻은 64비트 크기·위치와 C# 구조체를 맞춥니다.
    public sealed class SherpaLayoutTests
    {
        [Test]
        public void StructLayoutsMatchCHeader()
        {
            if (IntPtr.Size != 8)
                Assert.Ignore("64비트 기준 값입니다.");
            Assert.That(Marshal.SizeOf<SherpaNative.OnlineRecognizerConfig>(), Is.EqualTo(272));
            Assert.That(Marshal.SizeOf<SherpaNative.OnlineModelConfig>(), Is.EqualTo(136));
            Assert.That(Marshal.SizeOf<SherpaNative.VadModelConfig>(), Is.EqualTo(88));
            Assert.That(Marshal.SizeOf<SherpaNative.TtsConfig>(), Is.EqualTo(456));
            Assert.That(Marshal.SizeOf<SherpaNative.TtsModelConfig>(), Is.EqualTo(424));
            Assert.That(Marshal.SizeOf<SherpaNative.GenerationConfig>(), Is.EqualTo(104));
            Assert.That(Marshal.SizeOf<SherpaNative.GeneratedAudio>(), Is.EqualTo(16));
            Assert.That(Marshal.OffsetOf<SherpaNative.OnlineRecognizerConfig>("EnableEndpoint").ToInt32(), Is.EqualTo(156));
            Assert.That(Marshal.OffsetOf<SherpaNative.OnlineRecognizerConfig>("Hr").ToInt32(), Is.EqualTo(248));
            Assert.That(Marshal.OffsetOf<SherpaNative.OnlineModelConfig>("ToneCtcModel").ToInt32(), Is.EqualTo(128));
            Assert.That(Marshal.OffsetOf<SherpaNative.VadModelConfig>("TenVad").ToInt32(), Is.EqualTo(56));
            Assert.That(Marshal.OffsetOf<SherpaNative.TtsModelConfig>("Supertonic").ToInt32(), Is.EqualTo(368));
            Assert.That(Marshal.OffsetOf<SherpaNative.GenerationConfig>("NumSteps").ToInt32(), Is.EqualTo(40));
            Assert.That(Marshal.OffsetOf<SherpaNative.GenerationConfig>("Extra").ToInt32(), Is.EqualTo(48));
        }

        [Test]
        public void Utf8StringsRoundTripKorean()
        {
            using var strings = new Utf8Strings();
            var pointer = strings.Add("/경로/모델.onnx");
            Assert.That(Utf8Strings.Read(pointer), Is.EqualTo("/경로/모델.onnx"));
            Assert.That(strings.Add(null), Is.EqualTo(IntPtr.Zero));
            Assert.That(Utf8Strings.Read(IntPtr.Zero), Is.Null);
        }
    }

    // 합성 extra JSON 조립. 모델 없이 늘 돕니다.
    public sealed class SherpaSynthesizerExtraTests
    {
        [Test]
        public void DefaultSeedIsFixed()
        {
            Assert.That(new SherpaVoiceOptions().Seed, Is.EqualTo(42));
            Assert.That(SherpaSynthesizer.ExtraJson(new SherpaVoiceOptions()), Is.EqualTo("{\"lang\":\"ko\",\"seed\":42}"));
        }

        [Test]
        public void NegativeSeedLeavesSeedOut()
        {
            Assert.That(SherpaSynthesizer.ExtraJson(new SherpaVoiceOptions { Seed = -1 }), Is.EqualTo("{\"lang\":\"ko\"}"));
        }

        [Test]
        public void ZeroSeedIsKept()
        {
            Assert.That(SherpaSynthesizer.ExtraJson(new SherpaVoiceOptions { Seed = 0 }), Is.EqualTo("{\"lang\":\"ko\",\"seed\":0}"));
        }
    }

    /// <summary>
    /// 환경 변수 UNITY_UTILS_VOICE_MODELS(모델 팩 루트)가 있어야 돕니다. dotnet에서는 UNITY_UTILS_VOICE_NATIVE(네이티브 라이브러리 폴더)도 필요합니다.
    /// Unity에서는 프로젝트에 설치된 플러그인을 씁니다.
    /// </summary>
    [Category("Native")]
    public sealed class SherpaNativeTests
    {
        private const string Sentence = "주민등록증을 보여 주시겠어요?";
        private static VoiceEngines _engines;
        private static float[] _speech;
        private static int _speechRate;

        private static SherpaVoiceOptions Options(bool useVad = true) => new SherpaVoiceOptions
        {
            ModelRoot = Environment.GetEnvironmentVariable("UNITY_UTILS_VOICE_MODELS"),
            UseVad = useVad,
            Check = PackCheck.Size,
        };

        [OneTimeSetUp]
        public void LoadEngines()
        {
            if (string.IsNullOrEmpty(Options().ModelRoot))
                Assert.Ignore("UNITY_UTILS_VOICE_MODELS가 없어 건너뜁니다.");
            NativeTestLibrary.Use();
            try
            {
                Assert.That(SherpaVoice.NativeVersion, Is.EqualTo("2.0.3"));
            }
            catch (DllNotFoundException)
            {
                Assert.Ignore("sherpa-onnx 네이티브 라이브러리가 없어 건너뜁니다.");
            }

            var options = Options();
            options.Check = PackCheck.Full;
            var watch = Stopwatch.StartNew();
            _engines = SherpaVoice.Load(options);
            TestContext.Progress.WriteLine("불러오기(전체 확인 포함) " + watch.ElapsedMilliseconds + "ms, ORT " + SherpaVoice.OnnxRuntimeVersion);

            watch.Restart();
            _speech = _engines.Synthesizer.Synthesize(Sentence);
            _speechRate = _engines.Synthesizer.SampleRate;
            TestContext.Progress.WriteLine("합성 " + watch.ElapsedMilliseconds + "ms, " + _speech.Length / (double)_speechRate + "s");
        }

        [OneTimeTearDown]
        public void DisposeEngines()
        {
            _engines?.Dispose();
            _engines = null;
        }

        private static string Recognize(ISpeechRecognizerEngine recognizer, float[] samples, int rate, float silenceSeconds, out bool endpoint)
        {
            recognizer.Begin();
            var chunk = rate / 10;
            var all = samples.Concat(new float[(int)(rate * silenceSeconds)]).ToArray();
            endpoint = false;
            for (var offset = 0; offset < all.Length && !endpoint; offset += chunk)
            {
                var piece = all.Skip(offset).Take(chunk).ToArray();
                recognizer.Accept(piece, piece.Length, rate);
                endpoint = recognizer.IsEndpoint;
            }

            return recognizer.Finish();
        }

        [Test]
        public void OutOfRangeSpeakerIsRejectedBeforeSynthesis()
        {
            var options = Options();
            options.Speaker = 100000;
            var error = Assert.Throws<VoiceException>(() => SherpaSynthesizer.Create(options));
            Assert.That(error.Message, Does.Contain("음색"));
        }

        [Test]
        public void SynthesizesKoreanAudio()
        {
            Assert.That(_speechRate, Is.EqualTo(44100));
            Assert.That(_speech.Length / (double)_speechRate, Is.InRange(1.0, 6.0));
            Assert.That(_speech.Max(Math.Abs), Is.GreaterThan(0.05f));
        }

        [Test]
        public void SameSentenceSynthesizesIdenticalSamplesWithDefaultSeed()
        {
            // 기본 고정 seed라 같은 문장을 다시 합성해도 샘플이 똑같습니다(문장마다 음색이 흔들리지 않음).
            var again = _engines.Synthesizer.Synthesize(Sentence);
            Assert.That(again.Length, Is.EqualTo(_speech.Length));
            Assert.That(again.SequenceEqual(_speech), Is.True);
        }

        [Test]
        public void RecognizesSynthesizedSpeechAndVadEndsAfterSilence()
        {
            var text = Recognize(_engines.Recognizer, _speech, _speechRate, 3f, out var endpoint);
            TestContext.Progress.WriteLine("인식: " + text);
            Assert.That(text, Does.Contain("주민등록증"));
            Assert.That(endpoint, Is.True, "말 뒤 무음에서 VAD 끝점");

            // 같은 인식기를 다시 써도 이전 발화가 남지 않습니다.
            var again = Recognize(_engines.Recognizer, _speech, _speechRate, 0f, out _);
            Assert.That(again, Does.Contain("주민등록증"));
            Assert.That(again.Length, Is.LessThan(text.Length + 3));
        }

        [Test]
        public void SilenceAloneDoesNotEndListening()
        {
            var text = Recognize(_engines.Recognizer, new float[0], 48000, 3f, out var endpoint);
            Assert.That(endpoint, Is.False);
            Assert.That(text, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NoSpeechLimitEndsSilentListening(bool useVad)
        {
            var options = Options(useVad);
            options.NoSpeechSeconds = 2f;
            using var recognizer = SherpaRecognizer.Create(options);
            var ended = EndpointSeconds(recognizer, new float[0], 16000, 5f, out var text);
            Assert.That(ended, Is.InRange(2.0, 3.0), "말이 없으면 무발화 상한에 끝납니다.");
            Assert.That(text, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MaxSpeechCountsFromSpeechStart(bool useVad)
        {
            // 5초 기다린 뒤 말하면 듣기 시작부터가 아니라 말 시작부터 최대 발화 시간을 잽니다.
            var options = Options(useVad);
            options.MaxSpeechSeconds = 1f;
            using var recognizer = SherpaRecognizer.Create(options);
            var wait = new float[_speechRate * 5];
            var ended = EndpointSeconds(recognizer, wait.Concat(_speech).ToArray(), _speechRate, 3f, out _);
            var speechSeconds = _speech.Length / (double)_speechRate;
            Assert.That(ended, Is.GreaterThan(5.5), "기다리는 동안에는 끝나지 않습니다.");
            Assert.That(ended, Is.LessThan(5.0 + speechSeconds), "말이 끝나기 전에 최대 발화 시간으로 끝납니다.");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OneSecondPauseMidSpeechDoesNotEndListening(bool useVad)
        {
            // 말하다 1초 쉬고 이어 말해도 한 번의 듣기로 이어지고, 다 말한 뒤 말끝 무음(기본 2초)에 끝납니다.
            // 합성 문장은 앞뒤에 0.4~0.5초 무음이 있어 잘라 낸 뒤 정확히 1초를 쉽니다.
            var first = Array.FindIndex(_speech, x => Math.Abs(x) > 0.002f);
            var last = Array.FindLastIndex(_speech, x => Math.Abs(x) > 0.002f);
            var voiced = _speech.Skip(first).Take(last - first + 1).ToArray();
            var twice = voiced.Concat(new float[_speechRate]).Concat(voiced).ToArray();
            using var recognizer = SherpaRecognizer.Create(Options(useVad));
            var ended = EndpointSeconds(recognizer, twice, _speechRate, 3f, out var text);
            TestContext.Progress.WriteLine("1초 쉼(VAD " + useVad + ") 인식: " + text + ", 끝 " + ended + "s");
            Assert.That(ended, Is.GreaterThanOrEqualTo(twice.Length / (double)_speechRate), "두 번째 말이 끝나기 전에 끝나면 안 됩니다.");
            // 합성 소리는 실행마다 조금 달라 첫 글자가 흔들리므로 "등록증"이 두 번 나오는지만 봅니다.
            Assert.That(text.Split(new[] { "등록증" }, StringSplitOptions.None).Length - 1, Is.EqualTo(2), text);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void InvalidLimitsFallBackToDefaults(bool useVad)
        {
            // 0 이하·NaN 시간 값은 기본값(무발화 30초)으로 되돌려, 듣자마자 끝나거나 엔진이 이상한 값을 받지 않습니다.
            var options = Options(useVad);
            options.NoSpeechSeconds = 0f;
            options.EndSilenceSeconds = float.NaN;
            options.MaxSpeechSeconds = -1f;
            using var recognizer = SherpaRecognizer.Create(options);
            Assert.That(EndpointSeconds(recognizer, new float[0], 16000, 3f, out _), Is.EqualTo(-1.0));
            Assert.That(Recognize(recognizer, _speech, _speechRate, 3f, out var endpoint), Does.Contain("주민등록증"));
            Assert.That(endpoint, Is.True, "말끝 무음은 기본 2초로 끝납니다.");
        }

        // 0.1초 조각으로 넣다가 끝점이 오면 그때까지 넣은 길이(초)를 돌려줍니다. 끝점이 없으면 -1입니다.
        private static double EndpointSeconds(ISpeechRecognizerEngine recognizer, float[] samples, int rate, float silenceSeconds, out string text)
        {
            recognizer.Begin();
            var chunk = rate / 10;
            var all = samples.Concat(new float[(int)(rate * silenceSeconds)]).ToArray();
            var ended = -1.0;
            for (var offset = 0; offset < all.Length; offset += chunk)
            {
                var piece = all.Skip(offset).Take(chunk).ToArray();
                recognizer.Accept(piece, piece.Length, rate);
                if (!recognizer.IsEndpoint)
                    continue;
                ended = (offset + piece.Length) / (double)rate;
                break;
            }

            text = recognizer.Finish();
            return ended;
        }

        [Test]
        public void RecognizerEndpointRuleWorksWithoutVad()
        {
            using var recognizer = SherpaRecognizer.Create(Options(useVad: false));
            var text = Recognize(recognizer, _speech, _speechRate, 3f, out var endpoint);
            Assert.That(text, Does.Contain("주민등록증"));
            Assert.That(endpoint, Is.True);
        }

        [Test]
        public void SessionRunsPushToTalkAndSpeakWithRealEngines()
        {
            var input = new ScriptedInput(_speech, _speechRate);
            var output = new CollectingOutput();
            using var session = new VoiceSession(ct => SherpaVoice.Load(Options(), ct), input, output);
            var log = new List<string>();
            session.PartialTranscript += t => log.Add("partial");
            session.FinalTranscript += t => log.Add("final:" + t);
            session.Error += e => log.Add("error:" + e);
            session.PlaybackFinished += () => log.Add("played");

            var init = session.InitializeVoice();
            Pump(session, () => init.IsCompleted, log);
            Assert.That(session.State, Is.EqualTo(VoiceState.Ready), string.Join(",", log));

            session.BeginListening();
            Pump(session, () => session.State == VoiceState.Ready, log);
            Assert.That(log.Count(x => x == "partial"), Is.GreaterThan(0));
            Assert.That(log.Last(), Does.StartWith("final:").And.Contain("주민등록증"));

            session.Speak("안녕하세요. 반갑습니다.");
            Pump(session, () => output.Chunks == 2, log);
            output.Playing = false;
            Pump(session, () => session.State == VoiceState.Ready, log);
            Assert.That(log.Last(), Is.EqualTo("played"));
        }

        private static void Pump(VoiceSession session, Func<bool> until, List<string> log)
        {
            var watch = Stopwatch.StartNew();
            while (!until())
            {
                Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(60)), string.Join(",", log));
                session.Update();
                Thread.Sleep(5);
            }
        }

        // 합성한 문장과 3초 무음을 실시간보다 빠르게 마이크처럼 내줍니다.
        private sealed class ScriptedInput : IAudioInput
        {
            private readonly float[] _samples;
            private int _offset;
            private bool _started;

            public ScriptedInput(float[] speech, int rate)
            {
                _samples = speech.Concat(new float[rate * 3]).ToArray();
                SampleRate = rate;
            }

            public int SampleRate { get; }

            public bool TryStart(out VoiceError error)
            {
                error = null;
                _started = true;
                _offset = 0;
                return true;
            }

            public void Stop() => _started = false;

            public int Read(float[] buffer)
            {
                if (!_started || _offset >= _samples.Length)
                    return 0;
                var count = Math.Min(Math.Min(buffer.Length, SampleRate / 10), _samples.Length - _offset);
                Array.Copy(_samples, _offset, buffer, 0, count);
                _offset += count;
                return count;
            }
        }

        private sealed class CollectingOutput : IAudioOutput
        {
            public int Chunks;
            public bool Playing;

            public bool IsPlaying => Playing;

            public void Enqueue(float[] samples, int sampleRate)
            {
                Chunks++;
                Playing = true;
            }

            public void Stop() => Playing = false;

            public void Update()
            {
            }
        }
    }
}
