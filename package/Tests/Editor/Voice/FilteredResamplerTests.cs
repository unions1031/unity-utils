// 필터 있는 리샘플러 시험(길이, 나눠 넣기, 통과 대역 진폭 유지, 8 kHz 위 사인파 감쇠, 선형 보간과 비교)
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class FilteredResamplerTests
    {
        private const int To = 16000;

        private static float[] Tone(int rate, double frequency, double seconds, double amplitude = 0.5)
        {
            var samples = new float[(int)(rate * seconds)];
            for (var i = 0; i < samples.Length; i++)
                samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * frequency * i / rate));
            return samples;
        }

        private static List<float> Resample(int from, float[] input)
        {
            var output = new List<float>();
            new FilteredResampler(from, To).Process(input, input.Length, output);
            return output;
        }

        // 앞뒤 0.1초를 빼고 잰 진폭(RMS × √2)입니다. 접혀 내려온 소리도 진폭으로 잡힙니다.
        private static double Amplitude(List<float> samples)
        {
            var skip = To / 10;
            // 빈 출력이면 NaN이 되어 "작다" 비교를 통과하므로 길이부터 봅니다.
            Assert.That(samples.Count, Is.GreaterThan(To / 2), "출력이 너무 짧습니다.");
            double sum = 0;
            var n = 0;
            for (var i = skip; i < samples.Count - skip; i++, n++)
                sum += samples[i] * (double)samples[i];
            return Math.Sqrt(sum / n) * Math.Sqrt(2);
        }

        private static double Decibels(double amplitude, double reference = 0.5) => 20 * Math.Log10(amplitude / reference);

        [TestCase(48000)]
        [TestCase(44100)]
        public void OutputLengthFollowsTheRatio(int from)
        {
            // 필터가 뒤쪽 소리를 기다리는 만큼(창 반쪽, 약 1ms)만 늦게 나옵니다.
            var output = Resample(from, new float[from]);
            Assert.That(output.Count, Is.InRange(To - 20, To));
        }

        // 44.1 kHz는 출력 위상이 160개라 조각 경계마다 다른 위상에서 이어집니다.
        [TestCase(48000)]
        [TestCase(44100)]
        public void ChunkedInputMatchesOneShot(int from)
        {
            var random = new Random(7);
            var input = new float[from];
            for (var i = 0; i < input.Length; i++)
                input[i] = (float)(random.NextDouble() * 2 - 1);
            var whole = Resample(from, input);
            Assert.That(whole.Count, Is.GreaterThan(To / 2));

            var resampler = new FilteredResampler(from, To);
            var chunked = new List<float>();
            var sizes = new[] { 1, 7, 480, 1000, 3, 4800 };
            for (int offset = 0, k = 0; offset < input.Length; k++)
            {
                var count = Math.Min(sizes[k % sizes.Length], input.Length - offset);
                var chunk = new float[count];
                Array.Copy(input, offset, chunk, 0, count);
                resampler.Process(chunk, count, chunked);
                offset += count;
            }

            Assert.That(chunked.Count, Is.EqualTo(whole.Count));
            for (var i = 0; i < whole.Count; i++)
                Assert.That(chunked[i], Is.EqualTo(whole[i]).Within(1e-5f), "위치 " + i);
        }

        // 창 반쪽 × 계산 단위가 수학적으로 정수인데 부동소수점 곱이 1 ULP 작게 나오는 비율(4100 → 24000 등)에서도
        // 출력 하나가 아직 받지 않은 입력을 읽지 않습니다. 조각을 딱 맞는 크기의 배열로 넣어 범위를 넘으면 예외가 나게 합니다.
        [TestCase(8000, 16000)]
        [TestCase(11025, 16000)]
        [TestCase(22050, 16000)]
        [TestCase(24000, 16000)]
        [TestCase(30000, 16000)]
        [TestCase(32000, 16000)]
        [TestCase(96000, 16000)]
        [TestCase(4100, 24000)]
        [TestCase(6200, 24000)]
        [TestCase(4075, 48000)]
        [TestCase(4850, 48000)]
        [TestCase(7450, 48000)]
        public void EveryRateReadsOnlyReceivedInput(int from, int to)
        {
            var random = new Random(from);
            var input = new float[from];
            for (var i = 0; i < input.Length; i++)
                input[i] = (float)(random.NextDouble() * 2 - 1);
            var whole = new List<float>();
            Assert.DoesNotThrow(() => new FilteredResampler(from, to).Process(input, input.Length, whole));

            var resampler = new FilteredResampler(from, to);
            var chunked = new List<float>();
            var sizes = new[] { 1, 2, 3, 5, 15, 16, 30, 31, 97, 480 };
            for (int offset = 0, k = 0; offset < input.Length; k++)
            {
                var count = Math.Min(sizes[k % sizes.Length], input.Length - offset);
                var chunk = new float[count];
                Array.Copy(input, offset, chunk, 0, count);
                Assert.DoesNotThrow(() => resampler.Process(chunk, count, chunked), "입력 " + offset + "부터 " + count + "개");
                offset += count;
            }

            // 1초 입력이면 창 반쪽(영점 16개 ÷ 차단 주파수 = 256 / (15 × 작은 쪽 샘플레이트) 초)만큼 덜 나옵니다.
            var delay = (int)Math.Ceiling(256.0 * to / (15.0 * Math.Min(from, to)));
            Assert.That(whole.Count, Is.InRange(to - delay - 1, to));
            Assert.That(chunked.Count, Is.EqualTo(whole.Count));
            for (var i = 0; i < whole.Count; i++)
                Assert.That(chunked[i], Is.EqualTo(whole[i]).Within(1e-5f), "위치 " + i);
        }

        // 듣는 동안 프레임마다 부르므로, 조각 끝부분을 남길 때 새 배열을 만들지 않습니다.
        [TestCase(48000)]
        [TestCase(44100)]
        public void ProcessDoesNotAllocateAfterWarmUp(int from)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var probe = new float[256];
            // 할당 계수가 동작하지 않는 런타임에서는 잴 수 없으므로 건너뜁니다.
            Assume.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.GreaterThan(0), "할당 계수를 쓸 수 없습니다. " + probe.Length);

            var resampler = new FilteredResampler(from, To);
            var input = Tone(from, 1000, 0.1);
            var output = new List<float>(To);
            var sizes = new[] { 800, 1, 7, 3000, 160 };
            foreach (var size in sizes)
                resampler.Process(input, size, output);
            output.Clear();

            before = GC.GetAllocatedBytesForCurrentThread();
            for (var k = 0; k < 50; k++)
            {
                resampler.Process(input, sizes[k % sizes.Length], output);
                if (output.Count > To / 2)
                    output.Clear();
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void ResetStartsOver()
        {
            var input = Tone(48000, 1000, 0.2);
            var resampler = new FilteredResampler(48000, To);
            var first = new List<float>();
            resampler.Process(input, input.Length, first);
            Assert.That(first.Count, Is.GreaterThan(0));
            resampler.Reset();
            var second = new List<float>();
            resampler.Process(input, input.Length, second);
            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void CountLimitsTheInput()
        {
            var input = Tone(48000, 1000, 0.1);
            var padded = new float[input.Length + 100];
            Array.Copy(input, padded, input.Length);
            for (var i = input.Length; i < padded.Length; i++)
                padded[i] = 1;
            var output = new List<float>();
            new FilteredResampler(48000, To).Process(padded, input.Length, output);
            Assert.That(output.Count, Is.GreaterThan(0));
            Assert.That(output, Is.EqualTo(Resample(48000, input)));
        }

        [TestCase(48000, 300)]
        [TestCase(48000, 1000)]
        [TestCase(48000, 3000)]
        [TestCase(48000, 6000)]
        [TestCase(44100, 300)]
        [TestCase(44100, 3000)]
        [TestCase(44100, 6000)]
        public void SpeechBandKeepsAmplitude(int from, double frequency)
        {
            var amplitude = Amplitude(Resample(from, Tone(from, frequency, 1)));
            Assert.That(amplitude, Is.EqualTo(0.5).Within(0.01), frequency + " Hz: " + Decibels(amplitude).ToString("0.00") + " dB");
        }

        [TestCase(48000, 8500, -40)]
        [TestCase(48000, 9000, -50)]
        [TestCase(48000, 10000, -50)]
        [TestCase(48000, 12000, -50)]
        [TestCase(48000, 15000, -50)]
        [TestCase(48000, 20000, -50)]
        [TestCase(44100, 9000, -50)]
        [TestCase(44100, 12000, -50)]
        [TestCase(44100, 20000, -50)]
        public void ToneAboveEightKilohertzIsAttenuated(int from, double frequency, double limitDb)
        {
            // 16 kHz로 줄이면 8 kHz 위는 아래로 접혀 말소리 대역에 섞이므로 미리 깎아야 합니다.
            var db = Decibels(Amplitude(Resample(from, Tone(from, frequency, 1))));
            Assert.That(db, Is.LessThan(limitDb), frequency + " Hz: " + db.ToString("0.0") + " dB");
        }

        [Test]
        public void LinearInterpolationLetsHighTonesFoldDown()
        {
            // 비교. 필터 없는 선형 보간(48 kHz → 16 kHz는 세 표본마다 하나 고르기)은 10 kHz를 거의 그대로 6 kHz로 접습니다.
            var input = Tone(48000, 10000, 1);
            var linear = new List<float>();
            new LinearResampler(48000, To).Process(input, input.Length, linear);
            Assert.That(Decibels(Amplitude(linear)), Is.GreaterThan(-6));
            Assert.That(Decibels(Amplitude(Resample(48000, input))), Is.LessThan(-50));
        }

        [Test]
        public void RejectsInvalidRates()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FilteredResampler(0, To));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FilteredResampler(48000, -1));
        }
    }
}
