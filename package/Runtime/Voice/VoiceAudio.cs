// 세션이 쓰는 마이크 입력과 소리 출력 계약입니다.
namespace UnityUtils.Voice
{
    /// <summary>마이크 입력입니다. 모든 호출은 메인 스레드에서 옵니다.</summary>
    public interface IAudioInput
    {
        /// <summary>녹음을 시작합니다. 권한 없음·장치 없음·시작 실패면 거짓과 오류를 돌려줍니다. 오류 없이 거짓이면 세션이 MicrophoneFailed를 냅니다.</summary>
        bool TryStart(out VoiceError error);

        /// <summary>녹음을 멈춥니다. 녹음 중이 아니면 아무것도 하지 않습니다.</summary>
        void Stop();

        /// <summary>입력 샘플레이트입니다.</summary>
        int SampleRate { get; }

        /// <summary>
        /// 마지막으로 읽은 뒤 들어온 샘플(모노)을 버퍼 크기까지 채우고 그 수를 돌려줍니다.
        /// 녹음 중 장치가 끊겨 더 읽을 수 없으면 음수를 돌려줍니다(세션이 듣기를 멈추고 MicrophoneNotFound를 냄).
        /// </summary>
        int Read(float[] buffer);
    }

    /// <summary>소리 출력입니다. 모든 호출은 메인 스레드에서 옵니다.</summary>
    public interface IAudioOutput
    {
        /// <summary>소리 조각을 재생 대기열 끝에 넣습니다.</summary>
        void Enqueue(float[] samples, int sampleRate);

        /// <summary>재생을 멈추고 대기열을 비웁니다.</summary>
        void Stop();

        /// <summary>재생 중이거나 대기열에 남은 소리가 있으면 참입니다.</summary>
        bool IsPlaying { get; }

        /// <summary>매 프레임 불립니다. 대기열의 다음 조각을 재생하는 데 씁니다.</summary>
        void Update();
    }
}
