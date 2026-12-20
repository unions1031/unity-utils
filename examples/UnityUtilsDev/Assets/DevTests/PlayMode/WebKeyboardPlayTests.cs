// 가상 키보드 시험: 입력칸 포커스로 뜨고 숨기, 패널 아래 배치, 바깥 누름으로 닫기, 실제 웹뷰에 한글 입력
using System;
using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.Bridge;
using UnityUtils.WebView;

namespace UnityUtils.DevTests
{
    public class WebKeyboardPlayTests
    {
        private static readonly Vector3 HeadAt = new Vector3(0f, 1.6f, 0f);

        private GameObject _root;
        private Camera _camera;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            if (_camera != null)
                UnityEngine.Object.Destroy(_camera.gameObject);
            yield return null;
            // 엔진이 캐시 폴더를 놓을 때까지 기다립니다(다음 시험이 같은 폴더를 써서, 남아 있으면 CEF 시작이 실패함).
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator ShowsBelowOpenPanelOnFocusAndHidesOnOutsidePress()
        {
            var launcher = CreateWorld(openOnStart: false);
            var keyboard = _root.GetComponentInChildren<WebKeyboard>(true);
            Assert.That(keyboard, Is.Not.Null, "CreateWorld가 키보드를 만들어야 합니다.");
            yield return null;
            Assert.That(keyboard.IsShown, Is.False);

            yield return Focus(launcher, true, "text");
            yield return null;
            Assert.That(keyboard.IsShown, Is.False, "패널이 닫혀 있으면 포커스가 있어도 숨어 있습니다.");

            launcher.Open();
            yield return Seconds(0.6f);
            Assert.That(keyboard.IsShown, Is.True);
            var panel = launcher.PanelRoot;
            var r = panel.rect;
            var panelBottom = panel.TransformPoint(new Vector3(r.center.x, r.yMin, 0f));
            var keyRect = (RectTransform)keyboard.transform;
            var corners = new Vector3[4];
            keyRect.GetWorldCorners(corners);
            Assert.That(Mathf.Max(corners[1].y, corners[2].y), Is.LessThan(panelBottom.y), "키보드는 패널 아래에 있어야 합니다.");
            Assert.That(Vector3.Distance(corners[1], corners[2]), Is.EqualTo(0.5f).Within(0.001f), "키보드 폭은 0.5m입니다.");
            Assert.That(Vector3.Distance(HeadAt, keyRect.position), Is.LessThan(Vector3.Distance(HeadAt, panelBottom)), "키보드는 패널보다 사용자 쪽에 있습니다.");

            // 키보드 키나 웹 화면을 누르면 그대로, 그 밖을 누르면 닫힙니다.
            keyboard.NotifyPointerDown(keyboard.transform.Find("Space").gameObject);
            keyboard.NotifyPointerDown(launcher.Panel.gameObject);
            Assert.That(keyboard.IsShown, Is.True);
            keyboard.NotifyPointerDown(null);
            Assert.That(keyboard.IsShown, Is.False);
            Assert.That(keyboard.IsFocused, Is.False);

            // 웹 페이지가 포커스를 잃었다고 알려도 닫힙니다.
            yield return Focus(launcher, true, "text");
            yield return null;
            Assert.That(keyboard.IsShown, Is.True);
            yield return Focus(launcher, false, null);
            yield return null;
            Assert.That(keyboard.IsShown, Is.False);

            // 최소화하면 숨습니다.
            yield return Focus(launcher, true, "text");
            launcher.Minimize();
            yield return null;
            Assert.That(keyboard.IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator PasswordFieldSwitchesToEnglish()
        {
            var launcher = CreateWorld(openOnStart: false);
            var keyboard = _root.GetComponentInChildren<WebKeyboard>(true);
            yield return null;
            Assert.That(keyboard.IsKorean, Is.True);
            yield return Focus(launcher, true, "password");
            Assert.That(keyboard.IsKorean, Is.False, "비밀번호 칸은 영문으로 바꿉니다.");
        }

        [UnityTest]
        public IEnumerator TypesKoreanIntoRealWebInput()
        {
            var launcher = CreateWorld(openOnStart: true);
            var panel = launcher.Panel;
            panel.Url = "https://example.com/";
            panel.DisableSandbox = true; // 개발 PC의 CEF GPU 프로세스 문제(시험 장면과 같음)
            string value = null;
            panel.Bridge.Register("test.value", call =>
            {
                value = (string)call.Payload["value"];
                return null;
            });
            var loaded = false;
            panel.PageLoaded.AddListener(_ => loaded = true);
            var keyboard = _root.GetComponentInChildren<WebKeyboard>(true);
            yield return null;
            if (panel.View == null)
                Assert.Ignore("이 환경에 웹뷰 라이브러리가 없습니다.");
            yield return WaitUntil(() => loaded, 60f, "페이지가 열리지 않았습니다.");
            launcher.Open();
            yield return Seconds(0.6f);

            panel.View.ExecuteScript("document.body.innerHTML='<input id=\"t\"><button id=\"b\">b</button>';document.getElementById('t').focus();");
            yield return WaitUntil(() => keyboard.IsShown, 10f, "입력칸에 포커스가 가면 키보드가 떠야 합니다.");

            // 두벌식: ㅎ(1-4) ㅏ(1-7) ㄴ(1-1) → 한, 공백, 영문 전환 뒤 a(1-0)
            Click(keyboard, "Key 1-4");
            Click(keyboard, "Key 1-7");
            Click(keyboard, "Key 1-1");
            Click(keyboard, "Space");
            Click(keyboard, "Language");
            Click(keyboard, "Key 1-0");
            Click(keyboard, "Backspace");
            Click(keyboard, "Key 1-0");
            yield return ReadValue(panel, () => value, v => value = v);
            Assert.That(value, Is.EqualTo("한 a"));

            // 웹 화면의 다른 곳을 누르면(입력칸 포커스가 빠지면) 키보드가 닫힙니다.
            panel.View.ExecuteScript("document.getElementById('b').focus();");
            yield return WaitUntil(() => !keyboard.IsShown, 10f, "입력칸 포커스가 빠지면 키보드가 닫혀야 합니다.");
        }

        private static IEnumerator ReadValue(WebViewPanel panel, Func<string> get, Action<string> set)
        {
            set(null);
            panel.View.ExecuteScript("unityUtils.call('test.value',{value:document.getElementById('t').value});");
            yield return WaitUntil(() => get() != null, 10f, "입력칸 값을 받지 못했습니다.");
        }

        private static void Click(WebKeyboard keyboard, string key) =>
            keyboard.transform.Find(key).GetComponent<Button>().onClick.Invoke();

        private static IEnumerator Focus(WebViewLauncher launcher, bool open, string kind)
        {
            var json = "{\"id\":\"1\",\"name\":\"" + KeyboardScripts.FocusCommand + "\",\"payload\":{\"open\":" + (open ? "true" : "false") +
                       ",\"kind\":" + (kind == null ? "null" : "\"" + kind + "\"") + "}}";
            var task = launcher.Panel.Bridge.HandleAsync(new BridgeContext("https://example.com", false), json);
            while (!task.IsCompleted)
                yield return null;
            Assert.That((bool)Newtonsoft.Json.Linq.JObject.Parse(task.Result)["ok"], Is.True, task.Result);
        }

        private WebViewLauncher CreateWorld(bool openOnStart)
        {
            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            _camera.transform.SetPositionAndRotation(HeadAt, Quaternion.identity);
            var launcher = WebViewLauncher.CreateWorld();
            launcher.Head = _camera;
            launcher.Panel.OpenOnStart = openOnStart;
            _root = launcher.gameObject;
            return launcher;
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

        private static IEnumerator Seconds(float seconds)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < seconds)
                yield return null;
        }
    }
}
