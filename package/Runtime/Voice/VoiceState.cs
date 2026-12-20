// 음성 제공자의 현재 상태입니다.
namespace UnityUtils.Voice
{
    /// <summary>음성 제공자 상태입니다. 듣기와 말하기는 동시에 하지 않습니다.</summary>
    public enum VoiceState
    {
        /// <summary>아직 초기화하지 않았습니다.</summary>
        Uninitialized,

        /// <summary>모델 확인과 불러오기 중입니다.</summary>
        Initializing,

        /// <summary>듣기·말하기를 시작할 수 있습니다.</summary>
        Ready,

        /// <summary>마이크로 듣는 중입니다. EndListening 뒤 최종 결과가 나올 때까지 이 상태입니다.</summary>
        Listening,

        /// <summary>합성하거나 재생하는 중입니다.</summary>
        Speaking,

        /// <summary>초기화에 실패했습니다. InitializeVoice로 다시 시도할 수 있습니다.</summary>
        Failed,
    }
}
