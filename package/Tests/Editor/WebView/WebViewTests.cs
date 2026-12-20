// 웹뷰 연결, 사용자 활성화, 스크립트 전달과 shim 동작을 검증합니다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityUtils.Bridge;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class WebViewTests
    {
        private const string Origin = "https://example.com";
        private const string Hello = "{\"id\":\"1\",\"name\":\"hello\"}";

        [Test]
        public void AllowedOriginDeliversResponse()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            using (new WebViewBridge(view, Router()))
                view.Receive(Hello);

            var response = Delivered(view.Scripts[0]);
            Assert.That(response["id"].Value<string>(), Is.EqualTo("1"));
            Assert.That(response["ok"].Value<bool>(), Is.True);
        }

        [TestCase("https://example.com:444")]
        [TestCase(null)]
        public void InvalidOriginDoesNotDeliver(string url)
        {
            var view = new FakeWebView { CurrentUrl = url };
            using (new WebViewBridge(view, Router()))
                view.Receive(Hello);
            Assert.That(view.Scripts, Is.Empty);
        }

        [Test]
        public void PostedMessageKeepsReceivedOriginAndActivation()
        {
            var queue = new QueueContext();
            var view = new FakeWebView { CurrentUrl = Origin };
            var opened = 0;
            var router = Router(new BridgeOptions
            {
                AllowedOrigins = new List<string> { Origin },
                OpenExternal = _ => opened++
            });
            using (new WebViewBridge(view, router, queue))
            {
                view.Activation.Notify();
                view.Receive(External());
                Assert.That(queue.Count, Is.EqualTo(1));
                Assert.That(view.Scripts, Is.Empty);
                view.CurrentUrl = "https://example.com:444";
                queue.RunAll();
            }
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(Delivered(view.Scripts[0])["ok"].Value<bool>(), Is.True);
        }

        [Test]
        public void UserActivationExpiresAndRejectsBackwardsClock()
        {
            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var activation = new UserActivation(TimeSpan.FromSeconds(1), () => now);
            Assert.That(activation.IsActive, Is.False);
            activation.Notify();
            now = now.AddMilliseconds(999);
            Assert.That(activation.IsActive, Is.True);
            now = now.AddMilliseconds(2);
            Assert.That(activation.IsActive, Is.False);
            now = now.AddSeconds(-2);
            Assert.That(activation.IsActive, Is.False);
        }

        [Test]
        public void OpenExternalRequiresActivation()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var opened = 0;
            var router = Router(new BridgeOptions
            {
                AllowedOrigins = new List<string> { Origin },
                OpenExternal = _ => opened++
            });
            using (new WebViewBridge(view, router))
            {
                view.Receive(External());
                Assert.That(Delivered(view.Scripts[0])["error"]["code"].Value<string>(), Is.EqualTo("forbidden"));
                view.Activation.Notify();
                view.Receive(External());
            }
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(Delivered(view.Scripts[1])["ok"].Value<bool>(), Is.True);
        }

        [Test]
        public void CloseCommandCallsViewClose()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var router = Router(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, OnClose = view.Close });
            using (new WebViewBridge(view, router))
                view.Receive("{\"id\":\"2\",\"name\":\"close\"}");
            Assert.That(view.CloseCount, Is.EqualTo(1));
        }

        [Test]
        public void DisposeIgnoresMessagesAndPendingResults()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var pending = new TaskCompletionSource<object>();
            var router = Router();
            router.Register("wait", call => pending.Task);
            var bridge = new WebViewBridge(view, router);
            view.Receive("{\"id\":\"3\",\"name\":\"wait\"}");
            bridge.Dispose();
            bridge.Dispose();
            pending.SetResult(new { value = 1 });
            view.Receive(Hello);
            Assert.That(view.Scripts, Is.Empty);
            Assert.Catch<ObjectDisposedException>(() => bridge.SendEvent("done", null));
        }

        [Test]
        public void ResponseFromPreviousPageIsNotDelivered()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var pending = new TaskCompletionSource<object>();
            var router = Router();
            router.Register("wait", call => pending.Task);
            using (new WebViewBridge(view, router))
            {
                view.Receive("{\"id\":\"5\",\"name\":\"wait\"}");
                view.Open(Origin + "/next");
                pending.SetResult(new { value = 1 });
                view.Receive(Hello);
            }
            Assert.That(view.Scripts.Count, Is.EqualTo(1));
            Assert.That(Delivered(view.Scripts[0])["id"].Value<string>(), Is.Not.EqualTo("5"));
        }

        [Test]
        public void DisposeBeforePostedMessagePreventsHandler()
        {
            var queue = new QueueContext();
            var view = new FakeWebView { CurrentUrl = Origin };
            var bridge = new WebViewBridge(view, Router(), queue);
            view.Receive(Hello);
            bridge.Dispose();
            queue.RunAll();
            Assert.That(view.Scripts, Is.Empty);
        }

        [Test]
        public void SendEventUsesBridgeEventShape()
        {
            var view = new FakeWebView();
            using (var bridge = new WebViewBridge(view, Router()))
                bridge.SendEvent("ready", new { value = 5 });
            var message = Delivered(view.Scripts[0]);
            Assert.That(message["event"].Value<string>(), Is.EqualTo("ready"));
            Assert.That(message["payload"]["value"].Value<int>(), Is.EqualTo(5));
        }

        [Test]
        public void DeliverEscapesJavaScriptLiteralAndRoundTrips()
        {
            var original = "\"\\\n\r\t\u0001</script>\u2028\u2029";
            var script = WebScripts.Deliver(original);
            Assert.That(script, Does.StartWith("window.unityUtils&&window.unityUtils._receive(\""));
            Assert.That(script, Does.Not.Contain("</script>"));
            Assert.That(script, Does.Not.Contain("\u2028"));
            Assert.That(script, Does.Contain("\\u003c/script>"));
            Assert.That(script, Does.Contain("\\u2028"));
            var literal = script.Substring(script.IndexOf('(') + 1);
            literal = literal.Substring(0, literal.Length - 2);
            Assert.That(JValue.Parse(literal).Value<string>(), Is.EqualTo(original));
            Assert.Catch<ArgumentNullException>(() => WebScripts.Deliver(null));
        }

        [Test]
        public void CustomProtocolAnswersInItsFormatAndKeepsDefault()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var router = Router();
            router.Register("echo", call => call.Payload);
            using (var bridge = new WebViewBridge(view, router, null, new PrefixProtocol()))
            {
                view.Open(Origin + "/page");
                Assert.That(view.Scripts, Is.EqualTo(new[] { "installPrefix();" }));

                view.Receive("X:{\"id\":\"7\",\"name\":\"echo\",\"payload\":5}");
                Assert.That(view.Scripts[1], Is.EqualTo("prefixReply(7,true,5)"));

                // 기본 규격 메시지(가상 키보드 등)는 그대로 기본 규격으로 답합니다.
                view.Receive(Hello);
                Assert.That(Delivered(view.Scripts[2])["ok"].Value<bool>(), Is.True);

                view.Receive("X:{\"id\":\"8\",\"name\":\"missing\"}");
                Assert.That(view.Scripts[3], Is.EqualTo("prefixReply(8,false,not_found)"));

                bridge.SendEvent("tick", 3);
                Assert.That(view.Scripts[4], Is.EqualTo("prefixEvent(tick,3)"));
                Assert.Throws<ArgumentException>(() => bridge.SendEvent("bad name", null));
            }
        }

        [Test]
        public void ProtocolParseFailureBecomesBadRequestInThatFormat()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            using (new WebViewBridge(view, Router(), null, new PrefixProtocol()))
            {
                view.Receive("X:throw");
                view.Receive("X:{\"id\":\"9\",\"name\":\"bad name\"}");
            }
            Assert.That(view.Scripts, Is.EqualTo(new[] { "prefixReply(,false,bad_request)", "prefixReply(9,false,bad_request)" }));
        }

        [Test]
        public void CustomProtocolStillChecksOrigin()
        {
            var view = new FakeWebView { CurrentUrl = "https://example.com:444" };
            using (new WebViewBridge(view, Router(), null, new PrefixProtocol()))
                view.Receive("X:{\"id\":\"1\",\"name\":\"hello\"}");
            Assert.That(view.Scripts, Is.Empty);
        }

        [Test]
        public void ProtocolScriptFailuresAreReportedAndPageLoadContinues()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var protocol = new PrefixProtocol { FailScripts = true };
            var failures = new List<Exception>();
            var loads = 0;
            using (var bridge = new WebViewBridge(view, Router(), null, protocol))
            {
                bridge.ProtocolFailed += failures.Add;
                view.PageLoaded += _ => loads++;
                view.Open(Origin + "/page");
                view.Receive("X:{\"id\":\"1\",\"name\":\"hello\"}");
                // 기본 규격 메시지는 그대로 답합니다.
                view.Receive(Hello);
            }
            Assert.That(loads, Is.EqualTo(1), "규격이 실패해도 뒤 구독자의 로드 알림은 와야 합니다.");
            Assert.That(failures.Count, Is.EqualTo(2));
            Assert.That(view.Scripts.Count, Is.EqualTo(1));
            Assert.That(Delivered(view.Scripts[0])["ok"].Value<bool>(), Is.True);
        }

        [TestCase(null)]
        [TestCase("")]
        public void EmptyProtocolScriptsAreNotExecuted(string script)
        {
            // 응답이 없는 규격은 null이나 빈 글자를 돌려줍니다. 그대로 실행하면 죽는 웹뷰 라이브러리가 있습니다.
            var view = new FakeWebView { CurrentUrl = Origin };
            var failures = new List<Exception>();
            var protocol = new PrefixProtocol { Script = script, Silent = true };
            using (var bridge = new WebViewBridge(view, Router(), null, protocol))
            {
                bridge.ProtocolFailed += failures.Add;
                view.Receive("X:{\"id\":\"1\",\"name\":\"hello\"}");
                bridge.SendEvent("tick", null);
            }
            // 규격까지는 갔고(응답·이벤트 한 번씩) 실행만 건너뛴 것이어야 합니다.
            Assert.That(protocol.ResponseCalls, Is.EqualTo(1));
            Assert.That(protocol.EventCalls, Is.EqualTo(1));
            Assert.That(view.Scripts, Is.Empty);
            Assert.That(failures, Is.Empty);
        }

        [Test]
        public void OverLongMessageGetsDefaultBadRequestEvenWithCustomProtocol()
        {
            var view = new FakeWebView { CurrentUrl = Origin };
            var router = Router(new BridgeOptions { AllowedOrigins = new List<string> { Origin }, MaxMessageLength = 16 });
            using (new WebViewBridge(view, router, null, new PrefixProtocol()))
                view.Receive("X:{\"id\":\"1\",\"name\":\"hello\"}");
            var response = Delivered(view.Scripts[0]);
            Assert.That(response["id"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("bad_request"));
        }

        [Test]
        public void ResultThatIsNotAJsonValueBecomesInternal()
        {
            var router = Router();
            router.Register("prop", call => new JObject { ["a"] = 1 }.Property("a"));
            var json = router.HandleAsync(new BridgeContext(Origin, false), "{\"id\":\"5\",\"name\":\"prop\"}").GetAwaiter().GetResult();
            var response = JObject.Parse(json);
            Assert.That(response["id"].Value<string>(), Is.EqualTo("5"));
            Assert.That(response["error"]["code"].Value<string>(), Is.EqualTo("internal"));
        }

        // "X:" 뒤에 기본 봉투를 붙이는 시험용 규격입니다. 응답·이벤트는 읽기 쉬운 가짜 스크립트로 만듭니다.
        private sealed class PrefixProtocol : IBridgeProtocol
        {
            public bool FailScripts;
            public bool Silent;
            public string Script;
            public int ResponseCalls;
            public int EventCalls;

            public string PageScript => FailScripts ? throw new InvalidOperationException("설치 실패") : "installPrefix();";

            public BridgeRequest Parse(string message)
            {
                if (!message.StartsWith("X:", StringComparison.Ordinal))
                    return null;
                if (message == "X:throw")
                    throw new InvalidOperationException("형식 오류");
                return BridgeJson.Parse(message.Substring(2));
            }

            public string ResponseScript(BridgeResponse response) => ++ResponseCalls > 0 && Silent ? Script : FailScripts ? throw new InvalidOperationException("응답 실패") :
                "prefixReply(" + response.Id + "," + (response.Ok ? "true," + response.Result : "false," + response.ErrorCode) + ")";

            public string EventScript(string name, JToken payload) => ++EventCalls > 0 && Silent ? Script : "prefixEvent(" + name + "," + payload + ")";
        }

        [Test]
        public void ShimRoundTripsInNode()
        {
            var node = FindNode();
            if (node == null)
                Assert.Ignore("node가 PATH에 없습니다.");

            var path = Path.Combine(Path.GetTempPath(), "unityutils-webview-" + Guid.NewGuid().ToString("N") + ".js");
            try
            {
                File.WriteAllText(path, @"var assert = require('assert');
var ready = 0;
global.window = { dispatchEvent: function (event) { if (event.type === 'unityutilsready') ready++; } };
global.Event = function (type) { this.type = type; };
" + WebScripts.Shim + @"
var api = window.unityUtils;
var sent = [];
var first = api.call('first', { value: 1 });
var second = api.call('second', null);
api._post(JSON.stringify({ name: 'posted' }));
api._post(42);
assert.strictEqual(ready, 1);
" + WebScripts.Shim + @"
assert.strictEqual(window.unityUtils, api);
assert.strictEqual(ready, 1);
api._setTransport(function (text) { sent.push(JSON.parse(text)); });
assert.deepStrictEqual(sent.map(function (item) { return item.name; }), ['first', 'second', 'posted']);
assert.strictEqual(sent[0].id, '1');
var events = [];
api.on('tick', function () { throw Error('ignored'); });
var off = api.on('tick', function (payload) { events.push(payload); });
api._receive('{bad');
api._receive(JSON.stringify({ id: 'unknown', ok: true }));
api._receive(JSON.stringify({ event: 'tick', payload: 3 }));
off();
api._receive(JSON.stringify({ event: 'tick', payload: 4 }));
assert.deepStrictEqual(events, [3]);
api._receive(JSON.stringify({ id: '1', ok: true, result: 7 }));
api._receive(JSON.stringify({ id: '2', ok: false, error: { code: 'forbidden', message: 'denied' } }));
Promise.all([first.then(function (value) { assert.strictEqual(value, 7); }),
  second.then(function () { throw Error('expected rejection'); }, function (error) {
    assert.strictEqual(error.code, 'forbidden');
    assert.strictEqual(error.message, 'denied');
  })]).catch(function (error) { console.error(error); process.exitCode = 1; });
");
                var start = new ProcessStartInfo(node, "\"" + path + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var process = Process.Start(start))
                {
                    Assert.That(process.WaitForExit(10000), Is.True, "node 실행 시간이 초과되었습니다.");
                    Assert.That(process.ExitCode, Is.Zero, process.StandardError.ReadToEnd());
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void BatchOfOneScriptIsLeftAsIs()
        {
            Assert.That(WebScripts.Batch(new[] { "a();" }), Is.EqualTo("a();"));
        }

        [Test]
        public void BatchRunsScriptsInOrderAndKeepsGoingAfterAnError()
        {
            var node = FindNode();
            if (node == null)
                Assert.Ignore("node가 PATH에 없습니다.");

            var path = Path.Combine(Path.GetTempPath(), "unityutils-batch-" + Guid.NewGuid().ToString("N") + ".js");
            try
            {
                // 줄 끝 주석으로 끝나는 것, 예외를 던지는 것이 섞여도 나머지는 순서대로 실행돼야 합니다.
                File.WriteAllText(path, "var assert = require('assert'); var out = []; console.error = function () { out.push('error'); };\n" +
                    WebScripts.Batch(new[] { "out.push(1); // 주석", "throw Error('x');", "out.push(3);" }) +
                    "\nassert.deepStrictEqual(out, [1, 'error', 3]);");
                var start = new ProcessStartInfo(node, "\"" + path + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (var process = Process.Start(start))
                {
                    Assert.That(process.WaitForExit(10000), Is.True, "node 실행 시간이 초과되었습니다.");
                    Assert.That(process.ExitCode, Is.Zero, process.StandardError.ReadToEnd());
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string FindNode()
        {
            var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
            foreach (var path in paths)
            {
                var candidate = Path.Combine(path, Path.DirectorySeparatorChar == '\\' ? "node.exe" : "node");
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        private static BridgeRouter Router(BridgeOptions options = null) =>
            new BridgeRouter(options ?? new BridgeOptions { AllowedOrigins = new List<string> { Origin } });

        private static string External() => "{\"id\":\"4\",\"name\":\"openExternal\",\"payload\":{\"url\":\"https://example.com\"}}";

        private static JObject Delivered(string script)
        {
            var literal = script.Substring(script.IndexOf('(') + 1);
            literal = literal.Substring(0, literal.Length - 2);
            return JObject.Parse(JValue.Parse(literal).Value<string>());
        }

        private sealed class FakeWebView : IWebView
        {
            public string CurrentUrl { get; set; }
            public bool IsVisible { get; private set; }
            public UserActivation Activation { get; } = new UserActivation();
            public List<string> Scripts { get; } = new List<string>();
            public int CloseCount { get; private set; }
            public event Action<string> MessageReceived;
            public event Action<string> PageLoaded;
            public event Action Closed;
            public void Open(string url) { CurrentUrl = url; PageLoaded?.Invoke(url); }
            public void Show() { IsVisible = true; }
            public void Hide() { IsVisible = false; }
            public void Close() { CloseCount++; Closed?.Invoke(); }
            public void ExecuteScript(string script) { Scripts.Add(script); }
            public void Receive(string message) { MessageReceived?.Invoke(message); }
        }

        private sealed class QueueContext : SynchronizationContext
        {
            private readonly Queue<(SendOrPostCallback, object)> _queue = new Queue<(SendOrPostCallback, object)>();
            public int Count => _queue.Count;
            public override void Post(SendOrPostCallback callback, object state) => _queue.Enqueue((callback, state));
            public void RunAll()
            {
                var previous = Current;
                SetSynchronizationContext(this);
                try
                {
                    while (_queue.Count > 0)
                    {
                        var item = _queue.Dequeue();
                        item.Item1(item.Item2);
                    }
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            }
        }
    }
}
