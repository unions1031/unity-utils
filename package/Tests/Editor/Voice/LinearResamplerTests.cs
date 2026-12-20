// 끝점 감지용 선형 리샘플러 시험입니다.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class LinearResamplerTests
    {
        private static float[] Ramp(int count) => Enumerable.Range(0, count).Select(i => (float)i).ToArray();

        [Test]
        public void DownsamplesByThreeAndInterpolates()
        {
            var output = new List<float>();
            new LinearResampler(48000, 16000).Process(Ramp(10), 10, output);
            Assert.That(output, Is.EqualTo(new[] { 0f, 3f, 6f, 9f }));

            output.Clear();
            new LinearResampler(44100, 16000).Process(Ramp(100), 100, output);
            Assert.That(output.Count, Is.EqualTo(36)); // 0, 2.756…, 35×2.756 ≤ 99
            Assert.That(output[1], Is.EqualTo(44100 / 16000f).Within(1e-4));
        }

        [Test]
        public void ChunkedInputMatchesWholeInput()
        {
            var input = Ramp(1000).Select(x => (float)System.Math.Sin(x / 7.0)).ToArray();
            var whole = new List<float>();
            new LinearResampler(44100, 16000).Process(input, input.Length, whole);

            var chunked = new List<float>();
            var resampler = new LinearResampler(44100, 16000);
            for (var offset = 0; offset < input.Length; offset += 77)
            {
                var piece = input.Skip(offset).Take(77).ToArray();
                resampler.Process(piece, piece.Length, chunked);
            }

            Assert.That(chunked.Count, Is.EqualTo(whole.Count));
            for (var i = 0; i < whole.Count; i++)
                Assert.That(chunked[i], Is.EqualTo(whole[i]).Within(1e-5), "index " + i);
        }
    }
}
