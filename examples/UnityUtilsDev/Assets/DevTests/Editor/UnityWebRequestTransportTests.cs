// 개발용 프로젝트에서만 돌리는 UnityWebRequest 전송 실동작 시험(로컬 리다이렉트·메서드 에코, 실제 https)
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityUtils.Http;

namespace UnityUtils.DevTests
{
    public class UnityWebRequestTransportTests
    {
        private HttpListener _listener;
        private string _baseUrl;

        [SetUp]
        public void StartServer()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            _baseUrl = "http://localhost:" + port + "/";
            _listener = new HttpListener();
            _listener.Prefixes.Add(_baseUrl);
            _listener.Start();
            Task.Run(ServeAsync);
        }

        [TearDown]
        public void StopServer()
        {
            _listener.Close();
        }

        // /redirect 는 302로 /final 을 가리키고, /echo 는 "메서드|형식|X-Echo|본문"과 X-Body-Length(받은 Content-Length, 없으면 -1) 헤더를, 나머지는 200 "ok"를 돌려줍니다.
        private async Task ServeAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch (Exception) { return; }

                var response = context.Response;
                if (context.Request.Url.AbsolutePath == "/redirect")
                {
                    response.StatusCode = 302;
                    response.RedirectLocation = _baseUrl + "final";
                }
                else if (context.Request.Url.AbsolutePath.StartsWith("/api/echo"))
                {
                    string received;
                    using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                    {
                        received = reader.ReadToEnd();
                    }
                    var body = Encoding.UTF8.GetBytes(context.Request.HttpMethod + "|" + context.Request.ContentType + "|" +
                        context.Request.Headers["X-Echo"] + "|" + received);
                    response.StatusCode = 200;
                    response.AddHeader("X-Body-Length", context.Request.ContentLength64.ToString());
                    response.OutputStream.Write(body, 0, body.Length);
                }
                else
                {
                    var body = Encoding.UTF8.GetBytes("ok");
                    response.StatusCode = 200;
                    response.OutputStream.Write(body, 0, body.Length);
                }
                response.Close();
            }
        }

        private static HttpService Service() => new HttpService(new UnityWebRequestTransport());

        [Test]
        public async Task RedirectIsNotFollowedByDefaultAndKeeps3xx()
        {
            var response = await Service().SendAsync(new HttpRequest { Method = HttpMethod.Get, Url = _baseUrl + "redirect" });
            Assert.That(response.StatusCode, Is.EqualTo(302));
        }

        [Test]
        public async Task RedirectIsFollowedWhenAllowed()
        {
            var response = await Service().SendAsync(new HttpRequest { Method = HttpMethod.Get, Url = _baseUrl + "redirect", MaxRedirects = 1 });
            Assert.That(response.StatusCode, Is.EqualTo(200));
            Assert.That(response.Text, Is.EqualTo("ok"));
        }

        [Test]
        public async Task PutPatchDeleteReachServerWithBody()
        {
            var service = Service();
            var put = await service.PutJsonAsync(_baseUrl + "api/echo", "{\"a\":\"한글\"}");
            Assert.That(put.Text, Is.EqualTo("PUT|application/json; charset=utf-8||{\"a\":\"한글\"}"));

            var patch = await service.PatchJsonAsync(_baseUrl + "api/echo", "{\"b\":2}");
            Assert.That(patch.Text, Is.EqualTo("PATCH|application/json; charset=utf-8||{\"b\":2}"));

            var delete = await service.DeleteAsync(_baseUrl + "api/echo");
            Assert.That(delete.Text, Is.EqualTo("DELETE|||"));
        }

        [Test]
        public async Task ApiClientSendsEveryMethodWithDefaultHeader()
        {
            var client = new ApiClient(Service(), _baseUrl + "api/");
            client.SetDefaultHeader("X-Echo", "common");

            Assert.That((await client.GetAsync("/echo")).Response.Text, Is.EqualTo("GET||common|"));
            Assert.That((await client.PostJsonAsync("echo", "{}")).Response.Text, Is.EqualTo("POST|application/json; charset=utf-8|common|{}"));
            Assert.That((await client.SendFormAsync(HttpMethod.Put, "echo", new[] { new System.Collections.Generic.KeyValuePair<string, string>("k", "v w") })).Response.Text,
                Is.EqualTo("PUT|application/x-www-form-urlencoded|common|k=v%20w"));
            Assert.That((await client.SendJsonAsync(HttpMethod.Delete, "echo", "[1]")).Response.Text, Is.EqualTo("DELETE|application/json; charset=utf-8|common|[1]"));
            var patched = await client.PatchJsonAsync("echo?x=1", "{}", new System.Collections.Generic.Dictionary<string, string> { ["x-echo"] = "request" });
            Assert.That(patched.IsSuccess, Is.True);
            Assert.That(patched.Response.Text, Is.EqualTo("PATCH|application/json; charset=utf-8|request|{}"));
        }

        [Test]
        public async Task BodyContentTypeWinsOverRequestHeader()
        {
            var client = new ApiClient(Service(), _baseUrl + "api/");
            var header = new Dictionary<string, string> { ["Content-Type"] = "application/json-patch+json" };

            var json = await client.PatchJsonAsync("echo", "[]", header);
            Assert.That(json.Response.Text, Is.EqualTo("PATCH|application/json; charset=utf-8||[]"));

            var form = await client.SendFormAsync(HttpMethod.Post, "echo", new[] { new KeyValuePair<string, string>("k", "v") }, header);
            Assert.That(form.Response.Text, Is.EqualTo("POST|application/x-www-form-urlencoded||k=v"));

            var bytes = await client.SendAsync(HttpMethod.Patch, "echo", Encoding.UTF8.GetBytes("[]"), "application/json-patch+json");
            Assert.That(bytes.Response.Text, Is.EqualTo("PATCH|application/json-patch+json||[]"));
        }

        [TestCase(HttpMethod.Put, "PUT")]
        [TestCase(HttpMethod.Patch, "PATCH")]
        [TestCase(HttpMethod.Delete, "DELETE")]
        public async Task EmptyBodiesReachServerWithZeroLength(HttpMethod method, string verb)
        {
            var client = new ApiClient(Service(), _baseUrl + "api/");

            var json = await client.SendJsonAsync(method, "echo", "");
            Assert.That(json.Response.Text, Is.EqualTo(verb + "|application/json; charset=utf-8||"));
            Assert.That(json.Response.Headers["X-Body-Length"], Is.EqualTo("0"));

            var form = await client.SendFormAsync(method, "echo", Array.Empty<KeyValuePair<string, string>>());
            Assert.That(form.Response.Text, Is.EqualTo(verb + "|application/x-www-form-urlencoded||"));
            Assert.That(form.Response.Headers["X-Body-Length"], Is.EqualTo("0"));

            var bytes = await client.SendAsync(method, "echo", Array.Empty<byte>(), "application/octet-stream");
            Assert.That(bytes.Response.Text, Is.EqualTo(verb + "|application/octet-stream||"));
            Assert.That(bytes.Response.Headers["X-Body-Length"], Is.EqualTo("0"));

            // null 본문은 형식 없이 갑니다. 받는 쪽 길이는 빈 본문과 같이 0으로 보입니다.
            var none = await client.SendAsync(method, "echo");
            Assert.That(none.Response.Text, Is.EqualTo(verb + "|||"));
        }

        [Test]
        public async Task ApiClientSettingsAppliesCustomInspectorValues()
        {
            var go = new GameObject("ApiClientSettings");
            try
            {
                var settings = go.AddComponent<ApiClientSettings>();
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("baseUrl").stringValue = _baseUrl + "api/";
                serialized.FindProperty("timeoutSeconds").floatValue = 7f;
                var headers = serialized.FindProperty("headers");
                var entries = new[] { ("X-Echo", "first"), ("", "skipped"), ("x-echo", "last") };
                headers.arraySize = entries.Length;
                for (var i = 0; i < entries.Length; i++)
                {
                    var element = headers.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("name").stringValue = entries[i].Item1;
                    element.FindPropertyRelative("value").stringValue = entries[i].Item2;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var client = settings.Client;
                Assert.That(client.BaseUrl, Is.EqualTo(_baseUrl + "api/"));
                Assert.That(client.Timeout, Is.EqualTo(TimeSpan.FromSeconds(7)));
                // 빈 이름은 건너뛰고(아니면 SetDefaultHeader가 예외), 대소문자만 다른 중복 이름은 마지막 값이 남습니다.
                var result = await client.GetAsync("echo");
                Assert.That(result.Response.Text, Is.EqualTo("GET||last|"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ApiClientSettingsBuildsClientFromInspectorValues()
        {
            var go = new GameObject("ApiClientSettings");
            try
            {
                var settings = go.AddComponent<ApiClientSettings>();
                Assert.That(settings.Client.BaseUrl, Is.EqualTo("https://example.com/"));
                Assert.That(settings.Client.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
                Assert.That(settings.Client, Is.SameAs(settings.Client));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test, Category("Network")]
        public async Task RealHttpsGet()
        {
            var response = await Service().GetAsync("https://example.com/");
            Assert.That(response.StatusCode, Is.EqualTo(200));
            Assert.That(response.Text, Does.Contain("Example Domain"));
        }

        [Test, Category("Network")]
        public async Task RealHttpsPostJsonReturnsResponse()
        {
            var response = await Service().PostJsonAsync("https://example.com/", "{\"hello\":1}");
            Assert.That(response.StatusCode, Is.GreaterThanOrEqualTo(200));
        }
    }
}
