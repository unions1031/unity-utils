// HTTP 요청 실패의 종류를 정의합니다.
namespace UnityUtils.Http
{
    /// <summary>HTTP 요청 실패의 종류입니다.</summary>
    public enum HttpFailureKind
    {
        /// <summary>요청 시간이 초과되었습니다.</summary>
        Timeout,
        /// <summary>네트워크 또는 응답 처리에 실패했습니다.</summary>
        Network,
        /// <summary>응답 상태가 성공 범위 밖입니다.</summary>
        HttpStatus
    }
}
