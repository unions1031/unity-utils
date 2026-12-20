// 데스크톱 웹뷰 화면의 색이 페이지 원래 RGB와 같은지 화면을 읽어 네 점에서 재는 시험(프로젝트 색 공간에서 감마가 겹치는지 확인)
using System;
using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.WebView;

namespace UnityUtils.DevTests
{
    public class WebViewColorPlayTests
    {
        // 화면을 네 칸으로 나눠 빨강·초록·파랑·회색(128)을 칠하고, 두 번 그린 뒤 painted를 부르는 페이지
        private const string Page = @"<!doctype html><html><head><meta charset='utf-8'><style>
html,body{margin:0;height:100%;overflow:hidden}
div{position:absolute;width:50vw;height:50vh}
</style></head><body>
<div style='left:0;top:0;background:#ff0000'></div><div style='left:50vw;top:0;background:#00ff00'></div>
<div style='left:0;top:50vh;background:#0000ff'></div><div style='left:50vw;top:50vh;background:#808080'></div>
<script>
function start(){ requestAnimationFrame(function(){ requestAnimationFrame(function(){ unityUtils.call('painted'); }); }); }
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
</script></body></html>";

        private const int Tolerance = 2;

        private GameObject _root;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator ScreenPanelShowsPageColorsUnchanged()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("그래픽 장치가 없어(-nographics) 화면을 찍을 수 없습니다.");
            if (Application.isBatchMode)
                Assert.Ignore("편집기 배치 실행에서는 프레임 끝(WaitForEndOfFrame)이 오지 않아 화면을 찍을 수 없습니다. 편집기 Test Runner 창에서 돌리세요.");

            _root = new GameObject("ColorTest");
            _root.SetActive(false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var site = _root.AddComponent<LocalWebSite>();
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
            panel.DisableSandbox = true;
            var painted = false;
            panel.Bridge.Register("painted", call =>
            {
                painted = true;
                return null;
            });
            _root.SetActive(true);
            yield return null;
            if (panel.View == null)
                Assert.Ignore("이 환경에 웹뷰 라이브러리가 없습니다.");

            var end = Time.realtimeSinceStartup + 60f;
            while (!painted)
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail("페이지가 그려지지 않았습니다.");
                yield return null;
            }
            // 엔진이 그린 화면이 텍스처로 넘어올 때까지 조금 기다립니다.
            var settle = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < settle)
                yield return null;
            yield return new WaitForEndOfFrame();

            // 화면 캡처 모듈 없이 코어 API로 지금 프레임 화면을 읽습니다.
            var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            shot.Apply(false);
            try
            {
                // 화면 좌표는 아래가 0이라 위쪽 칸은 높이의 3/4입니다.
                AssertColor(shot, 0.25f, 0.75f, new Color32(255, 0, 0, 255), "빨강");
                AssertColor(shot, 0.75f, 0.75f, new Color32(0, 255, 0, 255), "초록");
                AssertColor(shot, 0.25f, 0.25f, new Color32(0, 0, 255, 255), "파랑");
                AssertColor(shot, 0.75f, 0.25f, new Color32(128, 128, 128, 255), "회색(감마가 겹치면 여기서 어긋남)");
            }
            finally
            {
                UnityEngine.Object.Destroy(shot);
            }
        }

        private static void AssertColor(Texture2D shot, float u, float v, Color32 expected, string name)
        {
            Color32 actual = shot.GetPixel(Mathf.RoundToInt(u * (shot.width - 1)), Mathf.RoundToInt(v * (shot.height - 1)));
            var message = name + ": 기대 " + expected + ", 실제 " + actual + ", 색 공간 " + QualitySettings.activeColorSpace;
            Assert.That(Math.Abs(actual.r - expected.r), Is.LessThanOrEqualTo(Tolerance), message);
            Assert.That(Math.Abs(actual.g - expected.g), Is.LessThanOrEqualTo(Tolerance), message);
            Assert.That(Math.Abs(actual.b - expected.b), Is.LessThanOrEqualTo(Tolerance), message);
        }
    }
}
