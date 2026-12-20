// 합성한 소리 조각을 AudioSource로 차례대로 재생하는 출력입니다.
using System.Collections.Generic;
using UnityEngine;

namespace UnityUtils.Voice
{
    /// <summary>조각마다 AudioClip을 만들어 대기열 순서대로 재생합니다. 메인 스레드에서 씁니다.</summary>
    public sealed class AudioSourceOutput : IAudioOutput
    {
        private readonly AudioSource _source;
        private readonly Queue<AudioClip> _queue = new Queue<AudioClip>();
        private AudioClip _current;

        /// <summary>재생할 AudioSource로 만듭니다.</summary>
        public AudioSourceOutput(AudioSource source)
        {
            _source = source;
        }

        /// <summary>마지막으로 재생을 시작한 조각입니다(시험·표시용).</summary>
        public AudioClip CurrentClip => _current;

        /// <inheritdoc />
        public bool IsPlaying => _current != null || _queue.Count > 0;

        /// <inheritdoc />
        public void Enqueue(float[] samples, int sampleRate)
        {
            if (samples == null || samples.Length == 0)
                return;
            var clip = AudioClip.Create("UnityUtils.Voice", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            _queue.Enqueue(clip);
        }

        /// <inheritdoc />
        public void Stop()
        {
            if (_source != null)
                _source.Stop();
            Release(ref _current);
            while (_queue.Count > 0)
                Object.Destroy(_queue.Dequeue());
        }

        /// <inheritdoc />
        public void Update()
        {
            if (_current != null && (_source == null || !_source.isPlaying))
                Release(ref _current);
            if (_current != null || _queue.Count == 0)
                return;

            _current = _queue.Dequeue();
            if (_source == null)
                return;
            _source.clip = _current;
            _source.Play();
        }

        private void Release(ref AudioClip clip)
        {
            if (clip == null)
                return;
            if (_source != null && _source.clip == clip)
                _source.clip = null;
            Object.Destroy(clip);
            clip = null;
        }
    }
}
