// Bridge의 출처 검증, 메시지 처리, 등록 및 공통 명령을 검증합니다.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityUtils.Bridge;

namespace UnityUtils.Tests.Bridge
{
    public sealed class BridgeRouterTests
    {
        private const string Origin = "https://example.com";
        private const string Request = "{\"id\":\"1\",\"name\":\"task\"}";

        [TestCase("https://example.com")]
        [TestCase("https://example.com:443")]
        [TestCase("HTTPS://EXAMPLE.COM/path?q=1")]
        public async Task AcceptsNormalizedAllowedOrigin(string origin)
        {
            var router = Router();
            router.Register("task", call => (object)new { value = 3 });

            var response = Parse(await router.HandleAsync(new BridgeContext(origin, false), Request));

            Assert.That(response["ok"].Value<bool>(), Is.True);
            Assert.That(response["result"]["value"].Value<int>(), Is.EqualTo(3));
        }

        [TestCase("https://example.com:444")]
        [TestCase("null")]
        [TestCase("file:///index.html")]
        [TestCase("")]
        public async Task RejectsDisallowedOriginWithoutCallingHandler(string origin)
        {
            var calls = 0;
            var router = Router();
            router.Register("task", call => { calls++; return (object)new { }; });

            var response = await router.HandleAsync(new BridgeContext(origin, false), Request);

            Assert.That(response, Is.Null);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public async Task EmptyAllowedOriginsRejectsEverything()
        {
            var router = new BridgeRouter(new BridgeOptions());
            Assert.That(await router.HandleAsync(new BridgeContext(Origin, false), Request), Is.Null);
        }

        [TestCase("null")]
        [TestCase("file:///index.html")]
        [TestCase("ftp://example.com")]
        [TestCase("")]
        public void InvalidAllowedOriginThrowsAtConstruction(string origin)
        {
            var options = new BridgeOptions { AllowedOrigins = new List<string> { origin } };
            Assert.Throws<ArgumentException>(() => new BridgeRouter(options));
        }

        [Test]
        public async Task AllowedOriginsAreCopiedAtConstruction()
        {
            var origins = new List<string> { Origin };
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = origins });
            origins.Clear();

            Assert.That(await router.HandleAsync(new BridgeContext(Origin, false), "{\"id\":1,\"name\":\"hello\"}"), Is.Not.Null);
        }

