// HTTP 요청의 전송 계층 계약을 정의합니다.
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Http
{
    /// <summary>HTTP 요청을 전송하고 응답을 반환하는 계약입니다.</summary>
    public interface IHttpTransport
    {
        /// <summary>응답은 상태 코드와 무관하게 반환하고 네트워크 실패만 예외로 알립니다.</summary>
        Task<HttpResponse> SendAsync(HttpRequest request, CancellationToken cancellationToken);
    }
}
