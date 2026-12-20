// HTTP 요청을 만들고 검증하며 시간 제한을 적용합니다.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Http
{
    /// <summary>전송 계층을 사용하는 HTTP 서비스입니다.</summary>
    public sealed class HttpService
    {
        private readonly IHttpTransport transport;

        /// <summary>전송 계층을 지정해 서비스를 생성합니다.</summary>
        public HttpService(IHttpTransport transport)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        /// <summary>요청을 검증하고 제한 시간을 적용해 전송합니다.</summary>
        public async Task<HttpResponse> SendAsync(HttpRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("절대 HTTP URL이 필요합니다.", nameof(request));
            }
            foreach (var header in request.Headers)
            {
                if (string.IsNullOrEmpty(header.Key) || header.Key.IndexOfAny(new[] { '\r', '\n' }) >= 0 ||
                    header.Value == null || header.Value.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                {
                    throw new ArgumentException("유효하지 않은 HTTP 헤더입니다.", nameof(request));
                }
            }
            if (request.ContentType != null && request.ContentType.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            {
                throw new ArgumentException("유효하지 않은 HTTP 헤더입니다.", nameof(request));
            }
            if (request.Timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(request));
            if (request.MaxRedirects < 0) throw new ArgumentOutOfRangeException(nameof(request));

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(request.Timeout);
                try
                {
                    var response = await transport.SendAsync(request, timeout.Token);
                    response.RequestUrl = request.Url;
                    return response;
                }
                catch (OperationCanceledException error) when (!ct.IsCancellationRequested && timeout.IsCancellationRequested)
                {
                    throw new HttpRequestFailedException(HttpFailureKind.Timeout, request.Url, innerException: error);
                }
            }
        }

        /// <summary>GET 요청을 보냅니다.</summary>
        public Task<HttpResponse> GetAsync(string url, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Get, url, null, null, headers, timeout), ct);
        }

        /// <summary>UTF-8 JSON 본문을 POST로 보냅니다.</summary>
        public Task<HttpResponse> PostJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Post, url, Encoding.UTF8.GetBytes(json), JsonContentType, headers, timeout), ct);
        }

        /// <summary>UTF-8 JSON 본문을 PUT으로 보냅니다.</summary>
        public Task<HttpResponse> PutJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Put, url, Encoding.UTF8.GetBytes(json), JsonContentType, headers, timeout), ct);
        }

        /// <summary>UTF-8 JSON 본문을 PATCH로 보냅니다.</summary>
        public Task<HttpResponse> PatchJsonAsync(string url, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Patch, url, Encoding.UTF8.GetBytes(json), JsonContentType, headers, timeout), ct);
        }

        /// <summary>본문 없이 DELETE 요청을 보냅니다.</summary>
        public Task<HttpResponse> DeleteAsync(string url, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Delete, url, null, null, headers, timeout), ct);
        }

        /// <summary>입력 순서를 유지해 폼 본문을 POST로 보냅니다.</summary>
        public Task<HttpResponse> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> form, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Post, url, EncodeForm(form), FormContentType, headers, timeout), ct);
        }

        /// <summary>바이트 본문을 지정한 형식으로 POST합니다.</summary>
        public Task<HttpResponse> PostAsync(string url, byte[] body, string contentType, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(CreateRequest(HttpMethod.Post, url, body, contentType, headers, timeout), ct);
        }

        internal const string JsonContentType = "application/json; charset=utf-8";
        internal const string FormContentType = "application/x-www-form-urlencoded";

        internal static byte[] EncodeForm(IEnumerable<KeyValuePair<string, string>> form)
        {
            if (form == null) throw new ArgumentNullException(nameof(form));
            var parts = new List<string>();
            foreach (var field in form)
            {
                parts.Add(Uri.EscapeDataString(field.Key) + "=" + Uri.EscapeDataString(field.Value));
            }
            return Encoding.UTF8.GetBytes(string.Join("&", parts));
        }

        private static HttpRequest CreateRequest(HttpMethod method, string url, byte[] body, string contentType, IDictionary<string, string> headers, TimeSpan? timeout)
        {
            var request = new HttpRequest { Method = method, Url = url, Body = body, ContentType = contentType, Headers = headers };
            if (timeout.HasValue) request.Timeout = timeout.Value;
            return request;
        }
    }
}
