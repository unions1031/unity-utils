// WebViewPanel·LocalWebSite 실동작 시험: 로컬 사이트 페이지와 명령·이벤트 왕복, 월드 패널 입력 구성, Http로 로컬 JSON 받기, 엔진 종료 안내
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityUtils.Http;
using VoltstroStudios.UnityWebBrowser.Core;
using UnityUtils.WebView;
using UnityUtils.WebView.Uwb;

namespace UnityUtils.DevTests
{
    public class WebViewPanelPlayTests
    {
        // 준비되면 ready → add(2,3) → sum(결과)을 부르고, ping 이벤트를 받으면 pong을 부르는 페이지
        private const string Page = @"<!doctype html><html><head><meta charset='utf-8'></head><body><script>
function start(){
  unityUtils.on('ping', function(p){ unityUtils.call('pong', p); });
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
            // 엔진이 캐시 폴더를 놓을 때까지 기다립니다(다음 시험이 같은 폴더를 씀).
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator ScreenPanelOpensLocalSiteAndRoundTrips()
        {
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out var site);
            var calls = new List<string>();
            var pong = new List<string>();
            panel.Bridge.Register("ready", call => { calls.Add("ready"); return null; });
            panel.Bridge.Register("add", call => new { v = (int)call.Payload["a"] + (int)call.Payload["b"] });
            panel.Bridge.Register("sum", call => { calls.Add("sum=" + call.Payload["v"]); return null; });
            panel.Bridge.Register("pong", call => { pong.Add((string)call.Payload["n"]); return null; });
            Assert.That(panel.SendEvent("ping", new { n = "0" }), Is.False, "준비 전 이벤트는 버려야 합니다.");
            _root.SetActive(true);
            yield return null;
            if (panel.View == null)
                Assert.Ignore("이 환경에 웹뷰 라이브러리가 없습니다.");

            yield return WaitUntil(() => calls.Contains("sum=5"), 60, "ready → add → sum 왕복이 오지 않았습니다. 받은 것: " + string.Join(",", calls));
            Assert.That(panel.CurrentUrl, Does.StartWith(site.Origin));
            Assert.That(panel.BackendName, Is.Not.Null);
            Assert.That(panel.GetComponentInChildren<PointerActivation>(), Is.Not.Null, "화면 패널에 클릭 활성화가 없습니다.");

            Assert.That(panel.SendEvent("ping", new { n = "1" }), Is.True);
            yield return WaitUntil(() => pong.Count > 0, 15, "ping 이벤트 → pong이 오지 않았습니다.");
            Assert.That(pong[0], Is.EqualTo("1"));
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator WorldPanelUsesRayInputAndXriRaycaster()
        {
            var panel = CreatePanel(RenderMode.WorldSpace, out _);
            var ready = false;
            panel.Bridge.Register("ready", call => { ready = true; return null; });
            panel.Bridge.Register("add", call => new { v = 0 });
            panel.Bridge.Register("sum", call => null);
            panel.Bridge.Register("pong", call => null);
            _root.SetActive(true);

            yield return WaitUntil(() => ready, 60, "월드 패널에서 ready가 오지 않았습니다.");
            Assert.That(panel.GetComponentInChildren<UwbPointerInput>(), Is.Not.Null, "월드 패널에 레이 입력이 없습니다.");
            Assert.That(_root.GetComponent<TrackedDeviceGraphicRaycaster>(), Is.Not.Null, "XRI 레이캐스터가 붙지 않았습니다.");
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator EngineExitTurnsOffWebViewAndShowsNotice()
        {
            // 샌드박스 GPU 프로세스 문제로 엔진이 죽는 경우를, 이 시험이 띄운 엔진 프로세스를 직접 끝내 재현합니다.
            LogAssert.ignoreFailingMessages = true;
            var panel = CreatePanel(RenderMode.ScreenSpaceOverlay, out _);
            var ready = false;
            panel.Bridge.Register("ready", call => { ready = true; return null; });
            panel.Bridge.Register("add", call => new { v = 0 });
            panel.Bridge.Register("sum", call => null);
            panel.Bridge.Register("pong", call => null);
            _root.SetActive(true);
            yield return WaitUntil(() => ready, 60, "ready가 오지 않았습니다.");

            var view = (UwbWebView)panel.View;
            var process = EngineProcessOf(view.Browser.browserClient);
            Assert.That(process, Is.Not.Null, "엔진 프로세스를 찾지 못했습니다(UWB 내부 구조 변경?).");
            process.GetType().GetMethod("KillProcess").Invoke(process, null);

            yield return WaitUntil(() => !view.gameObject.activeSelf, 5, "엔진이 죽은 뒤 웹뷰가 꺼지지 않았습니다.");
            var notice = panel.transform.Find("Notice");
            Assert.That(notice, Is.Not.Null, "안내 문구가 뜨지 않았습니다.");
            StringAssert.Contains("웹 엔진(UWB)이 종료", notice.GetComponentInChildren<Text>().text);
            Assert.That(panel.IsPageReady, Is.False);
            Assert.That(panel.SendEvent("ping", new { n = "x" }), Is.False);

            // 죽은 엔진을 정리할 때 UWB가 남기는 오류 로그도 이 시험 안에서 받습니다(정리 단계에서는 실패로 잡힘).
            UnityEngine.Object.Destroy(_root);
            _root = null;
            yield return null;
        }

        // UWB 내부 프로세스 래퍼(IProcess)입니다. 이 시험이 띄운 엔진만 끝내려고 이름으로 찾지 않습니다.
        private static object EngineProcessOf(WebBrowserClient client)
        {
            var engine = typeof(WebBrowserClient).GetField("engineProcess", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(client);
            return engine?.GetType().GetField("processHandle", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(engine);
        }

        [UnityTest]
        public IEnumerator HttpGetsJsonFromLocalSite()
        {
            // 샘플의 Http 버튼과 같은 경로: Unity Http 모듈로 127.0.0.1 사이트의 JSON을 받습니다.
            _root = new GameObject("SiteOnly");
            var site = _root.AddComponent<LocalWebSite>();
            site.Add("/data/info.json", "{\"name\":\"unity-utils\"}");
            var task = Http.Http.GetAsync(site.UrlFor("/data/info.json"));
            yield return WaitUntil(() => task.IsCompleted, 15, "Http 요청이 끝나지 않았습니다.");
            Assert.That(task.Exception, Is.Null, task.Exception?.ToString());
            Assert.That(task.Result.StatusCode, Is.EqualTo(200));
            Assert.That(task.Result.Text, Is.EqualTo("{\"name\":\"unity-utils\"}"));
        }

        // _root(꺼짐) 아래 캔버스 + 사이트 + 패널을 만듭니다. 시험이 명령을 등록한 뒤 _root를 켭니다.
        private WebViewPanel CreatePanel(RenderMode mode, out LocalWebSite site)
        {
            _root = new GameObject("PanelTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = mode;
            _root.AddComponent<GraphicRaycaster>();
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
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var panel = go.AddComponent<WebViewPanel>();
            panel.Site = site;
            panel.Url = "/index.html";
            panel.DisableSandbox = true; // 개발 PC의 CEF GPU 프로세스 문제(시험 장면과 같음)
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
