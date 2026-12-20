// 조각으로 들어오는 소리의 샘플레이트를 선형 보간으로 바꿉니다(끝점 감지 입력용).
using System;
using System.Collections.Generic;

namespace UnityUtils.Voice
{
    /// <summary>스트리밍 선형 보간 리샘플러입니다. 조각 경계를 이어서 계산하므로 나눠 넣어도 한 번에 넣은 것과 같습니다.</summary>
    public sealed class LinearResampler
    {
        private readonly double _step;
        private double _position;
        private float _last;

        /// <summary>리샘플러를 만듭니다.</summary>
        public LinearResampler(int fromRate, int toRate)
        {
            if (fromRate <= 0) throw new ArgumentOutOfRangeException(nameof(fromRate));
            if (toRate <= 0) throw new ArgumentOutOfRangeException(nameof(toRate));
            _step = fromRate / (double)toRate;
        }

        /// <summary>입력 조각을 바꿔 <paramref name="output"/> 끝에 붙입니다.</summary>
        public void Process(float[] input, int count, List<float> output)
        {
            if (count <= 0)
                return;
            // _position은 이번 조각 첫 샘플을 0으로 둔 다음 출력 위치입니다. -1은 지난 조각의 마지막 샘플입니다.
            while (_position <= count - 1)
            {
                var index = (int)Math.Floor(_position);
                var fraction = (float)(_position - index);
                var a = index < 0 ? _last : input[index];
                var b = index + 1 < count ? input[index + 1] : a;
                output.Add(a + (b - a) * fraction);
                _position += _step;
            }

            _position -= count;
            _last = input[count - 1];
        }

        /// <summary>이어 계산하던 상태를 지웁니다.</summary>
        public void Reset()
        {
            _position = 0;
            _last = 0;
        }
    }
}
