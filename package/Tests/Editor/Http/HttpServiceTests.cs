// HTTP 서비스의 요청 변환, 검증, 취소 및 응답 동작을 검증합니다.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityUtils.Http;

namespace UnityUtils.Tests.Http
{
    public sealed class HttpServiceTests
    {
        [Test]
        public async Task GetPassesRequestDefaultsAndHeaders()
        {
            var transport = new FakeTransport();
            var headers = new Dictionary<string, string> { ["X-Test"] = "value" };
            await new HttpService(transport).GetAsync("https://example.com/p", headers);

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(transport.Request.Url, Is.EqualTo("https://example.com/p"));
            Assert.That(transport.Request.Headers["x-test"], Is.EqualTo("value"));
            Assert.That(transport.Request.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(transport.Request.MaxRedirects, Is.Zero);
        }

        [TestCase("/relative")]
        [TestCase("ftp://example.com/p")]
        public void RejectsUnsupportedUrls(string url)
        {
            var service = new HttpService(new FakeTransport());
            Assert.ThrowsAsync<ArgumentException>(async () => await service.GetAsync(url));
        }

        [TestCase("X\rName", "safe")]
        [TestCase("X\nName", "safe")]
        [TestCase("X-Test", "private\rvalue")]
        [TestCase("X-Test", "private\nvalue")]
        [TestCase("", "safe")]
        public void RejectsInvalidHeadersWithoutLeakingValues(string name, string value)
        {
            var request = new HttpRequest { Method = HttpMethod.Get, Url = "https://example.com/p" };
            request.Headers[name] = value;
            var service = new HttpService(new FakeTransport());

            var error = Assert.ThrowsAsync<ArgumentException>(async () => await service.SendAsync(request));
            Assert.That(error.Message, Does.Not.Contain(value));
        }

        [Test]
        public void RejectsNullHeaderValue()
        {
            var request = new HttpRequest { Method = HttpMethod.Get, Url = "https://example.com/p" };
            request.Headers["X-Test"] = null;
            var service = new HttpService(new FakeTransport());

            Assert.ThrowsAsync<ArgumentException>(async () => await service.SendAsync(request));
        }

        [Test]
        public void RejectsContentTypeNewlineWithoutLeakingValue()
        {
            var request = new HttpRequest
            {
                Method = HttpMethod.Post,
                Url = "https://example.com/p",
                ContentType = "private\rvalue"
            };
            var error = Assert.ThrowsAsync<ArgumentException>(async () =>
                await new HttpService(new FakeTransport()).SendAsync(request));
            Assert.That(error.Message, Does.Not.Contain("private"));
        }

        [Test]
        public async Task PostFormEncodesValuesInOrder()
        {
            var transport = new FakeTransport();
            var form = new[]
            {
                new KeyValuePair<string, string>("a b", "한글&="),
                new KeyValuePair<string, string>("second", "x y")
            };
            await new HttpService(transport).PostFormAsync("https://example.com/p", form);

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(Encoding.UTF8.GetString(transport.Request.Body), Is.EqualTo("a%20b=%ED%95%9C%EA%B8%80%26%3D&second=x%20y"));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/x-www-form-urlencoded"));
        }

        [Test]
        public async Task PostJsonUsesUtf8AndJsonContentType()
        {
            var transport = new FakeTransport();
            await new HttpService(transport).PostJsonAsync("https://example.com/p", "{\"text\":\"한글\"}");

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(transport.Request.Body, Is.EqualTo(Encoding.UTF8.GetBytes("{\"text\":\"한글\"}")));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));
        }

        [Test]
        public async Task PostPassesBodyAndContentType()
        {
            var transport = new FakeTransport();
            var body = new byte[] { 1, 2, 3 };
            await new HttpService(transport).PostAsync("https://example.com/p", body, "application/octet-stream");

            Assert.That(transport.Request.Body, Is.SameAs(body));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/octet-stream"));
        }

