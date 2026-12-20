// API 클라이언트의 주소 결합, 헤더 병합, 메서드별 본문, 응답 해석 동작을 검증합니다.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityUtils.Http;

namespace UnityUtils.Tests.Http
{
    public sealed class ApiClientTests
    {
        [TestCase("https://example.com/api/", "/v1/items", "https://example.com/api/v1/items")]
        [TestCase("https://example.com/api", "v1/items", "https://example.com/api/v1/items")]
        [TestCase("https://example.com/api//", "//v1", null)]
        [TestCase("https://example.com/api///", "v1", "https://example.com/api/v1")]
        [TestCase("https://example.com", "items", "https://example.com/items")]
        [TestCase("https://example.com/", "items?q=a%20b&r=1#top", "https://example.com/items?q=a%20b&r=1#top")]
        [TestCase("https://example.com/api/", "", "https://example.com/api/")]
        [TestCase("https://example.com/api/", "v1/items:batch", "https://example.com/api/v1/items:batch")]
        [TestCase("http://127.0.0.1:8080/", "/echo", "http://127.0.0.1:8080/echo")]
        public void CombineUrlJoinsWithSingleSlash(string baseUrl, string path, string expected)
        {
            if (expected == null)
            {
                Assert.Throws<ArgumentException>(() => ApiClient.CombineUrl(baseUrl, path));
                return;
            }
            Assert.That(ApiClient.CombineUrl(baseUrl, path), Is.EqualTo(expected));
        }

        [TestCase("https://other.example.com/x")]
        [TestCase("//other.example.com/x")]
        [TestCase("\\\\other.example.com\\x")]
        [TestCase("\\x")]
        [TestCase("mailto:someone")]
        [TestCase("v1:batch")]
        public void CombineUrlRejectsPathsThatCanLeaveBase(string path)
        {
            Assert.Throws<ArgumentException>(() => ApiClient.CombineUrl("https://example.com/api/", path));
        }

        [TestCase("/relative")]
        [TestCase("ftp://example.com/")]
        [TestCase("https://example.com/?" + "secret=x")]
        [TestCase("https://example.com/#secret")]
        public void RejectsInvalidBaseUrlWithoutLeakingIt(string baseUrl)
        {
            var error = Assert.Throws<ArgumentException>(() => new ApiClient(new HttpService(new FakeTransport()), baseUrl));
            Assert.That(error.Message, Does.Not.Contain("secret"));
        }

