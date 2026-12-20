// HTTP 응답의 상태, 헤더 및 본문을 제공합니다.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace UnityUtils.Http
{
    /// <summary>상태 코드와 본문을 포함한 HTTP 응답입니다.</summary>
    public sealed class HttpResponse
    {
        internal string RequestUrl { get; set; }

        /// <summary>응답을 생성합니다.</summary>
        public HttpResponse(int statusCode, IDictionary<string, string> headers, byte[] body)
        {
            StatusCode = statusCode;
            Headers = new ReadOnlyDictionary<string, string>(headers == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase));
            Body = body ?? Array.Empty<byte>();
        }

        /// <summary>HTTP 상태 코드입니다.</summary>
        public int StatusCode { get; }

        /// <summary>이름의 대소문자를 구분하지 않는 응답 헤더입니다.</summary>
        public IReadOnlyDictionary<string, string> Headers { get; }

        /// <summary>응답 본문이며 null이 아닙니다.</summary>
        public byte[] Body { get; }

        /// <summary>UTF-8로 해석한 응답 본문입니다.</summary>
        public string Text => Encoding.UTF8.GetString(Body);

        /// <summary>상태 코드가 200부터 299까지인지 나타냅니다.</summary>
        public bool IsSuccess => StatusCode >= 200 && StatusCode <= 299;

        /// <summary>실패 상태이면 예외를 던지고 성공이면 자신을 반환합니다.</summary>
        public HttpResponse EnsureSuccess()
        {
            if (!IsSuccess)
            {
                throw new HttpRequestFailedException(HttpFailureKind.HttpStatus, RequestUrl, StatusCode);
            }
            return this;
        }
    }
}
