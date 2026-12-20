// 출처를 검사하고 Bridge 요청을 명령 처리기로 전달하며 JSON 응답을 만듭니다.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    public sealed class BridgeRouter
    {
        private const string InternalMessage = "처리 중 오류가 발생했습니다.";
        private static readonly Regex NamePattern = new Regex(@"\A[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "close", "hello", "openExternal"
        };

        private readonly BridgeOptions _options;
        private readonly HashSet<string> _allowedOrigins;
        private readonly Dictionary<string, Func<BridgeCall, Task<object>>> _handlers =
            new Dictionary<string, Func<BridgeCall, Task<object>>>(StringComparer.Ordinal);
        private readonly object _gate = new object();

        public BridgeRouter(BridgeOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (options.AllowedOrigins == null)
                throw new ArgumentException("허용 출처 목록이 필요합니다.", nameof(options));

            _allowedOrigins = new HashSet<string>(StringComparer.Ordinal);
            foreach (var origin in options.AllowedOrigins)
            {
                if (!TryNormalizeOrigin(origin, out var normalized))
                    throw new ArgumentException("허용 출처 목록에 잘못된 항목이 있습니다.", nameof(options));
                _allowedOrigins.Add(normalized);
            }
        }

        public IDisposable Register(string name, Func<BridgeCall, Task<object>> handler)
        {
            ValidateName(name);
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            lock (_gate)
            {
                if (ReservedNames.Contains(name) || _handlers.ContainsKey(name))
                    throw new InvalidOperationException("이미 사용 중인 명령 이름입니다.");
                _handlers.Add(name, handler);
            }

            return new Registration(this, name, handler);
        }

        public IDisposable Register(string name, Func<BridgeCall, object> handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));
            return Register(name, call => Task.FromResult(handler(call)));
        }

        /// <summary>기본 규격(JSON) 문자열을 처리해 응답 JSON을 돌려줍니다. 허용하지 않은 출처면 null입니다.</summary>
        public async Task<string> HandleAsync(BridgeContext context, string json, CancellationToken ct = default)
        {
            if (!IsAllowed(context))
                return null;
            if (json == null || json.Length > _options.MaxMessageLength)
                return BridgeJson.Format(BadRequest(null));
            var response = await DispatchAsync(context, BridgeJson.Parse(json), ct);
            return response == null ? null : BridgeJson.Format(response);
        }

        /// <summary>요청 출처가 허용 목록에 있으면 true입니다. 목록이 비어 있으면 늘 false입니다.</summary>
        public bool IsAllowed(BridgeContext context) =>
            TryNormalizeOrigin(context.Origin, out var origin) && _allowedOrigins.Contains(origin);

        /// <summary>주소(또는 출처)의 출처가 허용 목록에 있으면 true입니다. http·https가 아니면 false입니다.</summary>
        public bool IsAllowedOrigin(string urlOrOrigin) =>
            TryNormalizeOrigin(urlOrOrigin, out var origin) && _allowedOrigins.Contains(origin);

        /// <summary>받는 메시지의 최대 길이(글자)입니다. 넘으면 읽지 않고 bad_request로 답합니다.</summary>
        public int MaxMessageLength => _options.MaxMessageLength;

        /// <summary>
        /// 웹 통신 규격이 읽은 요청을 처리기에 넘기고 결과를 돌려줍니다. 허용하지 않은 출처면 null입니다.
        /// 요청이 null이거나 번호가 없으면 번호 없는 bad_request, 이름이 규칙에 맞지 않으면 그 번호로 bad_request입니다.
        /// </summary>
        public async Task<BridgeResponse> DispatchAsync(BridgeContext context, BridgeRequest request, CancellationToken ct = default)
        {
            if (!IsAllowed(context))
                return null;
            if (request?.Id == null)
                return BadRequest(null);
            var id = request.Id;
            if (!IsValidName(request.Name))
                return BadRequest(id);

            try
            {
                var name = request.Name;
                var call = new BridgeCall(id, name, request.Payload, context);
                ct.ThrowIfCancellationRequested();
                object result;
                switch (name)
                {
                    case "hello":
                        result = new { version = _options.Version };
                        break;
                    case "close":
                        if (_options.OnClose == null)
                            throw new BridgeException("unavailable", "기능이 설정되지 않았습니다.");
                        _options.OnClose();
                        result = new JObject();
                        break;
                    case "openExternal":
                        result = OpenExternal(call);
                        break;
                    default:
                        Func<BridgeCall, Task<object>> handler;
                        lock (_gate)
                            _handlers.TryGetValue(name, out handler);
                        if (handler == null)
                            throw new BridgeException("not_found", "명령을 찾을 수 없습니다.");
                        // `return null;` 람다는 비동기 오버로드로 묶이므로 null Task를 null 결과로 봅니다.
                        var task = handler(call);
                        result = task == null ? null : await task;
                        break;
                }

                var token = BridgeJson.ToToken(result);
                // JProperty처럼 혼자서는 JSON 값이 될 수 없는 결과는 처리기 오류로 봅니다(응답을 만들 때 깨지지 않게).
                if (token.Type == JTokenType.Property)
                    throw new InvalidOperationException("결과가 JSON 값이 아닙니다.");
                return BridgeResponse.Success(id, token);
            }
            catch (BridgeException exception)
            {
                return BridgeResponse.Failure(id, exception.Code, exception.Message);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return BridgeResponse.Failure(id, "internal", InternalMessage);
            }
        }

        public string CreateEvent(string name, object payload)
        {
            ValidateName(name);
            return BridgeJson.FormatEvent(name, BridgeJson.ToToken(payload));
        }

        private object OpenExternal(BridgeCall call)
        {
            var url = (call.Payload as JObject)?["url"];
            if (url?.Type != JTokenType.String ||
                !Uri.TryCreate(url.Value<string>(), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps)
                throw new BridgeException("bad_request", "HTTPS 주소가 필요합니다.");
            if (!call.Context.UserActivated)
                throw new BridgeException("forbidden", "사용자 동작이 필요합니다.");
            if (_options.OpenExternal == null)
                throw new BridgeException("unavailable", "기능이 설정되지 않았습니다.");

            _options.OpenExternal(uri);
            return new JObject();
        }

        private static BridgeResponse BadRequest(string id) => BridgeResponse.Failure(id, "bad_request", "잘못된 요청입니다.");

        private static void ValidateName(string name)
        {
            if (!IsValidName(name))
                throw new ArgumentException("잘못된 명령 이름입니다.", nameof(name));
        }

        /// <summary>명령·이벤트 이름 규칙(영문·숫자·<c>._-</c>, 1~64자)에 맞으면 true입니다.</summary>
        public static bool IsValidName(string name) => name != null && NamePattern.IsMatch(name);

        private static bool TryNormalizeOrigin(string value, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
                return false;

            normalized = uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
            return true;
        }

        private sealed class Registration : IDisposable
        {
            private BridgeRouter _router;
            private readonly string _name;
            private readonly Func<BridgeCall, Task<object>> _handler;

            public Registration(BridgeRouter router, string name, Func<BridgeCall, Task<object>> handler)
            {
                _router = router;
                _name = name;
                _handler = handler;
            }

            public void Dispose()
            {
                var router = Interlocked.Exchange(ref _router, null);
                if (router == null)
                    return;

                lock (router._gate)
                {
                    if (router._handlers.TryGetValue(_name, out var current) && ReferenceEquals(current, _handler))
                        router._handlers.Remove(_name);
                }
            }
        }
    }
}
