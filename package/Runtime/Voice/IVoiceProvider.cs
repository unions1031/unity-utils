// 상위 계층이 바꿔 끼우는 음성 인식·합성 제공자 계약입니다.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Voice
{
    /// <summary>
    /// 기기 안 음성 인식(STT)과 합성(TTS) 계약입니다(design.md 3.4·3.7).
    /// 공개 함수는 메인 스레드에서 부르고, 이벤트도 메인 스레드에서 옵니다.
    /// 오류는 예외가 아니라 <see cref="Error"/> 이벤트로 알립니다.
    /// </summary>
    public interface IVoiceProvider
    {
        /// <summary>현재 상태입니다.</summary>
        VoiceState State { get; }

        /// <summary>듣기·말하기를 시작할 수 있으면(Ready·Listening·Speaking) 참입니다.</summary>
        bool IsReady { get; }

        /// <summary>
        /// 모델을 확인하고 엔진을 불러옵니다. 성공하면 <see cref="Initialized"/>, 실패하면 상태가 Failed가 되고 <see cref="Error"/>가 옵니다.
        /// 실패해도 Task는 예외 없이 끝납니다. <paramref name="cancellationToken"/>으로 취소하면 Uninitialized로 돌아가고 Task가 취소됩니다.
        /// 이미 Ready면 바로 끝나고, 초기화 중이면 진행 중인 Task를 돌려줍니다(이때 새 토큰은 쓰지 않습니다).
        /// </summary>
        Task InitializeVoice(CancellationToken cancellationToken = default);

        /// <summary>
        /// 듣기를 시작합니다(누르기). 말하는 중이면 재생을 멈추고 듣습니다.
        /// 중간 결과는 <see cref="PartialTranscript"/>로 옵니다.
        /// </summary>
        void BeginListening();

        /// <summary>
        /// 듣기를 끝냅니다(떼기). 남은 소리를 처리한 뒤 <see cref="FinalTranscript"/>가 한 번 옵니다.
        /// 끝점 감지로 이미 끝났으면 아무것도 하지 않습니다.
        /// </summary>
        void EndListening();

        /// <summary>문장을 합성해 재생합니다. 끝까지 재생하면 <see cref="PlaybackFinished"/>가 옵니다.</summary>
        void Speak(string text);

        /// <summary>듣기·합성·재생을 멈춥니다. 최종 결과와 PlaybackFinished는 오지 않습니다.</summary>
        void Cancel();

        /// <summary>초기화가 끝났습니다.</summary>
        event Action Initialized;

        /// <summary>듣는 중 지금까지 인식한 글자입니다.</summary>
        event Action<string> PartialTranscript;

        /// <summary>한 번 듣기의 최종 결과입니다. 아무 말도 없으면 빈 문자열입니다.</summary>
        event Action<string> FinalTranscript;

        /// <summary>오류입니다.</summary>
        event Action<VoiceError> Error;

        /// <summary>Speak한 문장을 끝까지 재생했습니다.</summary>
        event Action PlaybackFinished;

        /// <summary>
        /// <see cref="State"/>가 바뀌었습니다(새 상태). 공개 함수가 할 일을 마친 뒤나 프레임 처리 끝에 냅니다.
        /// 한 번에 여러 번 바뀌면(예: 말하는 중 듣기 시작) 마지막 상태만 한 번 옵니다.
        /// </summary>
        event Action<VoiceState> StateChanged;
    }
}