        [Test]
        public void RejectsNullArguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ApiClient(null, "https://example.com/"));
            Assert.Throws<ArgumentException>(() => new ApiClient(new HttpService(new FakeTransport()), null));
            Assert.Throws<ArgumentNullException>(() => ApiClient.CombineUrl("https://example.com/", null));
        }

        [Test]
        public async Task GetUsesCombinedUrlAndDefaults()
        {
            var transport = new FakeTransport();
            await Client(transport).GetAsync("/items");

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(transport.Request.Url, Is.EqualTo("https://example.com/api/items"));
            Assert.That(transport.Request.Body, Is.Null);
            Assert.That(transport.Request.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(transport.Request.MaxRedirects, Is.Zero);
        }

        [Test]
        public async Task RequestHeadersOverrideDefaultsWithoutChangingThem()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            client.SetDefaultHeader("X-Common", "common");
            client.SetDefaultHeader("X-Shared", "default");

            await client.GetAsync("a", new Dictionary<string, string> { ["x-shared"] = "request", ["X-Only"] = "only" });
            Assert.That(transport.Request.Headers["X-Common"], Is.EqualTo("common"));
            Assert.That(transport.Request.Headers["X-Shared"], Is.EqualTo("request"));
            Assert.That(transport.Request.Headers["X-Only"], Is.EqualTo("only"));
            Assert.That(transport.Request.Headers.Count, Is.EqualTo(3));

            await client.GetAsync("b");
            Assert.That(transport.Request.Headers["X-Shared"], Is.EqualTo("default"));
            Assert.That(transport.Request.Headers.ContainsKey("X-Only"), Is.False);
        }

        [Test]
        public async Task DefaultHeadersCanBeReplacedAndRemoved()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            client.SetDefaultHeader("X-Common", "one");
            client.SetDefaultHeader("x-common", "two");

            await client.GetAsync("a");
            Assert.That(transport.Request.Headers["X-Common"], Is.EqualTo("two"));
            Assert.That(transport.Request.Headers.Count, Is.EqualTo(1));

            Assert.That(client.RemoveDefaultHeader("X-COMMON"), Is.True);
            Assert.That(client.RemoveDefaultHeader("X-Common"), Is.False);
            await client.GetAsync("a");
            Assert.That(transport.Request.Headers.Count, Is.Zero);
        }

        [Test]
        public void SetDefaultHeaderRejectsMissingNameOrValue()
        {
            var client = Client(new FakeTransport());
            Assert.Throws<ArgumentException>(() => client.SetDefaultHeader("", "v"));
            Assert.Throws<ArgumentException>(() => client.SetDefaultHeader(null, "v"));
            Assert.Throws<ArgumentNullException>(() => client.SetDefaultHeader("X-Test", null));
        }

        [Test]
        public void InvalidDefaultHeaderIsRejectedOnSendWithoutLeakingValue()
        {
            var client = Client(new FakeTransport());
            client.SetDefaultHeader("X-Test", "private\nvalue");
            var error = Assert.ThrowsAsync<ArgumentException>(async () => await client.GetAsync("a"));
            Assert.That(error.Message, Does.Not.Contain("private"));
        }

        [Test]
        public async Task JsonShortcutsUseMethodAndJsonBody()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            var cases = new (Func<Task<ApiResult>> call, HttpMethod method)[]
            {
                (() => client.PostJsonAsync("j", "{\"k\":\"한글\"}"), HttpMethod.Post),
                (() => client.PutJsonAsync("j", "{\"k\":\"한글\"}"), HttpMethod.Put),
                (() => client.PatchJsonAsync("j", "{\"k\":\"한글\"}"), HttpMethod.Patch),
                (() => client.SendJsonAsync(HttpMethod.Delete, "j", "{\"k\":\"한글\"}"), HttpMethod.Delete)
            };
            foreach (var (call, method) in cases)
            {
                await call();
                Assert.That(transport.Request.Method, Is.EqualTo(method));
                Assert.That(transport.Request.Url, Is.EqualTo("https://example.com/api/j"));
                Assert.That(transport.Request.Body, Is.EqualTo(Encoding.UTF8.GetBytes("{\"k\":\"한글\"}")));
                Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));
            }
        }

        [Test]
        public async Task DeleteSendsNoBody()
        {
            var transport = new FakeTransport();
            await Client(transport).DeleteAsync("items/1");

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(transport.Request.Url, Is.EqualTo("https://example.com/api/items/1"));
            Assert.That(transport.Request.Body, Is.Null);
            Assert.That(transport.Request.ContentType, Is.Null);
        }

        [Test]
        public async Task FormIsEncodedInOrderForAnyMethod()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            var form = new[]
            {
                new KeyValuePair<string, string>("a b", "한글&="),
                new KeyValuePair<string, string>("second", "x y")
            };

            await client.PostFormAsync("f", form);
            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(Encoding.UTF8.GetString(transport.Request.Body), Is.EqualTo("a%20b=%ED%95%9C%EA%B8%80%26%3D&second=x%20y"));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/x-www-form-urlencoded"));

            await client.SendFormAsync(HttpMethod.Put, "f", form);
            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(Encoding.UTF8.GetString(transport.Request.Body), Is.EqualTo("a%20b=%ED%95%9C%EA%B8%80%26%3D&second=x%20y"));
        }

        [Test]
        public async Task BodyContentTypeIsKeptApartFromRequestHeader()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            var header = new Dictionary<string, string> { ["content-type"] = "application/json-patch+json" };

            // 전송 계층은 ContentType을 헤더 사전의 Content-Type 뒤에 적용하므로 JSON·폼 함수의 형식이 최종값입니다.
            await client.PatchJsonAsync("j", "[]", header);
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));
            Assert.That(transport.Request.Headers["Content-Type"], Is.EqualTo("application/json-patch+json"));

            await client.SendFormAsync(HttpMethod.Put, "f", new[] { new KeyValuePair<string, string>("k", "v") }, header);
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/x-www-form-urlencoded"));

            await client.SendAsync(HttpMethod.Patch, "j", Encoding.UTF8.GetBytes("[]"), "application/json-patch+json");
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json-patch+json"));
        }

        [TestCase(HttpMethod.Put)]
        [TestCase(HttpMethod.Patch)]
        [TestCase(HttpMethod.Delete)]
        public async Task EmptyBodiesStayDistinctFromNoBody(HttpMethod method)
        {
            var transport = new FakeTransport();
            var client = Client(transport);

            await client.SendAsync(method, "e");
            Assert.That(transport.Request.Body, Is.Null);
            Assert.That(transport.Request.ContentType, Is.Null);

            await client.SendAsync(method, "e", Array.Empty<byte>());
            Assert.That(transport.Request.Body, Is.Not.Null.And.Empty);
            Assert.That(transport.Request.ContentType, Is.Null);

            await client.SendJsonAsync(method, "e", "");
            Assert.That(transport.Request.Body, Is.Not.Null.And.Empty);
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));

            await client.SendFormAsync(method, "e", Array.Empty<KeyValuePair<string, string>>());
            Assert.That(transport.Request.Body, Is.Not.Null.And.Empty);
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/x-www-form-urlencoded"));
        }

        [Test]
        public async Task SendPassesBytesAndContentType()
        {
            var transport = new FakeTransport();
            var body = new byte[] { 1, 2, 3 };
            await Client(transport).SendAsync(HttpMethod.Patch, "bin", body, "application/octet-stream");

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Patch));
            Assert.That(transport.Request.Body, Is.SameAs(body));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/octet-stream"));
        }

        [Test]
        public async Task ClientTimeoutAppliesUnlessOverridden()
        {
            var transport = new FakeTransport();
            var client = Client(transport);
            client.Timeout = TimeSpan.FromSeconds(5);

            await client.GetAsync("a");
            Assert.That(transport.Request.Timeout, Is.EqualTo(TimeSpan.FromSeconds(5)));

            await client.GetAsync("a", timeout: TimeSpan.FromSeconds(2));
            Assert.That(transport.Request.Timeout, Is.EqualTo(TimeSpan.FromSeconds(2)));

            Assert.Throws<ArgumentOutOfRangeException>(() => client.Timeout = TimeSpan.Zero);
        }

        [Test]
        public async Task TimeoutAndCancellationFollowHttpService()
        {
            var client = Client(new FakeTransport { WaitForCancellation = true });
            try
            {
                await client.GetAsync("a", timeout: TimeSpan.FromMilliseconds(20));
                Assert.Fail("시간 초과 예외가 필요합니다.");
            }
            catch (HttpRequestFailedException error)
            {
                Assert.That(error.Kind, Is.EqualTo(HttpFailureKind.Timeout));
            }

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                try
                {
                    await client.GetAsync("a", ct: cts.Token);
                    Assert.Fail("호출자 취소 예외가 필요합니다.");
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        [Test]
        public async Task DefaultInterpreterKeepsStatusAndBody()
        {
            var response = new HttpResponse(404, null, Encoding.UTF8.GetBytes("missing"));
            var result = await Client(new FakeTransport { Response = response }).GetAsync("a");

            Assert.That(result.Response, Is.SameAs(response));
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.Null);
            Assert.That(result.ErrorMessage, Is.Null);
            Assert.That(result.Data, Is.Null);
            Assert.That(result.Response.Text, Is.EqualTo("missing"));

            var ok = await Client(new FakeTransport()).GetAsync("a");
            Assert.That(ok.IsSuccess, Is.True);
        }

        [Test]
        public async Task CustomInterpreterDecidesResult()
        {
            var response = new HttpResponse(200, null, Encoding.UTF8.GetBytes("E42"));
            var client = Client(new FakeTransport { Response = response });
            var interpreter = new EnvelopeInterpreter();
            client.Interpreter = interpreter;

            var result = await client.GetAsync("a");
            Assert.That(interpreter.Received, Is.SameAs(response));
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("E42"));
            Assert.That(result.ErrorMessage, Is.EqualTo("업무 오류"));
            Assert.That(result.Data, Is.EqualTo(42));
        }

        [Test]
        public void InterpreterReturningNullIsAnError()
        {
            var client = Client(new FakeTransport());
            client.Interpreter = new NullInterpreter();
            Assert.ThrowsAsync<InvalidOperationException>(async () => await client.GetAsync("a"));
        }

        [Test]
        public void InterpreterCannotBeNull()
        {
            var client = Client(new FakeTransport());
            Assert.Throws<ArgumentNullException>(() => client.Interpreter = null);
            Assert.Throws<ArgumentNullException>(() => new ApiResult(null, true));
        }

        private static ApiClient Client(FakeTransport transport)
        {
            return new ApiClient(new HttpService(transport), "https://example.com/api/");
        }

        private sealed class EnvelopeInterpreter : IResponseInterpreter
        {
            public HttpResponse Received { get; private set; }

            public ApiResult Interpret(HttpResponse response)
            {
                Received = response;
                return new ApiResult(response, false, response.Text, "업무 오류", 42);
            }
        }

        private sealed class NullInterpreter : IResponseInterpreter
        {
            public ApiResult Interpret(HttpResponse response) => null;
        }

        private sealed class FakeTransport : IHttpTransport
        {
            public HttpRequest Request { get; private set; }
            public HttpResponse Response { get; set; } = new HttpResponse(200, null, Array.Empty<byte>());
            public bool WaitForCancellation { get; set; }

            public async Task<HttpResponse> SendAsync(HttpRequest request, CancellationToken cancellationToken)
            {
                Request = request;
                if (WaitForCancellation)
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                return Response;
            }
        }
    }
}
