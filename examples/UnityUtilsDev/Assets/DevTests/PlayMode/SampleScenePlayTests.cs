// 가져온 WebView + Bridge 샘플 장면(데스크톱·XR)을 열어 데모 동작(색·글자·Http·큐브 클릭)을 웹 페이지 쪽에서 확인
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityUtils.WebView;

namespace UnityUtils.DevTests
{
    [Category("Sample")]
    public class SampleScenePlayTests
    {
        private string _report;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var empty = SceneManager.CreateScene("Empty" + UnityEngine.Random.Range(0, 1 << 20));
            SceneManager.SetActiveScene(empty);
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != empty)
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator SampleDemoWorks([Values("WebViewDesktop", "WebViewXR")] string sceneName)
        {
            // XR 장면은 헤드셋이 없으면 XR 시작 경고를 남깁니다. 데모 동작만 봅니다.
            LogAssert.ignoreFailingMessages = true;
            var path = AssetDatabase.FindAssets(sceneName + " t:Scene", new[] { "Assets/Samples" })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("/" + sceneName + ".unity"));
            if (path == null)
                Assert.Ignore("샘플을 가져오지 않았습니다(메뉴 UnityUtils/패키지 내용/2).");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));

            // 샘플도 런처 프리팹으로 패널을 여닫습니다. 페이지는 패널이 숨어 있어도 시작할 때 열립니다.
            var launcher = UnityEngine.Object.FindFirstObjectByType<WebViewLauncher>();
            Assert.That(launcher, Is.Not.Null, "샘플 장면에 런처가 없습니다.");
            var panel = launcher.Panel;
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.DisableSandbox, Is.True, "샘플 장면은 편집기 Play의 CEF GPU 프로세스 문제 때문에 샌드박스를 꺼 둡니다.");
            panel.Bridge.Register("test.report", call => { _report = (string)call.Payload["v"]; return null; });
            var cube = GameObject.Find("Cube");
            var label = GameObject.Find("Label").GetComponent<TextMesh>();
            yield return null;
            yield return null;
            // 웹뷰 라이브러리가 없거나, 덮는 방식 웹뷰(Mac)라 월드 패널을 못 띄우는 환경입니다.
            if (panel.View == null)
                Assert.Ignore("이 환경에서는 이 장면의 웹뷰를 띄울 수 없습니다.");

            yield return Report(panel, "document.getElementById('statusText').textContent", v => v.StartsWith("Unity 연결됨"), 60, "페이지가 Unity와 연결되지 않았습니다.");
            StringAssert.Contains(panel.BackendName, _report);

            Run(panel, "document.querySelectorAll('.swatch')[3].click();");
            yield return Wait(() => Close(cube.GetComponent<Renderer>().material.color, new Color(1f, 0.42f, 0.42f)), 10, "큐브 색이 바뀌지 않았습니다.");

            Run(panel, "document.getElementById('text').value='시험 글자';document.getElementById('send').click();");
            yield return Wait(() => label.text == "시험 글자", 10, "3D 글자가 바뀌지 않았습니다.");

            Run(panel, "document.getElementById('fetch').click();");
            yield return Report(panel, "document.getElementById('httpMeta').textContent+'|'+document.querySelectorAll('#items li').length",
                v => v.StartsWith("상태 200"), 15, "Http 결과가 페이지에 오지 않았습니다.");
            StringAssert.EndsWith("|6", _report);

            ExecuteEvents.Execute<IPointerClickHandler>(cube, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute<IPointerClickHandler>(cube, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return Report(panel, "document.getElementById('count').firstChild.textContent", v => v == "2", 10, "큐브 클릭 수가 페이지에 오지 않았습니다.");

            launcher.Open();
            yield return Wait(() => launcher.IsOpen, 5, "런처로 패널이 열리지 않았습니다.");
            yield return new WaitForSecondsRealtime(1f); // 런처 자리에서 커지는 열기 동작(0.4초)이 끝날 때까지
            Assert.That(PanelHidesCube(launcher, cube), Is.False, "열린 패널이 큐브를 가립니다.");
        }

        // 큐브 가운데가 머리 카메라에서 볼 때 열린 패널 사각형 안에 들어가는지 봅니다(화면 패널은 카메라 없이 화면 좌표).
        private static bool PanelHidesCube(WebViewLauncher launcher, GameObject cube)
        {
            var camera = launcher.HeadCamera();
            var point = camera.WorldToScreenPoint(cube.transform.position);
            var rect = (RectTransform)launcher.Panel.transform;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : camera;
            return point.z > 0f && RectTransformUtility.RectangleContainsScreenPoint(rect, point, eventCamera);
        }

        private static void Run(WebViewPanel panel, string script) => panel.View.ExecuteScript(script);

        // 페이지의 JS 식 값을 test.report로 받아 조건이 맞을 때까지 1초마다 다시 묻습니다.
        private IEnumerator Report(WebViewPanel panel, string expression, Func<string, bool> done, float seconds, string message)
        {
            var end = Time.realtimeSinceStartup + seconds;
            var next = 0f;
            _report = null;
            while (_report == null || !done(_report))
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail(message + " 마지막 값: " + (_report ?? "없음"));
                if (panel.IsPageReady && Time.realtimeSinceStartup >= next)
                {
                    next = Time.realtimeSinceStartup + 1f;
                    Run(panel, "window.unityUtils&&unityUtils.call('test.report',{v:String(" + expression + ")});");
                }
                yield return null;
            }
        }

        private static IEnumerator Wait(Func<bool> condition, float seconds, string message)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail(message);
                yield return null;
            }
        }

        private static bool Close(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;
    }
}
#endif
