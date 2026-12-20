// 기본 주소, 공통 헤더, 응답 해석기를 묶어 상대 경로로 HTTP API를 부르는 클라이언트입니다.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Http
{
    /// <summary>
    /// 기본 주소에 상대 경로를 붙여 요청하고 응답을 해석기로 넘깁니다.
    /// 리다이렉트는 따라가지 않으며, Unity 메인 스레드처럼 한 스레드에서 사용합니다.
    /// 헤더는 요청별 값이 공통값보다 우선하지만 Content-Type은 예외입니다. 본문 형식(JSON·폼 함수의 형식, SendAsync의 contentType)이
    /// 있으면 전송 때 그 값이 헤더 사전의 Content-Type을 덮습니다. 다른 형식이 필요하면 SendAsync의 contentType으로 지정합니다.
    /// </summary>
    public sealed class ApiClient
    {
        private readonly HttpService http;
        private readonly Dictionary<string, string> defaultHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private TimeSpan timeout = TimeSpan.FromSeconds(30);
        private IResponseInterpreter interpreter = DefaultResponseInterpreter.Instance;

        /// <summary>HTTP 서비스와 절대 http(s) 기본 주소(쿼리·조각 없음)로 클라이언트를 생성합니다.</summary>
        public ApiClient(HttpService http, string baseUrl)
        {
            this.http = http ?? throw new ArgumentNullException(nameof(http));
            ValidateBaseUrl(baseUrl);
            BaseUrl = baseUrl;
        }

        /// <summary>요청 경로를 붙일 기본 주소입니다.</summary>
        public string BaseUrl { get; }

        /// <summary>요청마다 지정하지 않았을 때의 제한 시간이며 기본값은 30초입니다.</summary>
        public TimeSpan Timeout
        {
            get => timeout;
            set
            {
                if (value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value));
                timeout = value;
            }
        }

        /// <summary>응답 해석기이며 기본값은 상태 코드만 보는 해석기입니다.</summary>
        public IResponseInterpreter Interpreter
        {
            get => interpreter;
            set => interpreter = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>모든 요청에 붙일 헤더를 넣거나 바꿉니다. 이름은 대소문자를 구분하지 않습니다.</summary>
        public void SetDefaultHeader(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("헤더 이름이 필요합니다.", nameof(name));
            defaultHeaders[name] = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>공통 헤더를 지우고, 있었으면 true를 돌려줍니다.</summary>
        public bool RemoveDefaultHeader(string name)
        {
            return name != null && defaultHeaders.Remove(name);
        }

        /// <summary>
        /// 기본 주소 끝과 경로 앞의 '/'를 하나로 줄여 잇습니다. 경로의 쿼리·조각은 그대로 둡니다.
        /// 다른 호스트로 갈 수 있는 경로('//', '\', 'scheme:'로 시작)는 거절합니다.
        /// </summary>
        public static string CombineUrl(string baseUrl, string path)
        {
            ValidateBaseUrl(baseUrl);
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (path.StartsWith("//", StringComparison.Ordinal) || path.StartsWith("\\", StringComparison.Ordinal) || HasScheme(path))
            {
                throw new ArgumentException("기본 주소에 붙일 상대 경로가 필요합니다.", nameof(path));
            }
            if (path.Length == 0) return baseUrl;
            return baseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
        }

        /// <summary>바이트 본문(없으면 null)을 지정한 메서드로 보냅니다. contentType이 null이 아니면 헤더의 Content-Type보다 우선합니다.</summary>
        public async Task<ApiResult> SendAsync(HttpMethod method, string path, byte[] body = null, string contentType = null, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            var request = new HttpRequest
            {
                Method = method,
                Url = CombineUrl(BaseUrl, path),
                Headers = MergeHeaders(headers),
                Body = body,
                ContentType = contentType,
                Timeout = timeout ?? Timeout
            };
            var response = await http.SendAsync(request, ct);
            return interpreter.Interpret(response) ?? throw new InvalidOperationException("응답 해석기가 결과를 돌려주지 않았습니다.");
        }

        /// <summary>UTF-8 JSON 본문을 지정한 메서드로 보냅니다. Content-Type은 헤더에 넣어도 application/json; charset=utf-8로 보냅니다.</summary>
        public Task<ApiResult> SendJsonAsync(HttpMethod method, string path, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            return SendAsync(method, path, Encoding.UTF8.GetBytes(json), HttpService.JsonContentType, headers, timeout, ct);
        }

        /// <summary>입력 순서를 유지한 폼 본문을 지정한 메서드로 보냅니다. Content-Type은 헤더에 넣어도 application/x-www-form-urlencoded로 보냅니다.</summary>
        public Task<ApiResult> SendFormAsync(HttpMethod method, string path, IEnumerable<KeyValuePair<string, string>> form, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(method, path, HttpService.EncodeForm(form), HttpService.FormContentType, headers, timeout, ct);
        }

        /// <summary>GET 요청을 보냅니다.</summary>
        public Task<ApiResult> GetAsync(string path, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(HttpMethod.Get, path, null, null, headers, timeout, ct);
        }

        /// <summary>본문 없이 DELETE 요청을 보냅니다.</summary>
        public Task<ApiResult> DeleteAsync(string path, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendAsync(HttpMethod.Delete, path, null, null, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 POST로 보냅니다.</summary>
        public Task<ApiResult> PostJsonAsync(string path, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendJsonAsync(HttpMethod.Post, path, json, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 PUT으로 보냅니다.</summary>
        public Task<ApiResult> PutJsonAsync(string path, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendJsonAsync(HttpMethod.Put, path, json, headers, timeout, ct);
        }

        /// <summary>UTF-8 JSON 본문을 PATCH로 보냅니다.</summary>
        public Task<ApiResult> PatchJsonAsync(string path, string json, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendJsonAsync(HttpMethod.Patch, path, json, headers, timeout, ct);
        }

        /// <summary>입력 순서를 유지한 폼 본문을 POST로 보냅니다.</summary>
        public Task<ApiResult> PostFormAsync(string path, IEnumerable<KeyValuePair<string, string>> form, IDictionary<string, string> headers = null, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            return SendFormAsync(HttpMethod.Post, path, form, headers, timeout, ct);
        }

        private Dictionary<string, string> MergeHeaders(IDictionary<string, string> headers)
        {
            var merged = new Dictionary<string, string>(defaultHeaders, StringComparer.OrdinalIgnoreCase);
            if (headers != null)
            {
                foreach (var header in headers)
                {
                    merged[header.Key] = header.Value;
                }
            }
            return merged;
        }

        private static void ValidateBaseUrl(string baseUrl)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                baseUrl.IndexOfAny(new[] { '?', '#' }) >= 0)
            {
                throw new ArgumentException("쿼리·조각 없는 절대 HTTP 기본 주소가 필요합니다.", nameof(baseUrl));
            }
        }

        // RFC 3986 scheme = ALPHA *( ALPHA / DIGIT / "+" / "-" / "." ) 뒤에 ':'가 오면 절대 주소로 봅니다.
        private static bool HasScheme(string path)
        {
            if (path.Length == 0 || !IsAsciiLetter(path[0])) return false;
            for (var i = 1; i < path.Length; i++)
            {
                var c = path[i];
                if (c == ':') return true;
                if (!IsAsciiLetter(c) && !(c >= '0' && c <= '9') && c != '+' && c != '-' && c != '.') return false;
            }
            return false;
        }

        private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }
}
