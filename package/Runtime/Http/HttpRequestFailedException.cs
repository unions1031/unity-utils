// HTTP 실패를 민감한 URL 정보를 제외한 예외로 표현합니다.
using System;

namespace UnityUtils.Http
{
    /// <summary>시간 초과, 네트워크 또는 HTTP 상태 실패입니다.</summary>
    public class HttpRequestFailedException : Exception
    {
        /// <summary>실패 종류와 안전한 URL로 예외를 생성합니다.</summary>
        public HttpRequestFailedException(HttpFailureKind kind, string url, int? statusCode = null, Exception innerException = null)
            : base(CreateMessage(kind, url, statusCode), innerException)
        {
            Kind = kind;
            StatusCode = kind == HttpFailureKind.HttpStatus ? statusCode : null;
        }

        /// <summary>실패 종류입니다.</summary>
        public HttpFailureKind Kind { get; }

        /// <summary>HTTP 상태 실패일 때의 상태 코드입니다.</summary>
        public int? StatusCode { get; }

        private static string CreateMessage(HttpFailureKind kind, string url, int? statusCode)
        {
            var location = "";
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                location = " " + uri.Scheme + "://" + uri.Host +
                    (uri.IsDefaultPort ? "" : ":" + uri.Port) + uri.AbsolutePath;
            }
            return kind == HttpFailureKind.HttpStatus
                ? "HTTP 요청 실패 (" + statusCode + ")." + location
                : "HTTP 요청 실패 (" + kind + ")." + location;
        }
    }
}
