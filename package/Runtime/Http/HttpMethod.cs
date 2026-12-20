// HTTP 요청 메서드를 정의합니다.
namespace UnityUtils.Http
{
    /// <summary>지원하는 HTTP 요청 메서드입니다.</summary>
    public enum HttpMethod
    {
        /// <summary>조회 요청입니다.</summary>
        Get,
        /// <summary>전송 요청입니다.</summary>
        Post,
        /// <summary>대상 전체를 바꾸는 요청입니다.</summary>
        Put,
        /// <summary>대상 일부를 바꾸는 요청입니다.</summary>
        Patch,
        /// <summary>대상을 지우는 요청입니다.</summary>
        Delete
    }
}