        [Test]
        public async Task PutAndPatchJsonUseMethodAndJsonContentType()
        {
            var transport = new FakeTransport();
            var service = new HttpService(transport);

            await service.PutJsonAsync("https://example.com/p", "{\"a\":1}");
            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(transport.Request.Body, Is.EqualTo(Encoding.UTF8.GetBytes("{\"a\":1}")));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));

            await service.PatchJsonAsync("https://example.com/p", "{\"b\":2}");
            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Patch));
            Assert.That(transport.Request.Body, Is.EqualTo(Encoding.UTF8.GetBytes("{\"b\":2}")));
            Assert.That(transport.Request.ContentType, Is.EqualTo("application/json; charset=utf-8"));
        }

        [Test]
        public async Task DeleteSendsNoBody()
        {
            var transport = new FakeTransport();
            var headers = new Dictionary<string, string> { ["X-Test"] = "value" };
            await new HttpService(transport).DeleteAsync("https://example.com/p", headers);

            Assert.That(transport.Request.Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(transport.Request.Body, Is.Null);
            Assert.That(transport.Request.ContentType, Is.Null);
            Assert.That(transport.Request.Headers["x-test"], Is.EqualTo("value"));
        }

        [Test]
        public async Task TimeoutIsDistinctFromCallerCancellation()
        {
            var transport = new FakeTransport { WaitForCancellation = true };
            var service = new HttpService(transport);
            try
            {
                await service.GetAsync("https://example.com/p", timeout: TimeSpan.FromMilliseconds(20));
                Assert.Fail("시간 초과 예외가 필요합니다.");
            }
            catch (HttpRequestFailedException error)
            {
                Assert.That(error.Kind, Is.EqualTo(HttpFailureKind.Timeout));
            }
        }

        [Test]
        public async Task CallerCancellationRemainsOperationCanceled()
        {
            var transport = new FakeTransport { WaitForCancellation = true };
            var service = new HttpService(transport);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                try
                {
                    await service.GetAsync("https://example.com/p", ct: cts.Token);
                    Assert.Fail("호출자 취소 예외가 필요합니다.");
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        [Test]
        public async Task HttpStatusIsReturnedUntilEnsureSuccess()
        {
            var transport = new FakeTransport { Response = new HttpResponse(404, null, Array.Empty<byte>()) };
            var response = await new HttpService(transport).GetAsync("https://example.com/p");

            Assert.That(response.StatusCode, Is.EqualTo(404));
            Assert.That(response.IsSuccess, Is.False);
            var error = Assert.Throws<HttpRequestFailedException>(() => response.EnsureSuccess());
            Assert.That(error.Kind, Is.EqualTo(HttpFailureKind.HttpStatus));
            Assert.That(error.StatusCode, Is.EqualTo(404));
        }

        [Test]
        public async Task ExceptionMessageOmitsQuery()
        {
            var url = "https://example.com/p?" + "secret=" + "x";
            var response = new HttpResponse(404, null, Array.Empty<byte>());
            var transport = new FakeTransport { Response = response };
            var service = new HttpService(transport);
            var received = await service.GetAsync(url);

            var error = Assert.Throws<HttpRequestFailedException>(() => received.EnsureSuccess());
            Assert.That(error.Message, Does.Not.Contain("secret"));
            Assert.That(error.Message, Does.Not.Contain("?"));
            Assert.That(error.Message, Does.Contain("https://example.com/p"));
        }

        [Test]
        public void TextDecodesUtf8AndHeadersIgnoreCase()
        {
            var response = new HttpResponse(200, new Dictionary<string, string> { ["X-Test"] = "yes" }, Encoding.UTF8.GetBytes("한글"));
            Assert.That(response.Text, Is.EqualTo("한글"));
            Assert.That(response.Headers["x-test"], Is.EqualTo("yes"));
            Assert.That(response.IsSuccess, Is.True);
            Assert.That(response.EnsureSuccess(), Is.SameAs(response));
        }

        [Test]
        public void NetworkFailureUsesSafeMessage()
        {
            var url = "https://example.com/p?" + "secret=" + "x";
            var error = new HttpRequestFailedException(HttpFailureKind.Network, url);
            Assert.That(error.Kind, Is.EqualTo(HttpFailureKind.Network));
            Assert.That(error.Message, Does.Not.Contain("secret"));
            Assert.That(error.Message, Does.Contain("https://example.com/p"));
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
