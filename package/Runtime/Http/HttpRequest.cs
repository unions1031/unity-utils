// 전송할 HTTP 요청의 설정과 기본값을 보관합니다.
using System;
using System.Collections.Generic;

namespace UnityUtils.Http
{
    /// <summary>HTTP 요청의 데이터와 전송 설정입니다.</summary>
    public sealed class HttpRequest
    {
        private IDictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>요청 메서드입니다.</summary>
        public HttpMethod Method { get; set; }

        /// <summary>절대 HTTP URL입니다.</summary>
        public string Url { get; set; }

        /// <summary>이름의 대소문자를 구분하지 않는 요청 헤더입니다.</summary>
        public IDictionary<string, string> Headers
        {
            get => headers;
            set => headers = value == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(value, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>요청 본문이며 없으면 null입니다.</summary>
        public byte[] Body { get; set; }

        /// <summary>본문의 미디어 형식이며 없으면 null입니다. null이 아니면 전송 때 <see cref="Headers"/>의 Content-Type보다 우선합니다.</summary>
        public string ContentType { get; set; }

        /// <summary>요청 제한 시간이며 기본값은 30초입니다.</summary>
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>따라갈 리다이렉트 수이며 기본값은 0입니다.</summary>
        public int MaxRedirects { get; set; }
    }
}
