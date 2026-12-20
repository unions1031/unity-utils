// Unity Microphone을 IAudioInput으로 감싼 마이크 입력입니다(권한 없음·장치 없음·시작 실패 구분).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityUtils.Voice
{
    /// <summary>
    /// Unity <see cref="Microphone"/>으로 녹음하고 새로 들어온 샘플을 모노로 읽습니다. 메인 스레드에서 씁니다.
    /// Android는 권한이 없으면 MicrophonePermissionDenied와 함께 권한 창을 띄웁니다.
    /// 데스크톱(macOS·Windows)은 OS 설정에서 마이크를 막으면 장치는 보이지만 무음이 들어올 수 있어 권한 없음과 구분하지 못합니다.
    /// Android(Quest)는 장치 샘플레이트(48 kHz)로 받아 필터 있는 변환(<see cref="FilteredResampler"/>)으로 16 kHz를 만들어 냅니다.
    /// 다른 플랫폼은 16 kHz를 요청하고 받은 그대로 냅니다(장치가 16 kHz를 못 받으면 인식기가 변환).
    /// 변환할 때 <see cref="Read"/>의 버퍼는 변환 출력이 넘치지 않게 덜 읽을 여유가 있어야 합니다(48 kHz면 3개 이상, 너무 작으면 ArgumentException).
    /// </summary>
    public sealed class MicrophoneInput : IAudioInput
    {
        private const int PreferredRate = 16000;
        private const int BufferSeconds = 2;
#if UNITY_ANDROID && !UNITY_EDITOR
        // OS가 16 kHz로 바꿔 주는 품질을 믿지 않고 장치 샘플레이트로 받아 직접 바꿉니다(다른 엔진 구현과 같은 방향).
        private const int CaptureRate = 48000;
#else
        private const int CaptureRate = PreferredRate;
#endif

        private readonly string _device;
        private AudioClip _clip;
        private float[] _scratch = new float[0];
        private int _readPosition;
        private string _activeDevice;
        private double _lastRead;
        private FilteredResampler _resampler;
        private float[] _mono = new float[0];
        private readonly List<float> _resampled = new List<float>();

        /// <summary>장치 이름으로 만듭니다. 비우면 기본 장치입니다.</summary>
        public MicrophoneInput(string device = null)
        {
            _device = string.IsNullOrEmpty(device) ? null : device;
        }

        /// <inheritdoc />
        public int SampleRate => _clip != null && _resampler == null ? _clip.frequency : PreferredRate;

        /// <inheritdoc />
        public bool TryStart(out VoiceError error)
        {
            Stop();
            if (!MicrophonePermission.IsGranted)
            {
                MicrophonePermission.Request();
                error = new VoiceError(VoiceErrorCode.MicrophonePermissionDenied, "마이크 권한이 없습니다.");
                return false;
            }

            var devices = Microphone.devices;
            if (devices.Length == 0 || _device != null && Array.IndexOf(devices, _device) < 0)
            {
                error = new VoiceError(VoiceErrorCode.MicrophoneNotFound, "마이크 장치가 없습니다.");
                return false;
            }

            // 장치가 받기를 원하는 값(Android 48 kHz, 그 밖 16 kHz)을 받으면 그대로, 아니면 장치 범위 안의 가까운 값(0·0은 아무 값이나 받음).
            Microphone.GetDeviceCaps(_device, out var min, out var max);
            var rate = min == 0 && max == 0 ? CaptureRate : Mathf.Clamp(CaptureRate, min, max);
            _clip = Microphone.Start(_device, true, BufferSeconds, rate);
            if (_clip == null)
            {
                error = new VoiceError(VoiceErrorCode.MicrophoneFailed, "마이크를 시작하지 못했습니다.");
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_clip.frequency != PreferredRate)
                _resampler = new FilteredResampler(_clip.frequency, PreferredRate);
            Debug.Log("[UnityUtils] 마이크 샘플레이트 " + _clip.frequency + " Hz" + (_resampler != null ? "(필터 있는 변환으로 16 kHz)" : ""));
#endif

            _activeDevice = _device;
            _readPosition = 0;
            _lastRead = Time.realtimeSinceStartupAsDouble;
            error = null;
            return true;
        }

        /// <inheritdoc />
        public void Stop()
        {
            if (_clip == null)
                return;
            Microphone.End(_activeDevice);
            UnityEngine.Object.Destroy(_clip);
            _clip = null;
            _resampler = null;
        }

        /// <inheritdoc />
        public int Read(float[] buffer)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            if (_clip == null)
                return 0;
            // 변환하면 받은 표본 수의 약 16000/장치 값만큼 나오므로, 버퍼를 넘지 않게 그 비율로 덜 읽습니다(나머지는 다음 호출).
            var limit = _resampler == null ? buffer.Length : (int)((long)(buffer.Length - 2) * _clip.frequency / PreferredRate);
            // 버퍼가 너무 작으면 읽을 양이 0 이하라 늘 0을 돌려줘 소리가 오지 않는 것처럼 보이므로, 장치·위치 상태와 상관없이 알립니다(길이 0은 0).
            if (limit <= 0 && buffer.Length > 0)
                throw new ArgumentException("버퍼(" + buffer.Length + ")가 작아 " + _clip.frequency + " Hz를 16 kHz로 바꿔 읽을 수 없습니다.", nameof(buffer));
            // 듣는 중 장치가 빠지면 Unity가 녹음을 멈춥니다.
            if (!Microphone.IsRecording(_activeDevice))
                return -1;
            var position = Microphone.GetPosition(_activeDevice);
            var total = _clip.samples;
            // 장치가 준비 중이거나 끊기는 순간에는 위치가 음수로 올 수 있습니다.
            if (position < 0 || total <= 0 || buffer.Length == 0)
                return 0;
            // 메인 스레드가 버퍼 길이보다 오래 멈췄으면 고리 버퍼가 한 바퀴 넘게 돌아 옛 소리와 새 소리가 섞여 있습니다. 그만큼은 버리고 지금부터 읽습니다.
            var now = Time.realtimeSinceStartupAsDouble;
            var stalled = now - _lastRead >= BufferSeconds;
            _lastRead = now;
            if (stalled)
            {
                _readPosition = position;
                return 0;
            }
            var available = (position - _readPosition + total) % total;
            var channels = _clip.channels;
            var frames = Math.Min(available, limit);
            if (frames <= 0)
                return 0;

            var target = buffer;
            if (_resampler != null)
            {
                if (_mono.Length < frames)
                    _mono = new float[frames];
                target = _mono;
            }

            // 고리 버퍼 끝을 넘으면 두 번에 나눠 읽습니다.
            var first = Math.Min(frames, total - _readPosition);
            ReadFrames(_readPosition, first, target, 0, channels);
            if (frames > first)
                ReadFrames(0, frames - first, target, first, channels);
            _readPosition = (_readPosition + frames) % total;
            if (_resampler == null)
                return frames;

            _resampled.Clear();
            _resampler.Process(_mono, frames, _resampled);
            _resampled.CopyTo(buffer);
            return _resampled.Count;
        }

        private void ReadFrames(int start, int frames, float[] buffer, int offset, int channels)
        {
            var needed = frames * channels;
            if (_scratch.Length != needed)
                _scratch = new float[needed];
            _clip.GetData(_scratch, start);
            for (var i = 0; i < frames; i++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++)
                    sum += _scratch[i * channels + c];
                buffer[offset + i] = sum / channels;
            }
        }
    }
}
