// Mac 편집기에서 덮는 방식 웹뷰(WKWebView) 어댑터 실동작 시험: 어댑터 선택, 로컬 페이지와 명령·이벤트 왕복, 글자 보존, 패널을 숨기면 웹뷰도 숨음, 정리, 다른 출처에서 되돌리기, 월드 패널 안내
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gree.UnityWebView;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.WebView;
using UnityUtils.WebView.Gree;

namespace UnityUtils.DevTests
{
    // unity-webview가 설치돼 있을 때만 컴파일됩니다(이 폴더의 asmdef). 예제 프로젝트에는 기본으로 넣지 않습니다(docs/webview-setup.md 2-1).
    [UnityPlatform(RuntimePlatform.OSXEditor)]
    public class AppleWebViewPlayTests
    {
        // 준비되면 ready → add(2,3) → sum(결과)을 부르고, ping 이벤트를 받으면 pong을, echo 이벤트를 받으면 같은 값을 echoed로 돌려주는 페이지
        private const string Page = @"<!doctype html><html><head><meta charset='utf-8'></head><body><script>
function start(){
  unityUtils.on('ping', function(p){ unityUtils.call('pong', p); });
  unityUtils.on('echo', function(p){ unityUtils.call('echoed', p); });
  unityUtils.call('ready').then(function(){ return unityUtils.call('add', { a: 2, b: 3 }); })
    .then(function(r){ return unityUtils.call('sum', { v: r.v }); });
}
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
</script></body></html>";

        private GameObject _root;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScreenPanelUsesOverlayWebViewAndRoundTrips()
        {
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out var site, out _);
            var calls = new List<string>();
            var pong = new List<string>();
            panel.Bridge.Register("ready", call => { calls.Add("ready"); return null; });
            panel.Bridge.Register("add", call => new { v = (int)call.Payload["a"] + (int)call.Payload["b"] });
            panel.Bridge.Register("sum", call => { calls.Add("sum=" + call.Payload["v"]); return null; });
            panel.Bridge.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            _root.SetActive(true);
            yield return null;
            Assert.That(panel.View, Is.InstanceOf<GreeWebView>());
            Assert.That(panel.CurrentUrl, Is.Null, "로드가 끝나기 전에는 어느 출처로도 보지 않습니다.");

            yield return WaitUntil(() => calls.Contains("sum=5"), 60, "ready → add → sum 왕복이 오지 않았습니다. 받은 것: " + string.Join(",", calls));
            Assert.That(panel.BackendName, Is.EqualTo("WKWebView"));
            Assert.That(panel.CurrentUrl, Does.StartWith(site.Origin));
            Assert.That(panel.GetComponentInChildren<PointerActivation>(), Is.Not.Null, "화면 패널에 클릭 활성화가 없습니다.");

            Assert.That(panel.SendEvent("ping", new { n = "1" }), Is.True);
            yield return WaitUntil(() => pong.Count > 0, 15, "ping 이벤트 → pong이 오지 않았습니다.");
            Assert.That(pong[0], Is.EqualTo("1"));
        }