        [TestCase("{")]
        [TestCase("[]")]
        [TestCase("{\"id\":\"1\"}")]
        [TestCase("{\"id\":\"1\",\"name\":\"bad name\"}")]
        [TestCase("{\"id\":{},\"name\":\"hello\"}")]
        public async Task InvalidRequestReturnsBadRequest(string json)
        {
            var response = Parse(await Router().HandleAsync(Context(), json));
            Assert.That(response["ok"].Value<bool>(), Is.False);
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("bad_request"));
        }

        [Test]
        public async Task UnknownRequestIdBecomesNull()
        {
            var response = Parse(await Router().HandleAsync(Context(), "{"));
            Assert.That(response["id"].Type, Is.EqualTo(JTokenType.Null));
        }

        [Test]
        public async Task NumericRequestIdBecomesString()
        {
            var response = Parse(await Router().HandleAsync(Context(), "{\"id\":42,\"name\":\"hello\"}"));
            Assert.That(response["id"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(response["id"].Value<string>(), Is.EqualTo("42"));
        }

        [Test]
        public async Task OversizeRequestReturnsBadRequestWithoutCallingHandler()
        {
            var calls = 0;
            var router = new BridgeRouter(new BridgeOptions
            {
                AllowedOrigins = new List<string> { Origin },
                MaxMessageLength = Request.Length - 1
            });
            router.Register("task", call => { calls++; return (object)new { }; });

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("bad_request"));
            Assert.That(calls, Is.Zero);
        }

        [TestCase("")]
        [TestCase("bad name")]
        [TestCase("한글")]
        [TestCase("task\n")]
        public void RegisterRejectsInvalidName(string name)
        {
            Assert.Throws<ArgumentException>(() => Router().Register(name, call => (object)null));
        }

        [Test]
        public void RegisterRejectsTooLongName()
        {
            Assert.Throws<ArgumentException>(() => Router().Register(new string('a', 65), call => (object)null));
        }

        [TestCase("hello")]
        [TestCase("close")]
        [TestCase("openExternal")]
        public void RegisterRejectsReservedName(string name)
        {
            Assert.Throws<InvalidOperationException>(() => Router().Register(name, call => (object)null));
        }

        [Test]
        public void RegisterRejectsDuplicateName()
        {
            var router = Router();
            router.Register("task", call => (object)null);
            Assert.Throws<InvalidOperationException>(() => router.Register("task", call => (object)null));
        }

        [Test]
        public async Task DisposedRegistrationReturnsNotFound()
        {
            var router = Router();
            var handle = router.Register("task", call => (object)null);
            handle.Dispose();
            handle.Dispose();

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("not_found"));
        }

        [Test]
        public async Task OldHandleDoesNotRemoveNewRegistration()
        {
            var router = Router();
            var old = router.Register("task", call => (object)1);
            old.Dispose();
            router.Register("task", call => (object)2);
            old.Dispose();

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["result"].Value<int>(), Is.EqualTo(2));
        }

        [Test]
        public async Task SyncHandlerReceivesPayloadAndReturnsResult()
        {
            var router = Router();
            router.Register("task", call => (object)new { value = call.PayloadAs<Payload>().Value + 1 });

            var response = Parse(await router.HandleAsync(Context(), "{\"id\":\"1\",\"name\":\"task\",\"payload\":{\"value\":4}}"));
            Assert.That(response["result"]["value"].Value<int>(), Is.EqualTo(5));
        }

        [Test]
        public async Task AsyncHandlerReturnsResult()
        {
            var router = Router();
            router.Register("task", async call => { await Task.Yield(); return (object)new { value = 7 }; });

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["result"]["value"].Value<int>(), Is.EqualTo(7));
        }

        [Test]
        public async Task LambdaReturningNullIsNullResult()
        {
            var router = Router();
            router.Register("task", call => { return null; });

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["ok"].Value<bool>(), Is.True);
            Assert.That(response["result"].Type, Is.EqualTo(JTokenType.Null));
        }

        [Test]
        public void CanceledRequestDoesNotCallHandler()
        {
            var calls = 0;
            var router = Router();
            router.Register("task", call => { calls++; return (object)null; });

            // Unity(Mono)에서는 하위 형식 TaskCanceledException이 나올 수 있어 CatchAsync로 받습니다.
            Assert.CatchAsync<OperationCanceledException>(async () =>
                await router.HandleAsync(Context(), Request, new CancellationToken(true)));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public async Task MissingPayloadIsNull()
        {
            var router = Router();
            router.Register("task", call => (object)new { missing = call.Payload == null, id = call.Id, name = call.Name, origin = call.Context.Origin });

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["result"]["missing"].Value<bool>(), Is.True);
            Assert.That(response["result"]["id"].Value<string>(), Is.EqualTo("1"));
            Assert.That(response["result"]["name"].Value<string>(), Is.EqualTo("task"));
            Assert.That(response["result"]["origin"].Value<string>(), Is.EqualTo(Origin));
        }

        [Test]
        public async Task BridgeExceptionPreservesCodeAndMessage()
        {
            var router = Router();
            router.Register("task", call => throw new BridgeException("custom", "사용자에게 표시할 오류"));

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("custom"));
            Assert.That(response["error"]["message"].Value<string>(), Is.EqualTo("사용자에게 표시할 오류"));
        }

        [Test]
        public async Task UnexpectedExceptionDoesNotLeakItsMessage()
        {
            var router = Router();
            router.Register("task", call => throw new InvalidOperationException("private detail"));

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("internal"));
            Assert.That(response["error"]["message"].Value<string>(), Is.EqualTo("처리 중 오류가 발생했습니다."));
            Assert.That(response.ToString(), Does.Not.Contain("private detail"));
        }

        [Test]
        public async Task HandlerJsonExceptionIsInternalError()
        {
            var router = Router();
            router.Register("task", call => throw new JsonSerializationException("private detail"));

            var response = Parse(await router.HandleAsync(Context(), Request));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("internal"));
            Assert.That(response.ToString(), Does.Not.Contain("private detail"));
        }

        [Test]
        public async Task HelloReturnsConfiguredVersion()
        {
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, Version = "2.0" });
            var response = Parse(await router.HandleAsync(Context(), "{\"id\":\"1\",\"name\":\"hello\"}"));
            Assert.That(response["result"]["version"].Value<string>(), Is.EqualTo("2.0"));
        }

        [Test]
        public async Task CloseInvokesCallbackAndReturnsEmptyObject()
        {
            var calls = 0;
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, OnClose = () => calls++ });
            var response = Parse(await router.HandleAsync(Context(), "{\"id\":\"1\",\"name\":\"close\"}"));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(response["result"].Type, Is.EqualTo(JTokenType.Object));
            Assert.That(((JObject)response["result"]).Count, Is.Zero);
        }

        [Test]
        public async Task CloseWithoutCallbackIsUnavailable()
        {
            var response = Parse(await Router().HandleAsync(Context(), "{\"id\":\"1\",\"name\":\"close\"}"));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("unavailable"));
        }

        [Test]
        public async Task OpenExternalRejectsHttpUrl()
        {
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, OpenExternal = uri => { } });
            var response = Parse(await router.HandleAsync(new BridgeContext(Origin, true), OpenRequest("http://example.com")));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("bad_request"));
        }

        [Test]
        public async Task OpenExternalRequiresUserActivation()
        {
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, OpenExternal = uri => { } });
            var response = Parse(await router.HandleAsync(Context(), OpenRequest("https://example.com/path")));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("forbidden"));
        }

        [Test]
        public async Task OpenExternalWithoutCallbackIsUnavailable()
        {
            var response = Parse(await Router().HandleAsync(new BridgeContext(Origin, true), OpenRequest("https://example.com/path")));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("unavailable"));
        }

        [Test]
        public async Task OpenExternalCallsCallbackWithHttpsUri()
        {
            Uri opened = null;
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, OpenExternal = uri => opened = uri });
            var response = Parse(await router.HandleAsync(new BridgeContext(Origin, true), OpenRequest("https://example.com/path")));
            Assert.That(opened.AbsoluteUri, Is.EqualTo("https://example.com/path"));
            Assert.That(((JObject)response["result"]).Count, Is.Zero);
        }

        [Test]
        public void CreateEventUsesEventAndPayloadFields()
        {
            var result = Parse(Router().CreateEvent("voice.result", new { text = "안녕" }));
            Assert.That(result["event"].Value<string>(), Is.EqualTo("voice.result"));
            Assert.That(result["payload"]["text"].Value<string>(), Is.EqualTo("안녕"));
        }

        [Test]
        public void CreateEventRejectsInvalidName()
        {
            Assert.Throws<ArgumentException>(() => Router().CreateEvent("bad name", null));
        }

        private static BridgeRouter Router() => new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { Origin } });
        private static BridgeContext Context() => new BridgeContext(Origin, false);
        private static JObject Parse(string json) => JObject.Parse(json);
        private static string OpenRequest(string url) => "{\"id\":\"1\",\"name\":\"openExternal\",\"payload\":{\"url\":\"" + url + "\"}}";

        private sealed class Payload
        {
            public int Value { get; set; }
        }
    }
}
