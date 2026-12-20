// Unity 기본 HTTP 서비스로 요청을 위임하는 정적 진입점입니다.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Http
{
    /// <summary>Unity 메인 스레드에서 사용하는 기본 HTTP 진입점입니다.</summary>
    public static class Http
    {
        /// <summary>UnityWebRequest 전송을 사용하는 기본 서비스입니다.</summary>
        public static HttpService Default { get; } = new HttpService(new UnityWebRequestTransport());

        /// <summary>GET 요청을 보냅니다.</summary>
        public static Task<HttpResponse> GetAsync(string url, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.GetAsync(url, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 POST로 보냅니다.</summary>
        public static Task<HttpResponse> PostJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.PostJsonAsync(url, json, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 PUT으로 보냅니다.</summary>
        public static Task<HttpResponse> PutJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.PutJsonAsync(url, json, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 PATCH로 보냅니다.</summary>
        public static Task<HttpResponse> PatchJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.PatchJsonAsync(url, json, headers, timeout, ct);
        }

        /// <summary>본문 없이 DELETE 요청을 보냅니다.</summary>
        public static Task<HttpResponse> DeleteAsync(string url, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.DeleteAsync(url, headers, timeout, ct);
        }

        /// <summary>입력 순서를 유지해 폼 본문을 POST로 보냅니다.</summary>
        public static Task<HttpResponse> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> form, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.PostFormAsync(url, form, headers, timeout, ct);
        }

        /// <summary>바이트 본문을 지정한 형식으로 POST합니다.</summary>
        public static Task<HttpResponse> PostAsync(string url, byte[] body, string contentType, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return Default.PostAsync(url, body, contentType, headers, timeout, ct);
        }
    }
}