        [UnityTest]
        public IEnumerator MessageTextSurvivesRoundTrip()
        {
            // 라이브러리가 받은 문자열에 URL 디코딩을 하므로, 값 안의 % 글자가 바뀌거나 JSON이 깨지지 않는지 봅니다.
            const string text = "a%2Fb%22c%d+e f&g=한글\"따옴표\\";
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out _, out _);
            var ready = false;
            string echoed = null;
            RegisterBasics(panel, () => ready = true);
            panel.Bridge.Register("echoed", call => { echoed = (string)call.Payload["s"]; return null; });
            _root.SetActive(true);
            yield return WaitUntil(() => ready, 60, "ready가 오지 않았습니다.");
            Assert.That(panel.SendEvent("echo", new { s = text }), Is.True);
            yield return WaitUntil(() => echoed != null, 15, "echo → echoed가 오지 않았습니다(메시지가 깨졌을 수 있음).");
            Assert.That(echoed, Is.EqualTo(text));
        }

        [UnityTest]
        public IEnumerator OverlayFollowsPanelVisibility()
        {
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out _, out var group, offCenter: true);
            var ready = false;
            RegisterBasics(panel, () => ready = true);
            _root.SetActive(true);
            yield return WaitUntil(() => ready, 60, "ready가 오지 않았습니다.");
            var view = (GreeWebView)panel.View;
            var web = FindWebViews().Single();
            yield return null;
            Assert.That(view.IsOverlayShown, Is.True, "패널이 보이면 웹뷰를 덮어야 합니다.");
            Assert.That(web.GetVisibility(), Is.True, "라이브러리 쪽에도 보임이 전달돼야 합니다.");

            // 런처는 패널을 CanvasGroup alpha로 숨깁니다. 웹뷰가 따라 숨어야 접힌 패널 위에 남지 않습니다.
            group.alpha = 0f;
            yield return null;
            yield return null;
            Assert.That(web.GetVisibility(), Is.False, "부모 CanvasGroup이 투명하면 웹뷰도 숨어야 합니다.");
            group.alpha = 1f;
            yield return null;
            yield return null;
            Assert.That(web.GetVisibility(), Is.True);

            _root.GetComponent<Canvas>().enabled = false;
            yield return null;
            yield return null;
            Assert.That(web.GetVisibility(), Is.False, "캔버스를 끄면 웹뷰도 숨어야 합니다.");
            _root.GetComponent<Canvas>().enabled = true;
            yield return null;
            yield return null;
            Assert.That(web.GetVisibility(), Is.True);

            panel.Hide();
            Assert.That(web.GetVisibility(), Is.False, "패널을 숨기면 같은 프레임에 웹뷰도 숨어야 합니다.");
            Assert.That(view.IsOverlayShown, Is.False);
            panel.Show();
            yield return null;
            yield return null;
            Assert.That(web.GetVisibility(), Is.True);

            // 숨긴 동안에도 웹 메시지는 받아야 합니다(접힌 동안 오는 알림).
            panel.Hide();
            yield return null;
            var pong = new List<string>();
            panel.Bridge.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            Assert.That(panel.SendEvent("ping", new { n = "2" }), Is.True);
            yield return WaitUntil(() => pong.Count > 0, 15, "숨긴 동안 ping → pong이 오지 않았습니다.");
        }

        [UnityTest]
        public IEnumerator DestroyingPanelRemovesHiddenWebView()
        {
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out _, out _);
            var ready = false;
            RegisterBasics(panel, () => ready = true);
            _root.SetActive(true);
            yield return WaitUntil(() => ready, 60, "ready가 오지 않았습니다.");
            Assert.That(FindWebViews().Count, Is.EqualTo(1));
            UnityEngine.Object.Destroy(_root);
            yield return null;
            yield return null;
            Assert.That(FindWebViews(), Is.Empty, "패널을 지우면 숨은 웹뷰 오브젝트도 지워져야 합니다.");
        }

        [UnityTest]
        public IEnumerator WebViewOpenedBeforeAwakeIsRemovedEvenIfNeverActivated()
        {
            // 한 번도 켜지지 않은 오브젝트는 파괴돼도 OnDestroy가 불리지 않습니다. 숨은 오브젝트가 스스로 정리해야 합니다.
            _root = new GameObject("NeverActive", typeof(RectTransform));
            _root.SetActive(false);
            var view = _root.AddComponent<GreeWebView>();
            view.Open("about:blank");
            Assert.That(FindWebViews().Count, Is.EqualTo(1));
            UnityEngine.Object.Destroy(_root);
            yield return null;
            yield return null;
            yield return null;
            Assert.That(FindWebViews(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator RestrictNavigationReturnsFromOtherOrigin()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("허용하지 않은 출처로 이동해"));
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out var site, out _);
            panel.RestrictNavigation = true;
            // 포트가 다른 두 번째 로컬 사이트는 다른 출처입니다.
            var other = new GameObject("Other Site").AddComponent<LocalWebSite>();
            other.transform.SetParent(_root.transform, false);
            other.Add("/index.html", "<!doctype html><html><body>other</body></html>");
            var ready = 0;
            RegisterBasics(panel, () => ready++);
            _root.SetActive(true);
            yield return WaitUntil(() => ready == 1, 60, "ready가 오지 않았습니다.");

            panel.View.ExecuteScript("location.href=" + Newtonsoft.Json.JsonConvert.SerializeObject(other.UrlFor("/index.html")) + ";");
            yield return WaitUntil(() => ready == 2, 30, "다른 출처로 나간 뒤 이전 페이지로 돌아오지 않았습니다.");
            Assert.That(panel.CurrentUrl, Does.StartWith(site.Origin));
            Assert.That(panel.IsPageReady, Is.True);
        }

        [UnityTest]
        public IEnumerator ProtocolWithoutResponseScriptDoesNotBreakWebView()
        {
            // 응답을 보내지 않는 규격(ResponseScript가 null)의 메시지를 받은 뒤에도 웹뷰가 살아 있어야 합니다.
            // 예전에는 null 스크립트를 그대로 넘겨 이 라이브러리의 Mac 플러그인이 죽었습니다.
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out var site, out _);
            site.Add("/quiet.html", @"<!doctype html><html><head><meta charset='utf-8'></head><body><script>
function start(){
  unityUtils.on('ping', function(p){ unityUtils.call('pong', p); });
  unityUtils._post('Q:1');
}
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
</script></body></html>");
            panel.Url = "/quiet.html";
            panel.Protocol = new QuietProtocol();
            var quiet = false;
            var pong = new List<string>();
            panel.Bridge.Register("quiet", call => { quiet = true; return null; });
            panel.Bridge.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            _root.SetActive(true);

            yield return WaitUntil(() => quiet, 60, "응답 없는 규격의 메시지가 오지 않았습니다.");
            yield return null;
            yield return null;
            Assert.That(panel.SendEvent("ping", new { n = "1" }), Is.True);
            yield return WaitUntil(() => pong.Count > 0, 15, "응답 없는 규격의 메시지 뒤에 웹뷰가 답하지 않습니다.");
        }

        // "Q:번호" 메시지를 quiet 명령으로 읽고 응답은 보내지 않는 규격입니다. 이벤트는 기본 규격 그대로입니다.
        private sealed class QuietProtocol : UnityUtils.Bridge.IBridgeProtocol
        {
            public string PageScript => null;

            public UnityUtils.Bridge.BridgeRequest Parse(string message) =>
                message.StartsWith("Q:", StringComparison.Ordinal) ? new UnityUtils.Bridge.BridgeRequest(message.Substring(2), "quiet", null) : null;

            public string ResponseScript(UnityUtils.Bridge.BridgeResponse response) => null;

            public string EventScript(string name, Newtonsoft.Json.Linq.JToken payload) => DefaultBridgeProtocol.Instance.EventScript(name, payload);
        }

        [UnityTest]
        public IEnumerator WorldPanelShowsNoticeInsteadOfOverlay()
        {
            // 오류가 아니라 경고여야 합니다. Mac 편집기에서 XR 장면을 열 때마다 오류가 나면 안 됩니다.
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("월드 공간 패널"));
            var panel = CreatePanel(RenderMode.WorldSpace, out _, out _);
            _root.SetActive(true);
            yield return WaitUntil(() => panel.transform.Find("Notice") != null, 10, "월드 패널에 안내가 뜨지 않았습니다.");
            Assert.That(panel.transform.Find("Notice").GetComponentInChildren<Text>().text, Does.Contain("월드 공간"));
            Assert.That(panel.View, Is.Null, "못 띄우는 패널에는 웹뷰를 만들지 않습니다.");
            yield return null;
            Assert.That(panel.GetComponentsInChildren<RawImage>(true), Is.Empty, "쓰지 않는 웹뷰 화면 오브젝트를 남기지 않습니다.");
            Assert.That(FindWebViews(), Is.Empty);
            LogAssert.NoUnexpectedReceived();
        }

        private static void RegisterBasics(WebViewPanel panel, Action onReady)
        {
            panel.Bridge.Register("ready", call => { onReady(); return null; });
            panel.Bridge.Register("add", call => new { v = 0 });
            panel.Bridge.Register("sum", call => null);
        }

        // 숨은 오브젝트(HideInHierarchy, DontDestroyOnLoad)에 있으므로 전체에서 찾습니다.
        private static List<WebViewObject> FindWebViews() =>
            Resources.FindObjectsOfTypeAll<WebViewObject>().Where(w => w != null && w.gameObject.scene.IsValid()).ToList();

        private WebViewPanel CreatePanel(RenderMode mode, out LocalWebSite site, out CanvasGroup group, bool offCenter = false)
        {
            _root = new GameObject("AppleWebViewTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = mode;
            _root.AddComponent<GraphicRaycaster>();
            group = _root.AddComponent<CanvasGroup>();
            if (mode == RenderMode.WorldSpace)
            {
                var rootRect = (RectTransform)_root.transform;
                rootRect.sizeDelta = new Vector2(1280f, 720f);
                rootRect.localScale = Vector3.one * 0.001f;
            }

            site = _root.AddComponent<LocalWebSite>();
            site.Add("/index.html", Page);

            var go = new GameObject("Panel", typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            var rect = (RectTransform)go.transform;
            if (offCenter)
            {
                // 오른쪽 아래에 치우친 패널(런처의 데스크톱 패널과 같은 모양)
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-20f, 20f);
                rect.sizeDelta = new Vector2(200f, 150f);
            }
            else
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            var panel = go.AddComponent<WebViewPanel>();
            panel.Site = site;
            panel.Url = "/index.html";
            return panel;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string message)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail(message);
                yield return null;
            }
        }
    }
}
