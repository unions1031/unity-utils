// UWB 어댑터 실동작 시험: 로컬 페이지와 Bridge 왕복, 이벤트, 패널 클릭 → 사용자 활성화, 응답 없는 규격, 웹뷰 두 개 동시 실행
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.Bridge;
using UnityUtils.WebView;
using UnityUtils.WebView.Uwb;
using VoltstroStudios.UnityWebBrowser;
using VoltstroStudios.UnityWebBrowser.Communication;
using VoltstroStudios.UnityWebBrowser.Communication.Pipes;
using VoltstroStudios.UnityWebBrowser.Core.Engines;
using VoltstroStudios.UnityWebBrowser.Input;

namespace UnityUtils.DevTests
{
    [UnityPlatform(RuntimePlatform.WindowsEditor)]
    public class UwbWebViewPlayTests
    {
        // 페이지: 준비되면 hello를 부르고 결과를 echo로 돌려보냄, ping 이벤트를 받으면 pong 호출, 화면 전체 버튼을 누르면 clicked 호출
        private const string Page = @"<!doctype html><html><head><meta charset='utf-8'>
<style>html,body{margin:0;height:100%}button{width:100%;height:100%;font-size:40px}</style></head>
<body><button id='b'>click</button><script>
function start(){
  unityUtils.on('ping', function(p){ unityUtils.call('pong', p); });
  document.getElementById('b').addEventListener('click', function(){ unityUtils.call('clicked', {}); });
  document.addEventListener('mousedown', function(e){ unityUtils.call('probe', { x: e.clientX, y: e.clientY }); });
  unityUtils.call('hello').then(function(r){ return unityUtils.call('echo', { version: r.version }); });
}
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
</script></body></html>";

        private HttpListener _listener;
        private string _origin;
        private GameObject _root;
        private readonly List<string> _trace = new List<string>(); // 실패 원인 확인용: 웹뷰별 로드 완료·수신 메시지

