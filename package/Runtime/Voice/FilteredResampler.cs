// 조각으로 들어오는 소리의 샘플레이트를 저역 통과 필터(창 씌운 sinc)로 바꿉니다(접힘 없는 마이크 입력용).
using System;
using System.Collections.Generic;

namespace UnityUtils.Voice
{
    /// <summary>
    /// 스트리밍 리샘플러입니다. 바꿀 샘플레이트의 나이퀴스트보다 낮은 차단 주파수의 저역 통과 필터(Hann 창 sinc)를 함께 걸어,
    /// 줄일 때 높은 소리가 아래로 접혀 섞이지 않게 합니다(선형 보간은 접힘을 막지 못함).
    /// 차단은 작은 쪽 나이퀴스트의 15/16(16 kHz로 줄이면 7.5 kHz), 창 너비는 영점 16개입니다. 48 kHz → 16 kHz에서 6.5 kHz까지 평탄하고
    /// 9 kHz 이상은 -50 dB 아래로 깎입니다. 필터가 뒤쪽 소리를 기다리므로 출력은 창 반쪽(약 1ms)만큼 늦게 나오고,
    /// 마지막 그만큼은 내지 않습니다. 조각 경계를 이어서 계산하므로 나눠 넣어도 한 번에 넣은 것과 같습니다.
    /// 계산 방식은 Kaldi·sherpa-onnx의 LinearResample(출력 위상마다 가중치를 미리 계산)과 같습니다.
    /// </summary>
    public sealed class FilteredResampler
    {
        private const double CutoffRatio = 15.0 / 16.0;
        private const int Zeros = 16;

        private readonly long _inputUnit;
        private readonly long _outputUnit;
        private readonly double _windowWidth;
        private readonly int[] _firstIndex;
        private readonly int[] _lastIndex;
        private readonly float[][] _weights;
        // 지난 조각들의 끝부분(앞 _remainderCount개만 유효)입니다. 길이를 고정해 조각마다 새 배열을 만들지 않습니다.
        private readonly float[] _remainder;
        private int _remainderCount;
        private long _inputOffset;
        private long _outputOffset;

        /// <summary>리샘플러를 만듭니다.</summary>
        public FilteredResampler(int fromRate, int toRate)
        {
            if (fromRate <= 0) throw new ArgumentOutOfRangeException(nameof(fromRate));
            if (toRate <= 0) throw new ArgumentOutOfRangeException(nameof(toRate));
            var common = Gcd(fromRate, toRate);
            _inputUnit = fromRate / common;
            _outputUnit = toRate / common;

            var cutoff = CutoffRatio * 0.5 * Math.Min(fromRate, toRate);
            _windowWidth = Zeros / (2.0 * cutoff);
            _remainder = new float[(int)Math.Ceiling(fromRate * Zeros / cutoff)];

            // 출력 위상(한 주기 안의 출력 번호)마다 쓰는 입력 범위와 가중치를 미리 계산합니다.
            _firstIndex = new int[_outputUnit];
            _lastIndex = new int[_outputUnit];
            _weights = new float[_outputUnit][];
            for (var i = 0; i < _outputUnit; i++)
            {
                var outputTime = i / (double)toRate;
                var first = (int)Math.Ceiling((outputTime - _windowWidth) * fromRate);
                var last = (int)Math.Floor((outputTime + _windowWidth) * fromRate);
                _firstIndex[i] = first;
                _lastIndex[i] = last;
                var weights = _weights[i] = new float[last - first + 1];
                for (var j = 0; j < weights.Length; j++)
                    weights[j] = (float)(Filter((first + j) / (double)fromRate - outputTime, cutoff) / fromRate);
            }
        }

        /// <summary>입력 조각 앞 <paramref name="count"/>개를 바꿔 <paramref name="output"/> 끝에 붙입니다.</summary>
        public void Process(float[] input, int count, List<float> output)
        {
            if (count <= 0)
                return;
            var totalInput = _inputOffset + count;
            var sample = _outputOffset;
            for (; ; sample++)
            {
                var unit = sample / _outputUnit;
                var phase = (int)(sample - unit * _outputUnit);
                // 이 출력이 쓰는 마지막 입력을 아직 받지 않았으면 다음 조각에서 냅니다. 가중치를 만든 범위로 바로 보므로
                // 부동소수점 반올림이 어떻든 받은 입력 밖을 읽지 않고, 나눠 넣어도 한 번에 넣은 것과 같은 자리에서 멈춥니다.
                if (_lastIndex[phase] + unit * _inputUnit >= totalInput)
                    break;
                var weights = _weights[phase];
                // 이번 조각 첫 표본을 0으로 둔 위치입니다. 음수는 지난 조각(남겨 둔 끝부분)이고, 그보다 앞은 시작 전이라 0으로 봅니다.
                var start = (int)(_firstIndex[phase] + unit * _inputUnit - _inputOffset);
                double sum = 0;
                for (var j = 0; j < weights.Length; j++)
                {
                    var index = start + j;
                    if (index >= 0)
                        sum += weights[j] * input[index];
                    else if (_remainderCount + index >= 0)
                        sum += weights[j] * _remainder[_remainderCount + index];
                }

                output.Add((float)sum);
            }

            KeepRemainder(input, count);
            _inputOffset = totalInput;
            _outputOffset = sample;
        }

        /// <summary>이어 계산하던 상태를 지웁니다.</summary>
        public void Reset()
        {
            _remainderCount = 0;
            _inputOffset = 0;
            _outputOffset = 0;
        }

        // 다음 조각의 앞쪽 출력이 쓸 만큼 지금까지의 끝부분을 남깁니다.
        private void KeepRemainder(float[] input, int count)
        {
            var keep = Math.Min(_remainder.Length, _remainderCount + count);
            var fromInput = Math.Min(keep, count);
            var fromOld = keep - fromInput;
            // 남길 옛 끝부분을 앞으로 당기고(겹쳐도 Array.Copy가 바르게 옮김) 그 뒤에 이번 조각 끝을 붙입니다.
            Array.Copy(_remainder, _remainderCount - fromOld, _remainder, 0, fromOld);
            Array.Copy(input, count - fromInput, _remainder, fromOld, fromInput);
            _remainderCount = keep;
        }

        // 시간 t(초)에서의 필터 값입니다(차단 cutoff의 sinc에 Hann 창).
        private double Filter(double t, double cutoff)
        {
            if (Math.Abs(t) >= _windowWidth)
                return 0;
            var window = 0.5 * (1 + Math.Cos(2 * Math.PI * cutoff / Zeros * t));
            var sinc = t == 0 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * t) / (Math.PI * t);
            return sinc * window;
        }

        private static int Gcd(int a, int b)
        {
            while (b != 0)
            {
                var r = a % b;
                a = b;
                b = r;
            }

            return a;
        }
    }
}
