// 음성 기능의 오류 코드와 오류 값입니다.
using System;

namespace UnityUtils.Voice
{
    /// <summary>음성 오류 종류입니다.</summary>
    public enum VoiceErrorCode
    {
        /// <summary>마이크 권한이 없습니다.</summary>
        MicrophonePermissionDenied,

        /// <summary>마이크 장치가 없습니다.</summary>
        MicrophoneNotFound,

        /// <summary>네이티브 런타임을 찾지 못했거나 버전이 맞지 않습니다.</summary>
        RuntimeMissing,

        /// <summary>모델 파일이나 매니페스트가 없습니다.</summary>
        ModelMissing,

        /// <summary>모델 파일의 크기나 SHA-256이 매니페스트와 다릅니다.</summary>
        ModelCorrupt,

        /// <summary>초기화가 끝나기 전에 불렀습니다.</summary>
        NotReady,

        /// <summary>다른 듣기·말하기가 진행 중입니다.</summary>
        Busy,

        /// <summary>말할 문장이 비었거나 길이 상한을 넘었습니다.</summary>
        InvalidText,

        /// <summary>그 밖의 내부 오류입니다.</summary>
        Internal,

        /// <summary>마이크 장치는 있지만 녹음을 시작하지 못했습니다(다른 프로그램이 쓰는 중, 장치 오류 등).</summary>
        MicrophoneFailed,
    }

    /// <summary>음성 오류입니다. 메시지에는 인식·합성한 문장 원문이나 파일 전체 경로를 넣지 않습니다.</summary>
    public sealed class VoiceError
    {
        /// <summary>오류를 만듭니다.</summary>
        public VoiceError(VoiceErrorCode code, string message)
        {
            Code = code;
            Message = message ?? string.Empty;
        }

        /// <summary>오류 종류입니다.</summary>
        public VoiceErrorCode Code { get; }

        /// <summary>사람이 읽는 설명입니다.</summary>
        public string Message { get; }

        /// <inheritdoc />
        public override string ToString() => Code + ": " + Message;
    }

    /// <summary>엔진 불러오기 중 음성 오류를 알리는 예외입니다.</summary>
    public sealed class VoiceException : Exception
    {
        /// <summary>예외를 만듭니다.</summary>
        public VoiceException(VoiceErrorCode code, string message, Exception innerException = null)
            : base(message, innerException)
        {
            Code = code;
        }

        /// <summary>오류 종류입니다.</summary>
        public VoiceErrorCode Code { get; }
    }
}