        [SetUp]
        public void StartServer()
        {
            _trace.Clear();
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            _origin = "http://localhost:" + port;
            _listener = new HttpListener();
            _listener.Prefixes.Add(_origin + "/");
            _listener.Start();
            Task.Run(async () =>
            {
                while (_listener.IsListening)
                {
                    HttpListenerContext context;
                    try { context = await _listener.GetContextAsync(); }
                    catch (Exception) { return; }
                    var body = Encoding.UTF8.GetBytes(Page);
                    context.Response.ContentType = "text/html; charset=utf-8";
                    context.Response.OutputStream.Write(body, 0, body.Length);
                    context.Response.Close();
                }
            });
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _listener.Close();
            // 엔진 프로세스가 캐시 폴더를 놓을 때까지 기다립니다. 바로 다음 시험이 같은 폴더로 엔진을 띄우면 CEF가 시작하지 못합니다.
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator BridgeRoundTripEventAndClickActivation()
        {
            // 화면 전체를 덮는 오버레이 캔버스 + RawImage + UWB(입력 없는 Basic) + 어댑터 + 포인터 입력
            _root = new GameObject("WebViewTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _root.AddComponent<GraphicRaycaster>();

            var view = CreatePanel(Vector2.zero, Vector2.one, "Pipes Communication Layer");
            var panel = view.gameObject;
            var input = panel.AddComponent<UwbPointerInput>();
            _root.SetActive(true);

            var echo = new List<string>();
            var pong = new List<string>();
            var clicked = new List<bool>();
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { _origin }, Version = "9.9.9" });
            router.Register("echo", call => { echo.Add((string)call.Payload["version"]); return null; });
            router.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            router.Register("clicked", call => { clicked.Add(call.Context.UserActivated); return null; });
            router.Register("probe", call => null); // 페이지가 받은 마우스 눌림(실패하면 추적에 남아 어디서 끊겼는지 보임)
            using var bridge = new WebViewBridge(view, router);
            Trace(view, "V");

            view.Open(_origin + "/");

            yield return WaitUntil(() => echo.Count > 0, 60, "hello → echo 왕복이 오지 않았습니다.");
            Assert.That(echo[0], Is.EqualTo("9.9.9"));
            Assert.That(view.CurrentUrl, Does.StartWith(_origin));

            bridge.SendEvent("ping", new { n = "1" });
            yield return WaitUntil(() => pong.Count > 0, 15, "ping 이벤트 → pong 호출이 오지 않았습니다.");
            Assert.That(pong[0], Is.EqualTo("1"));

            // 엔진을 새로 띄운 뒤 첫 페이지는 로드 직후의 첫 클릭을 버립니다(Windows에서 조건별로 반복해 첫 로드에서만 확인).
            // 사람이 누를 수 없는 짧은 틈이라 패키지는 그대로 두고 시험만 잠시 기다립니다.
            yield return new WaitForSecondsRealtime(1f);

            // 패널 가운데를 포인터로 눌렀다 뗌 → 페이지 버튼 클릭 → clicked(사용자 활성화 true)
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            eventSystem.transform.SetParent(_root.transform, false);
            var data = new PointerEventData(EventSystem.current)
            {
                position = new Vector2(Screen.width / 2f, Screen.height / 2f),
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
            };
            ExecuteEvents.Execute<IPointerDownHandler>(panel, data, ExecuteEvents.pointerDownHandler);
            yield return null;
            ExecuteEvents.Execute<IPointerUpHandler>(panel, data, ExecuteEvents.pointerUpHandler);
            yield return WaitUntil(() => clicked.Count > 0, 15, "패널 클릭이 페이지 버튼까지 전달되지 않았습니다.");
            Assert.That(clicked[0], Is.True, "클릭 직후 요청이 사용자 활성화로 판정되지 않았습니다.");
            Assert.That(input, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator ProtocolWithoutResponseScriptDoesNotBreakWebView()
        {
            // 응답을 보내지 않는 규격(ResponseScript가 null)의 메시지를 받은 뒤에도 웹뷰가 답해야 합니다.
            // Mac 웹뷰는 예전에 null 스크립트를 받아 죽었습니다. 이 웹뷰에서도 같은 길이 문제없는지 봅니다.
            _root = new GameObject("WebViewTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var view = CreatePanel(Vector2.zero, Vector2.one, "Pipes Communication Layer");
            _root.SetActive(true);

            var echo = new List<string>();
            var pong = new List<string>();
            var quiet = false;
            var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { _origin }, Version = "9.9.9" });
            router.Register("echo", call => { echo.Add((string)call.Payload["version"]); return null; });
            router.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            router.Register("quiet", call => { quiet = true; return null; });
            using var bridge = new WebViewBridge(view, router, null, new QuietProtocol());
            var failures = new List<Exception>();
            bridge.ProtocolFailed += failures.Add;
            Trace(view, "V");

            view.Open(_origin + "/");

            // 규격이 읽지 못한 메시지는 기본 규격으로 처리되므로 페이지의 hello → echo는 그대로 옵니다.
            yield return WaitUntil(() => echo.Count > 0, 60, "hello → echo 왕복이 오지 않았습니다.");

            view.ExecuteScript("unityUtils._post('Q:1');");
            yield return WaitUntil(() => quiet, 15, "응답 없는 규격의 메시지가 오지 않았습니다.");
            yield return null;
            yield return null;

            bridge.SendEvent("ping", new { n = "1" });
            yield return WaitUntil(() => pong.Count > 0, 15, "응답 없는 규격의 메시지 뒤에 웹뷰가 답하지 않습니다.");
            Assert.That(pong[0], Is.EqualTo("1"));
            Assert.That(failures, Is.Empty, "규격 처리에서 예외가 났습니다.");
        }

        // "Q:번호" 메시지를 quiet 명령으로 읽고 응답은 보내지 않는 규격입니다. 이벤트는 기본 규격 그대로입니다.
        private sealed class QuietProtocol : IBridgeProtocol
        {
            public string PageScript => null;

            public BridgeRequest Parse(string message) =>
                message.StartsWith("Q:", StringComparison.Ordinal) ? new BridgeRequest(message.Substring(2), "quiet", null) : null;

            public string ResponseScript(BridgeResponse response) => null;

            public string EventScript(string name, Newtonsoft.Json.Linq.JToken payload) => DefaultBridgeProtocol.Instance.EventScript(name, payload);
        }

        [UnityTest]
        public IEnumerator TwoWebViewsWithSharedPipesAssetBothConnect() => TwoWebViewsBothConnect("Pipes Communication Layer");

        [UnityTest]
        public IEnumerator TwoWebViewsWithSharedTcpAssetBothConnect() => TwoWebViewsBothConnect("TCP Communication Layer");

        // 두 패널이 같은 통신 에셋(Resources 원본)을 쓰더라도 어댑터가 채널·캐시를 나눠 둘 다 연결되어야 합니다.
        private IEnumerator TwoWebViewsBothConnect(string channelAsset)
        {
            _root = new GameObject("WebViewTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var left = CreatePanel(Vector2.zero, new Vector2(0.5f, 1f), channelAsset);
            var right = CreatePanel(new Vector2(0.5f, 0f), Vector2.one, channelAsset);
            _root.SetActive(true);

            var versions = new List<string>();
            var bridges = new List<WebViewBridge>();
            foreach (var view in new[] { left, right })
            {
                Trace(view, view == left ? "L" : "R");
                var router = new BridgeRouter(new BridgeOptions { AllowedOrigins = new List<string> { _origin }, Version = "9.9.9" });
                router.Register("echo", call => { versions.Add((string)call.Payload["version"]); return null; });
                router.Register("pong", call => null);
                router.Register("clicked", call => null);
                bridges.Add(new WebViewBridge(view, router));
                view.Open(_origin + "/");
            }
            try
            {
                var end = Time.realtimeSinceStartup + 30f;
                while (versions.Count < 2 && Time.realtimeSinceStartup < end)
                    yield return null;
                Assert.That(versions.Count, Is.EqualTo(2),
                    $"두 웹뷰가 모두 hello → echo 왕복을 마치지 못했습니다. 왼쪽 주소={left.CurrentUrl ?? "없음"}, 오른쪽 주소={right.CurrentUrl ?? "없음"}\n" + string.Join("\n", _trace));
            }
            finally
            {
                foreach (var bridge in bridges)
                    bridge.Dispose();
            }
            Assert.That(versions, Is.EqualTo(new[] { "9.9.9", "9.9.9" }));
        }

        // 같은 앱을 하나 더 켜면 두 앱이 같은 캐시 폴더를 써서 두 번째 엔진이 시작하지 못했습니다.
        [UnityTest]
        public IEnumerator UsesNextCacheFolderWhenAnotherAppHoldsFirst()
        {
            var folder = System.IO.Path.Combine(VoltstroStudios.UnityWebBrowser.Helper.WebBrowserUtils.GetAdditionFilesDirectory(), "UWBCache");
            using (new System.IO.FileStream(folder + ".lock", System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
            {
                _root = new GameObject("WebViewTest", typeof(Canvas));
                _root.SetActive(false);
                var view = CreatePanel(Vector2.zero, Vector2.one, "Pipes Communication Layer");
                _root.SetActive(true);
                Assert.That(view.Browser.browserClient.CachePath?.FullName, Is.EqualTo(folder + "-2"));
                var loaded = false;
                view.PageLoaded += url => loaded |= url.StartsWith(_origin, StringComparison.Ordinal);
                Trace(view, "V");
                view.Open(_origin + "/");
                yield return WaitUntil(() => loaded, 60, "나눈 캐시 폴더로 페이지가 열리지 않았습니다.");
            }
        }

        // 엔진이 연결되기 전에 웹뷰를 없애면 UWB의 파이프 대기가 풀리지 않아, 앱을 꺼도 프로세스가 끝나지 않았습니다.
        [UnityTest]
        public IEnumerator DestroyBeforeConnectReleasesPipeListener()
        {
            _root = new GameObject("Uwb Release Test", typeof(Canvas));
            _root.SetActive(false);
            var view = CreatePanel(Vector2.zero, Vector2.one, "Pipes Communication Layer");
            _root.SetActive(true);
            var client = view.Browser.browserClient;
            var end = Time.realtimeSinceStartup + 20f;
            while (!client.HasInitialized && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(client.HasInitialized, Is.True);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(client.IsConnected, Is.False, "엔진이 이미 연결돼 이 시험의 조건이 아닙니다.");
            var pipe = ((PipesCommunicationLayer)client.communicationLayer).outPipeName;

            UnityEngine.Object.DestroyImmediate(_root);
            yield return new WaitForSecondsRealtime(0.3f);

            Assert.That(client.HasDisposed, Is.True);
            using (var probe = new System.IO.Pipes.NamedPipeClientStream(".", pipe, System.IO.Pipes.PipeDirection.InOut))
                Assert.That(() => probe.Connect(200), Throws.Exception, "정리한 뒤에도 파이프가 연결을 기다리고 있습니다.");
        }

        /// <summary>_root 아래에 앵커 범위를 채우는 RawImage + UWB(Basic) + 어댑터 패널을 만듭니다(_root는 꺼진 상태로 호출).</summary>
        private UwbWebView CreatePanel(Vector2 anchorMin, Vector2 anchorMax, string channelAsset)
        {
            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(_root.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            panel.AddComponent<RawImage>();
            var basic = panel.AddComponent<WebBrowserUIBasic>();
            basic.browserClient.engine = Resources.Load<Engine>("Cef Engine Configuration");
            // 원본 에셋을 그대로 넣습니다. 파이프 이름·포트는 UwbWebView가 웹뷰마다 나눕니다.
            basic.browserClient.communicationLayer = Resources.Load<CommunicationLayer>(channelAsset);
            basic.browserClient.initialUrl = "about:blank";
            basic.browserClient.noSandbox = true;
            basic.inputHandler = Resources.Load<WebBrowserInputHandler>("Old Input Handler");
            Assert.That(basic.browserClient.engine, Is.Not.Null, "CEF 엔진 설정 에셋을 찾지 못했습니다.");
            Assert.That(basic.browserClient.communicationLayer, Is.Not.Null, "통신 계층 에셋을 찾지 못했습니다.");
            return panel.AddComponent<UwbWebView>();
        }

        private void Trace(UwbWebView view, string side)
        {
            view.PageLoaded += url => _trace.Add($"{side}:load {url} t={Time.realtimeSinceStartup:F1}");
            view.MessageReceived += msg => _trace.Add($"{side}:msg {msg} t={Time.realtimeSinceStartup:F1}");
        }

        private IEnumerator WaitUntil(Func<bool> condition, float seconds, string message)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail(message + "\n" + string.Join("\n", _trace));
                yield return null;
            }
        }
    }
}
