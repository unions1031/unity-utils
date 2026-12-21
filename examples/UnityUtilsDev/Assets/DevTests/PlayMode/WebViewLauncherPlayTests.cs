// WebViewLauncher 시험: 배치 계산, XR 런처·패널 열기·최소화·늦게 따라오기, 데스크톱 플로팅 버튼
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.WebView;

namespace UnityUtils.DevTests
{
    public class WebViewLauncherPlayTests
    {
        private static readonly Vector3 HeadAt = new Vector3(0f, 1.6f, 0f);

        private GameObject _root;
        private Camera _camera;
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            if (_camera != null)
                UnityEngine.Object.Destroy(_camera.gameObject);
            FakeBackend.Enabled = false;
            foreach (var made in _made)
                UnityEngine.Object.Destroy(made);
            _made.Clear();
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        [Test]
        public void LayoutDirectionsFollowYawRightPitchUp()
        {
            AssertNear(LauncherLayout.Direction(0f, 0f, 0f, 0f), Vector3.forward);
            AssertNear(LauncherLayout.Direction(0f, 0f, 90f, 0f), Vector3.right);
            AssertNear(LauncherLayout.Direction(90f, 0f, 0f, 0f), Vector3.right);
            AssertNear(LauncherLayout.Direction(0f, 0f, 0f, 90f), Vector3.up);
            Assert.That(LauncherLayout.Yaw(Vector3.right), Is.EqualTo(90f).Within(0.01f));
            Assert.That(LauncherLayout.Pitch(new Vector3(0f, -1f, 1f)), Is.EqualTo(-45f).Within(0.01f));
        }

        [Test]
        public void LauncherFollowsOnlyPastThresholds()
        {
            // 런처가 오른쪽(24°)이면 오른쪽으로 34° 넘게, 왼쪽으로 20° 넘게 돌 때만 따라옵니다.
            Assert.That(LauncherLayout.ShouldFollow(24f, 20f, 10f, 0f, 30f), Is.False);
            Assert.That(LauncherLayout.ShouldFollow(24f, 20f, 10f, 0f, 35f), Is.True);
            Assert.That(LauncherLayout.ShouldFollow(24f, 20f, 10f, 0f, -15f), Is.False);
            Assert.That(LauncherLayout.ShouldFollow(24f, 20f, 10f, 0f, -21f), Is.True);
            Assert.That(LauncherLayout.ShouldFollow(-24f, 20f, 10f, 0f, 21f), Is.True);
            Assert.That(LauncherLayout.ShouldFollow(24f, 20f, 10f, 350f, 10f), Is.False, "360° 경계를 넘어도 각도 차이로 봐야 합니다.");
        }

        [Test]
        public void PanelPoseFacesHeadWithoutRoll()
        {
            var pose = LauncherLayout.PanelPose(HeadAt, 0f, 0f, 26f, -2f, 1.1f);
            Assert.That(Vector3.Distance(pose.position, HeadAt), Is.EqualTo(1.1f).Within(0.001f));
            Assert.That(pose.position.x, Is.GreaterThan(0.4f), "패널은 시선 오른쪽에 열려야 합니다.");
            AssertNear(pose.forward, (pose.position - HeadAt).normalized);
            Assert.That(Vector3.Dot(pose.right, Vector3.up), Is.EqualTo(0f).Within(0.001f), "패널이 옆으로 기울면 안 됩니다.");
        }

        [UnityTest]
        public IEnumerator WorldLauncherOpensPanelInFrontAndMinimizes()
        {
            var launcher = CreateWorld();
            var panelCanvas = (RectTransform)_root.transform.Find("Panel");
            var group = panelCanvas.GetComponent<CanvasGroup>();
            var launcherCanvas = _root.transform.Find("Launcher");
            yield return null;
            yield return null;

            Assert.That(panelCanvas.sizeDelta, Is.EqualTo(new Vector2(640f, 960f)));
            Assert.That(panelCanvas.localScale.x * 640f, Is.EqualTo(0.5f).Within(0.0001f), "패널 폭은 0.5m여야 합니다.");
            Assert.That(((RectTransform)launcher.Panel.transform).rect.size, Is.EqualTo(new Vector2(608f, 928f)), "웹 화면은 16 테두리 안 608×928이어야 합니다.");
            Assert.That(group.alpha, Is.EqualTo(0f), "처음에는 패널이 숨어 있어야 합니다.");
            Assert.That(launcherCanvas.gameObject.activeSelf, Is.True, "머리 카메라가 있으면 런처가 보여야 합니다.");
            AssertNear(launcherCanvas.position, HeadAt + LauncherLayout.Direction(0f, 0f, 24f, -22f) * 0.8f, 0.01f);
            Assert.That(((RectTransform)launcherCanvas).rect.width * launcherCanvas.localScale.x, Is.EqualTo(0.14f).Within(0.0001f));

            launcherCanvas.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True);
            Assert.That(launcherCanvas.gameObject.activeSelf, Is.False, "열리는 동안 런처는 숨어야 합니다.");
            Assert.That(group.blocksRaycasts, Is.False, "커지는 동안에는 입력을 받지 않아야 합니다.");
            yield return Seconds(0.6f);
            AssertNear(panelCanvas.position, HeadAt + LauncherLayout.Direction(0f, 0f, 26f, 0f) * 1.1f, 0.01f);
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(group.blocksRaycasts, Is.True);

            // 열린 패널은 고개를 돌려도 그 자리에 머뭅니다.
            var openedAt = panelCanvas.position;
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return Seconds(0.5f);
            AssertNear(panelCanvas.position, openedAt, 0.001f);

            // 웹 페이지의 close(=Close())는 최소화입니다. 런처는 지금 시선 기준으로 다시 나타납니다.
            var closed = 0;
            launcher.Panel.Closed.AddListener(() => closed++);
            launcher.Panel.Close();
            yield return Seconds(0.6f);
            Assert.That(launcher.IsOpen, Is.False);
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(group.alpha, Is.EqualTo(0f));
            Assert.That(launcherCanvas.gameObject.activeSelf, Is.True);
            AssertNear(launcherCanvas.position, HeadAt + LauncherLayout.Direction(90f, 0f, 24f, -22f) * 0.8f, 0.02f);
        }

        [UnityTest]
        public IEnumerator WorldOpenMinimizeCycleDoesNotDrift()
        {
            var launcher = CreateWorld();
            var launcherCanvas = _root.transform.Find("Launcher");
            var panelCanvas = _root.transform.Find("Panel");
            yield return null;
            var start = launcherCanvas.position;
            for (var i = 0; i < 3; i++)
            {
                // 런처를 보느라 오른쪽으로 고개를 돌린 채 엽니다. 패널은 런처 기준 방향의 오른쪽 앞에 열려야 합니다.
                _camera.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
                yield return null;
                launcher.Open();
                yield return Seconds(0.6f);
                AssertNear(panelCanvas.position, HeadAt + LauncherLayout.Direction(0f, 0f, 26f, 0f) * 1.1f, 0.01f);
                // 패널을 보느라 더 돌린 채 최소화해도 런처는 원래 자리로 돌아가야 합니다.
                _camera.transform.rotation = Quaternion.Euler(0f, 26f, 0f);
                yield return null;
                launcher.Minimize();
                yield return Seconds(0.6f);
                AssertNear(launcherCanvas.position, start, 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator WorldLauncherFollowsLazily()
        {
            CreateWorld();
            var launcherCanvas = _root.transform.Find("Launcher");
            yield return null;
            var start = launcherCanvas.position;

            // 조금 돌리면(오른쪽 15°, 왼쪽 15°) 따라오지 않습니다.
            _camera.transform.rotation = Quaternion.Euler(0f, 15f, 0f);
            yield return Seconds(0.5f);
            AssertNear(launcherCanvas.position, start, 0.001f);
            _camera.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            yield return Seconds(0.5f);
            AssertNear(launcherCanvas.position, start, 0.001f);

            // 크게 돌리면 바로 붙지 않고 늦게 따라와 시선 기준 자리에 멈춥니다.
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return null;
            yield return null;
            var expected = HeadAt + LauncherLayout.Direction(90f, 0f, 24f, -22f) * 0.8f;
            Assert.That(Vector3.Distance(launcherCanvas.position, expected), Is.GreaterThan(0.2f), "런처가 시선에 바로 붙으면 안 됩니다.");
            yield return Seconds(2f);
            AssertNear(launcherCanvas.position, expected, 0.05f);

            // 텔레포트처럼 크게 이동하면 바로 옮깁니다.
            _camera.transform.position = HeadAt + new Vector3(5f, 0f, 0f);
            yield return null;
            Assert.That(Vector3.Distance(launcherCanvas.position, _camera.transform.position), Is.EqualTo(0.8f).Within(0.06f));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherOpensBottomRightPanelAndCloses()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var area = (RectTransform)_root.transform.Find("Panel");
            var group = area.GetComponent<CanvasGroup>();
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            yield return null;

            Assert.That(area.sizeDelta.x, Is.EqualTo(390f));
            Assert.That(area.sizeDelta.y, Is.LessThanOrEqualTo(680f));
            Assert.That(area.anchoredPosition, Is.EqualTo(new Vector2(-28f, 28f)));
            Assert.That(group.alpha, Is.EqualTo(0f));
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.GetComponentInChildren<Text>().text, Is.EqualTo("웹뷰"));

            Assert.That(area.Find("Close"), Is.Null, "데스크톱 패널에는 × 버튼을 두지 않습니다(T 키로 닫음).");
            var hotkey = _root.GetComponent<LauncherHotkey>();
            Assert.That(hotkey, Is.Not.Null);
            Assert.That(hotkey.KeyName, Is.EqualTo("T"));

            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Open));
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(group.blocksRaycasts, Is.True);
            Assert.That(button.gameObject.activeSelf, Is.False);

            // T 키가 부르는 Toggle: 열려 있으면 최소화, 아니면 열기
            launcher.Toggle();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            Assert.That(group.alpha, Is.EqualTo(0f));
            Assert.That(button.gameObject.activeSelf, Is.True);
            launcher.Toggle();
            Assert.That(launcher.IsOpen, Is.True);

            // Close는 웹 세션을 끝내고 패널을 숨기며 런처 버튼은 남깁니다. 최소화로는 다시 열리지 않고 Open으로 엽니다.
            var states = new System.Collections.Generic.List<PanelState>();
            launcher.StateChanged += states.Add;
            launcher.Close();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Closed));
            Assert.That(group.alpha, Is.EqualTo(0f));
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(launcher.Panel.IsPageReady, Is.False);
            launcher.Minimize();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Closed));
            launcher.Open();
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(states, Is.EqualTo(new[] { PanelState.Closed, PanelState.Open }));
        }

        [UnityTest]
        public IEnumerator CloseEndsWebSessionAndOpenReloads()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            var panel = launcher.Panel;
            panel.Url = "https://example.com/";
            panel.DisableSandbox = true; // 개발 PC의 CEF GPU 프로세스 문제(시험 장면과 같음)
            var loads = 0;
            panel.PageLoaded.AddListener(_ => loads++);
            yield return null;
            if (panel.View == null)
                Assert.Ignore("이 환경에 웹뷰 라이브러리가 없습니다.");
            yield return WaitUntil(() => loads == 1, 60f, "처음 페이지가 열리지 않았습니다.");
            launcher.Open();
            launcher.Close();
            Assert.That(panel.IsPageReady, Is.False);
            yield return WaitUntil(() => panel.CurrentUrl != null && panel.CurrentUrl.StartsWith("about:blank"), 20f, "닫으면 빈 페이지로 바뀌어야 합니다.");
            Assert.That(loads, Is.EqualTo(1), "빈 페이지는 PageLoaded로 내지 않습니다.");
            launcher.Open();
            yield return WaitUntil(() => loads == 2, 60f, "다시 열면 주소를 새로 불러와야 합니다.");
            StringAssert.StartsWith("https://example.com", panel.CurrentUrl);
        }

        [UnityTest]
        public IEnumerator ScreenPanelHeightLeaves48AtTop()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var area = (RectTransform)_root.transform.Find("Panel");
            yield return null;
            var canvasHeight = ((RectTransform)_root.transform).rect.height;
            Assert.That(area.sizeDelta.y, Is.EqualTo(Mathf.Min(680f, canvasHeight - 48f)).Within(1f));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherIsFixedByDefault()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            // 버튼의 부모가 끌기를 받는 장면(스크롤 영역 안의 버튼)을 흉내 냅니다.
            _root.AddComponent<ScrollRect>();
            yield return null;
            AssumeRoom(400f, 100f);

            // 끌기는 켠 앱에서만 됩니다. 기본은 오른쪽 아래 고정이고 클릭만 받습니다.
            Assert.That(launcher.ScreenLauncherDraggable, Is.False);
            var handle = button.GetComponent<LauncherDragHandle>();
            Assert.That(handle == null || !handle.enabled, Is.True, "끌기 부품이 끌기 알림을 가로채지 않습니다.");
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(button.gameObject), Is.SameAs(_root), "끌기 알림은 예전처럼 부모가 받습니다.");
            var pointer = Drag(button, new Vector2(500f, 300f), new Vector2(-200f, 200f));
            Assert.That(pointer.eligibleForClick, Is.True, "클릭을 막지 않습니다.");
            Send(button, ExecuteEvents.pointerUpHandler, pointer);
            Send(button, ExecuteEvents.endDragHandler, pointer);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(-28f, 28f)), "버튼은 제자리입니다.");
            Assert.That(launcher.ScreenLauncherGap, Is.EqualTo(new Vector2(28f, 28f)));
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True);
            launcher.Minimize();
            yield return null;

            // 켜면 그때부터 끌립니다.
            launcher.ScreenLauncherDraggable = true;
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(button.gameObject), Is.SameAs(button.gameObject));
            var scale = _root.GetComponent<Canvas>().scaleFactor;
            var moved = Drag(button, new Vector2(500f, 300f), new Vector2(-100f, 0f) * scale);
            Send(button, ExecuteEvents.pointerUpHandler, moved);
            Send(button, ExecuteEvents.endDragHandler, moved);
            AssertNear2(rect.anchoredPosition, new Vector2(-128f, 28f));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherDragMovesButtonAndPanelOpensThere()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var normal = NewSprite();
            var badge = NewSprite();
            launcher.ScreenLauncherImage = normal;
            launcher.ScreenLauncherBadgeImage = badge;
            launcher.ScreenLauncherSize = new Vector2(180f, 64f);
            var area = (RectTransform)_root.transform.Find("Panel");
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            yield return null;
            var canvas = ((RectTransform)_root.transform).rect.size;
            var scale = _root.GetComponent<Canvas>().scaleFactor;
            Assume.That(canvas.x, Is.GreaterThan(900f), "기대 자리는 캔버스가 버튼·패널보다 넉넉히 큰 화면에서 잡았습니다.");
            Assume.That(canvas.y, Is.GreaterThan(400f));
            Assert.That(launcher.ScreenLauncherGap, Is.EqualTo(new Vector2(28f, 28f)), "끌기 전에는 예전과 같은 자리입니다.");
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(-28f, 28f)));

            // 왼쪽으로 캔버스 100, 위로 50만큼 끕니다(화면 픽셀은 배율을 곱한 값).
            var pointer = Drag(button, new Vector2(500f, 300f), new Vector2(-100f, 50f) * scale);
            var expected = new Vector2(128f, 78f);
            AssertNear2(launcher.ScreenLauncherGap, expected);
            AssertNear2(rect.anchoredPosition, new Vector2(-expected.x, expected.y));

            // 끄는 중에 안 읽음 그림으로 바뀌어도 끌기는 이어집니다.
            launcher.MarkUnread();
            yield return null;
            Assert.That(button.GetComponent<Image>().sprite, Is.SameAs(badge));
            pointer.position += new Vector2(-100f, 0f) * scale;
            Send(button, ExecuteEvents.dragHandler, pointer);
            expected = new Vector2(228f, 78f);
            AssertNear2(launcher.ScreenLauncherGap, expected);

            // 입력 모듈은 뗄 때 뗌, 클릭, 끌기 끝 순서로 보냅니다. 끈 뒤의 뗌은 클릭이 아니고, 뗀 자리가 마지막 자리입니다.
            Assert.That(pointer.eligibleForClick, Is.False);
            pointer.position += new Vector2(-20f, 0f) * scale;
            expected = new Vector2(248f, 78f);
            Send(button, ExecuteEvents.pointerUpHandler, pointer);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "끈 뒤 떼면 패널이 열리지 않습니다.");
            Send(button, ExecuteEvents.endDragHandler, pointer);
            AssertNear2(launcher.ScreenLauncherGap, expected, "이동 알림 없이 옮겨 뗀 마지막 구간도 반영합니다.");
            yield return null;

            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "끌기가 끝난 뒤의 클릭은 엽니다.");
            // 패널은 버튼 자리에서 열리되 가까운 쪽 28, 먼 쪽(가로 28·세로 20) 여백 안입니다.
            var panelGap = new Vector2(
                Mathf.Clamp(expected.x, 28f, canvas.x - area.sizeDelta.x - 28f),
                Mathf.Clamp(expected.y, 28f, Mathf.Max(28f, canvas.y - area.sizeDelta.y - 20f)));
            AssertNear2(area.anchoredPosition, new Vector2(-panelGap.x, panelGap.y));

            // 최소화, T 키(Toggle)로 여닫기 뒤에도 옮긴 자리입니다.
            launcher.Minimize();
            Assert.That(button.gameObject.activeSelf, Is.True);
            AssertNear2(rect.anchoredPosition, new Vector2(-expected.x, expected.y));
            launcher.Toggle();
            AssertNear2(area.anchoredPosition, new Vector2(-panelGap.x, panelGap.y));
            launcher.Toggle();
            AssertNear2(rect.anchoredPosition, new Vector2(-expected.x, expected.y));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherMoveAndReleaseInOneFrameIsADragNotAClick()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            yield return null;
            var scale = _root.GetComponent<Canvas>().scaleFactor;

            // 누른 뒤 이동 알림 없이 기준 거리 넘게 옮겨 바로 뗀 경우. 입력 모듈은 뗌을 끌기보다 먼저 처리해 클릭도 보냅니다.
            Assume.That(60f * scale, Is.GreaterThanOrEqualTo(DragThreshold()), "끌기 기준 거리를 넘는 이동이어야 합니다.");
            Assume.That(DragThreshold(), Is.GreaterThan(5f), "아래 5픽셀 이동이 기준 안이어야 합니다.");
            AssumeRoom(400f, 100f);
            var far = Press(button, new Vector2(500f, 300f), new Vector2(-60f, 0f) * scale);
            Send(button, ExecuteEvents.pointerUpHandler, far);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "기준 거리를 넘겨 뗀 것은 클릭이 아닙니다.");
            AssertNear2(rect.anchoredPosition, new Vector2(-88f, 28f), "뗀 자리로 옮깁니다.");
            yield return null;

            // 기준 거리 안에서 뗀 것은 클릭입니다.
            var near = Press(button, new Vector2(500f, 300f), new Vector2(3f, -4f));
            Send(button, ExecuteEvents.pointerUpHandler, near);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True);
            AssertNear2(rect.anchoredPosition, new Vector2(-88f, 28f));
            launcher.Minimize();
            yield return null;

            // 앱이 이 누름의 기준 거리 사용을 끄면 입력 모듈은 조금만 움직여도 끌기로 봅니다. 뗄 때도 같은 기준입니다.
            var loose = Press(button, new Vector2(500f, 300f), new Vector2(-1f, 0f));
            loose.useDragThreshold = false;
            Send(button, ExecuteEvents.pointerUpHandler, loose);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "기준 거리를 끈 누름은 1픽셀만 옮겨 떼도 클릭이 아닙니다.");
        }

        [UnityTest]
        public IEnumerator ScreenLauncherStaysOnScreenAndPanelKeepsMargins()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var area = (RectTransform)_root.transform.Find("Panel");
            var rect = (RectTransform)_root.transform.Find("Launcher Button");
            yield return null;
            var canvas = ((RectTransform)_root.transform).rect.size;
            Assume.That(canvas.y, Is.LessThan(5000f));
            Assume.That(canvas.y, Is.GreaterThan(400f));

            // 화면 밖 값을 넣어도 버튼은 화면 안에, 패널은 여백 안에 놓입니다. 넣은 값은 그대로 기억합니다.
            launcher.ScreenLauncherGap = new Vector2(-50f, 5000f);
            Assert.That(launcher.ScreenLauncherGap, Is.EqualTo(new Vector2(-50f, 5000f)));
            AssertNear2(rect.anchoredPosition, new Vector2(0f, canvas.y - rect.sizeDelta.y));
            launcher.Open();
            AssertNear2(area.anchoredPosition, new Vector2(-28f, Mathf.Max(28f, canvas.y - area.sizeDelta.y - 20f)));
            launcher.Minimize();

            // 끌어서 화면 밖으로 가져가도 화면 끝에서 멈춥니다.
            var button = rect.GetComponent<Button>();
            var pointer = Drag(button, new Vector2(100f, 100f), new Vector2(100000f, -100000f));
            Send(button, ExecuteEvents.endDragHandler, pointer);
            AssertNear2(rect.anchoredPosition, Vector2.zero);
            AssertNear2(launcher.ScreenLauncherGap, Vector2.zero);

            // 수가 아닌 값은 화면 끝(0)으로 봅니다.
            launcher.ScreenLauncherGap = new Vector2(float.NaN, 100f);
            AssertNear2(rect.anchoredPosition, new Vector2(0f, 100f));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherGapSetWhileInactiveAppliesWithoutError()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var rect = (RectTransform)_root.transform.Find("Launcher Button");
            yield return null;

            // 한 번 켜진 뒤 꺼 둔 동안 자리나 그림을 바꿔도 예외 없이 적용됩니다.
            AssumeRoom(300f, 200f);
            _root.SetActive(false);
            launcher.ScreenLauncherGap = new Vector2(100f, 120f);
            launcher.ScreenLauncherImage = NewSprite();
            _root.SetActive(true);
            yield return null;
            AssertNear2(rect.anchoredPosition, new Vector2(-100f, 120f));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherDragNeedsLeftButtonAndCanBeTurnedOff()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            yield return null;

            var right = Drag(button, new Vector2(500f, 300f), new Vector2(-200f, 200f), PointerEventData.InputButton.Right);
            Send(button, ExecuteEvents.pointerUpHandler, right);
            Send(button, ExecuteEvents.endDragHandler, right);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(-28f, 28f)), "왼쪽 버튼으로만 끕니다.");

            // 두 포인터가 겹치면 나중에 누른 쪽 하나만 받습니다. 먼저 끌던 포인터의 알림은 그 뒤로 무시합니다.
            var first = Drag(button, new Vector2(500f, 300f), new Vector2(-50f, 0f), id: 1);
            var at = rect.anchoredPosition;
            Assert.That(at.x, Is.LessThan(-28f));
            var second = Press(button, new Vector2(100f, 100f), Vector2.zero, id: 2);
            first.position += new Vector2(-50f, 0f);
            Send(button, ExecuteEvents.dragHandler, first);
            Send(button, ExecuteEvents.pointerUpHandler, first);
            Send(button, ExecuteEvents.endDragHandler, first);
            Assert.That(rect.anchoredPosition, Is.EqualTo(at), "앞 포인터는 더 옮기지 못합니다.");
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "앞 포인터의 뗌에 딸린 클릭은 받지 않습니다.");
            yield return null;
            Send(button, ExecuteEvents.pointerUpHandler, second);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "나중에 누른 포인터의 제자리 뗌은 클릭입니다.");
            launcher.Minimize();
            launcher.ScreenLauncherGap = new Vector2(28f, 28f);
            yield return null;

            // 끌기를 끄면 부품이 꺼져 끌기 알림을 받지 않습니다(부모가 받던 끌기를 가로채지 않음). 직접 불러도 옮기지 않습니다.
            launcher.ScreenLauncherDraggable = false;
            Assert.That(button.GetComponent<LauncherDragHandle>().enabled, Is.False);
            var off = Drag(button, new Vector2(500f, 300f), new Vector2(-200f, 200f));
            Assert.That(off.eligibleForClick, Is.True, "끌기를 끄면 클릭을 막지 않습니다.");
            Send(button, ExecuteEvents.pointerUpHandler, off);
            Send(button, ExecuteEvents.endDragHandler, off);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(-28f, 28f)));
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True);
            launcher.Minimize();
            yield return null;

            // 끌기를 꺼 둔 동안 누른 것은 부품이 받지 않은 누름입니다. 떼기 전에 끌기를 켜도 그 클릭은 그대로 엽니다.
            var unseen = Press(button, new Vector2(500f, 300f), Vector2.zero);
            launcher.ScreenLauncherDraggable = true;
            Assert.That(button.GetComponent<LauncherDragHandle>().enabled, Is.True);
            Send(button, ExecuteEvents.pointerUpHandler, unseen);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "받지 않은 누름의 클릭을 가리지 않습니다.");
        }

        [UnityTest]
        public IEnumerator ScreenLauncherHiddenWhileDraggingEndsTheDrag()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            yield return null;
            var scale = _root.GetComponent<Canvas>().scaleFactor;

            // 끄는 도중 T 키로 열리면 버튼이 숨고 끌기 끝 알림이 오지 않습니다. 그래도 다음 클릭은 열어야 합니다.
            AssumeRoom(400f, 100f);
            var pointer = Drag(button, new Vector2(500f, 300f), new Vector2(-100f, 0f) * scale);
            launcher.Toggle();
            Assert.That(launcher.IsOpen, Is.True);
            launcher.Toggle();
            AssertNear2(rect.anchoredPosition, new Vector2(-128f, 28f));
            pointer.position += new Vector2(-100f, 0f) * scale;
            Send(button, ExecuteEvents.dragHandler, pointer);
            AssertNear2(rect.anchoredPosition, new Vector2(-128f, 28f), "숨으면서 끝난 끌기는 이어지지 않습니다.");
            Send(button, ExecuteEvents.pointerUpHandler, pointer);
            Send(button, ExecuteEvents.endDragHandler, pointer);
            AssertNear2(rect.anchoredPosition, new Vector2(-128f, 28f), "늦게 온 뗌이 누른 자리부터의 이동을 다시 더하지 않습니다.");
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "버려진 누름의 뗌에 딸린 클릭은 받지 않습니다.");
            yield return null;
            var click = Press(button, new Vector2(400f, 300f), Vector2.zero);
            Send(button, ExecuteEvents.pointerUpHandler, click);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "새로 누른 클릭은 엽니다.");
        }

        [UnityTest]
        public IEnumerator ScreenLauncherHiddenWhilePressedDropsThatPress()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            yield return null;

            // 끌기 시작 전에 누른 채 T 키로 열고 접으면 버튼이 숨었다 다시 보입니다. 입력 모듈에는 옛 누름의 클릭 자격이 남아 있어
            // 그대로 떼면 클릭이 오지만, 버려진 누름이므로 패널을 열지 않습니다.
            var held = Press(button, new Vector2(500f, 300f), Vector2.zero);
            launcher.Toggle();
            Assert.That(launcher.IsOpen, Is.True);
            launcher.Toggle();
            Assert.That(launcher.IsOpen, Is.False);
            Send(button, ExecuteEvents.pointerUpHandler, held);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.False, "숨기 전의 누름을 뗀 것으로는 열지 않습니다.");
            yield return null;

            var click = Press(button, new Vector2(500f, 300f), Vector2.zero);
            Send(button, ExecuteEvents.pointerUpHandler, click);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "다시 보인 뒤 새로 누른 클릭은 엽니다.");
        }

        [UnityTest]
        public IEnumerator ScreenLauncherWorksAfterADragWithoutRelease()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            yield return null;
            var scale = _root.GetComponent<Canvas>().scaleFactor;

            // 입력 모듈이 꺼졌다 켜지면 뗌과 끌기 끝이 오지 않습니다. 같은 포인터의 다음 끌기와 클릭이 그대로 되어야 합니다.
            AssumeRoom(400f, 100f);
            Drag(button, new Vector2(500f, 300f), new Vector2(-100f, 0f) * scale);
            var again = Drag(button, new Vector2(400f, 300f), new Vector2(-50f, 0f) * scale);
            AssertNear2(rect.anchoredPosition, new Vector2(-178f, 28f), "다음 끌기가 시작됩니다.");
            Send(button, ExecuteEvents.pointerUpHandler, again);
            Send(button, ExecuteEvents.endDragHandler, again);
            yield return null;

            Drag(button, new Vector2(500f, 300f), new Vector2(-10f, 0f) * scale);
            var tap = Press(button, new Vector2(300f, 300f), Vector2.zero);
            Send(button, ExecuteEvents.pointerUpHandler, tap);
            button.onClick.Invoke();
            Assert.That(launcher.IsOpen, Is.True, "뗌 없이 끝난 끌기 뒤의 클릭이 막히지 않습니다.");
        }

        [UnityTest]
        public IEnumerator WorldLauncherIsNotDraggable()
        {
            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            var launcher = WebViewLauncher.CreateWorld();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            yield return null;
            Assert.That(_root.GetComponentInChildren<LauncherDragHandle>(true), Is.Null, "XR 런처에는 끌기 부품을 붙이지 않습니다.");
        }

        // 버튼을 누른 채 move(화면 픽셀)만큼 끈 상태의 포인터를 돌려줍니다. 입력 모듈이 부르는 순서(누름, 끌기 시작, 끌기)대로 보냅니다.
        private static PointerEventData Drag(Button button, Vector2 press, Vector2 move,
            PointerEventData.InputButton which = PointerEventData.InputButton.Left, int id = 0)
        {
            var pointer = Press(button, press, move, which, id);
            Send(button, ExecuteEvents.beginDragHandler, pointer);
            Send(button, ExecuteEvents.dragHandler, pointer);
            return pointer;
        }

        // press에서 버튼을 누른 뒤 move(화면 픽셀)만큼 옮겨 간 포인터입니다(끌기 알림은 아직 없음).
        private static PointerEventData Press(Button button, Vector2 press, Vector2 move,
            PointerEventData.InputButton which = PointerEventData.InputButton.Left, int id = 0)
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = which,
                pointerId = id,
                pressPosition = press,
                position = press,
                eligibleForClick = true,
                useDragThreshold = true,
            };
            Send(button, ExecuteEvents.pointerDownHandler, pointer);
            pointer.position = press + move;
            return pointer;
        }

        // 입력 모듈처럼 버튼 오브젝트의 켜져 있는 수신자 모두에게 알림을 보냅니다(버튼 자신과 끌기 부품).
        private static void Send<T>(Button button, ExecuteEvents.EventFunction<T> handler, PointerEventData pointer) where T : IEventSystemHandler
        {
            ExecuteEvents.Execute(button.gameObject, pointer, handler);
        }

        // 제품이 읽는 끌기 기준 거리입니다(장면에 EventSystem이 없으면 기본 10픽셀).
        private static float DragThreshold() => EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;

        // 기대 좌표가 화면 안 가둠에 걸리지 않을 만큼 캔버스가 넓은지 봅니다(좁은 화면에서는 건너뜀).
        private void AssumeRoom(float width, float height)
        {
            var canvas = ((RectTransform)_root.transform).rect;
            Assume.That(canvas.width, Is.GreaterThan(width));
            Assume.That(canvas.height, Is.GreaterThan(height));
        }

        private static void AssertNear2(Vector2 actual, Vector2 expected, string message = null)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.01f), message);
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.01f), message);
        }

        [UnityTest]
        public IEnumerator WorldPanelOpensAtEyeLevelEvenWhenLookingDown()
        {
            var launcher = CreateWorld();
            var panelCanvas = _root.transform.Find("Panel");
            yield return null;
            _camera.transform.rotation = Quaternion.Euler(30f, 0f, 0f); // 아래 30°를 봄
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            AssertNear(panelCanvas.position, HeadAt + LauncherLayout.Direction(0f, 0f, 26f, 0f) * 1.1f, 0.01f);
        }

        [UnityTest]
        public IEnumerator WorldCloseButtonShowsOnlyWhenOpenAndMinimizes()
        {
            var launcher = CreateWorld();
            var close = _root.GetComponentInChildren<PanelCloseButton>(true);
            Assert.That(close, Is.Not.Null);
            var closeRect = (RectTransform)close.transform;
            Assert.That(closeRect.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)), "닫기 버튼은 패널 위쪽 가운데에 붙습니다.");
            var closeGroup = close.GetComponent<CanvasGroup>();
            yield return null;
            Assert.That(closeGroup.alpha, Is.EqualTo(0f));

            launcher.Open();
            yield return null;
            Assert.That(closeGroup.alpha, Is.EqualTo(0f), "열리는 동안에는 숨어 있습니다.");
            yield return Seconds(0.6f);
            Assert.That(closeGroup.alpha, Is.EqualTo(1f));
            Assert.That(closeGroup.blocksRaycasts, Is.True);

            close.GetComponent<Button>().onClick.Invoke();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            yield return null;
            Assert.That(closeGroup.alpha, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator WorldLauncherWorksWithoutCloseAndRecallButtons()
        {
            var launcher = CreateWorld();
            UnityEngine.Object.DestroyImmediate(_root.GetComponentInChildren<PanelCloseButton>(true).gameObject);
            UnityEngine.Object.DestroyImmediate(_root.GetComponentInChildren<PanelRecallButton>(true).gameObject);
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Open));
            launcher.Minimize();
            yield return Seconds(0.6f);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
        }

        [UnityTest]
        public IEnumerator RecallButtonAppearsAtViewEdgeAndBringsPanelBack()
        {
            var launcher = CreateWorld();
            var panelCanvas = _root.transform.Find("Panel");
            var recall = _root.GetComponentInChildren<PanelRecallButton>(true);
            Assert.That(recall, Is.Not.Null);
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            Assert.That(recall.IsShown, Is.False, "패널이 시야 안이면 숨어 있습니다.");

            // 오른쪽으로 90° 돌면 패널(오른쪽 26°)은 시선 왼쪽 64° → 왼쪽 가장자리에 뜹니다.
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return null;
            yield return null;
            Assert.That(recall.IsShown, Is.True);
            var expected = HeadAt + LauncherLayout.EdgeDirection(_camera.transform.rotation, RecallSide.Left, 30f, 20f) * 0.8f;
            AssertNear(recall.transform.position, expected, 0.01f);
            StringAssert.StartsWith("←", recall.GetComponentInChildren<Text>().text);

            recall.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.That(launcher.IsMoving, Is.True);
            yield return null;
            Assert.That(recall.IsShown, Is.False, "불러오는 동안에는 숨습니다.");
            yield return Seconds(0.6f);
            AssertNear(panelCanvas.position, HeadAt + LauncherLayout.Direction(90f, 0f, 26f, 0f) * 1.1f, 0.01f);
            Assert.That(recall.IsShown, Is.False);

            // 최소화하면 런처는 새 기준 방향에 나타납니다.
            launcher.Minimize();
            yield return Seconds(0.6f);
            AssertNear(_root.transform.Find("Launcher").position, HeadAt + LauncherLayout.Direction(90f, 0f, 24f, -22f) * 0.8f, 0.02f);
        }

        [UnityTest]
        public IEnumerator PanelOutOfViewMatchesRecallButton()
        {
            var launcher = CreateWorld();
            var recall = _root.GetComponentInChildren<PanelRecallButton>(true);
            yield return null;
            Assert.That(launcher.IsPanelOutOfView, Is.False, "접힌 동안은 시야 밖으로 보지 않습니다.");
            launcher.Open();
            Assert.That(launcher.IsPanelOutOfView, Is.False, "열리는 중에는 보지 않습니다.");
            yield return Seconds(0.6f);
            Assert.That(launcher.IsPanelOutOfView, Is.False);

            // 오른쪽으로 90° 돌면 패널(오른쪽 26°)은 시선에서 64° → 불러오기 버튼이 뜨는 조건과 같습니다.
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Assert.That(launcher.IsPanelOutOfView, Is.True, "머리 자세를 읽는 그때의 값입니다.");
            yield return null;
            yield return null;
            Assert.That(recall.IsShown, Is.True);

            launcher.Recenter();
            Assert.That(launcher.IsPanelOutOfView, Is.False, "불러오는 중에는 보지 않습니다.");
            yield return Seconds(0.6f);
            Assert.That(launcher.IsPanelOutOfView, Is.False);

            _camera.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            Assert.That(launcher.IsPanelOutOfView, Is.True);
            launcher.Minimize();
            Assert.That(launcher.IsPanelOutOfView, Is.False);
        }

        [UnityTest]
        public IEnumerator ScreenPanelIsNeverOutOfView()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            yield return null;
            launcher.Open();
            Assert.That(launcher.IsPanelOutOfView, Is.False);
        }

        [UnityTest]
        public IEnumerator WalkingAwayFromOpenPanelMinimizes()
        {
            var launcher = CreateWorld();
            var launcherCanvas = _root.transform.Find("Launcher");
            var recall = _root.GetComponentInChildren<PanelRecallButton>(true);
            Assert.That(launcher.PanelLeaveDistance, Is.EqualTo(3f), "기본 기준 거리는 3m입니다.");
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);

            // 1.5m 뒤로 걸으면 패널과 약 2.5m라 그대로 열려 있습니다.
            _camera.transform.position = HeadAt + new Vector3(0f, 0f, -1.5f);
            yield return null;
            yield return null;
            Assert.That(launcher.State, Is.EqualTo(PanelState.Open));

            // 10m 떠나면 같은 프레임에 최소화하고 런처가 새 자리 앞에 나타납니다. 불러오기 버튼은 숨습니다.
            _camera.transform.position = HeadAt + new Vector3(0f, 0f, -10f);
            yield return null;
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            yield return Seconds(0.6f);
            Assert.That(launcherCanvas.gameObject.activeSelf, Is.True);
            Assert.That(Vector3.Distance(launcherCanvas.position, _camera.transform.position), Is.EqualTo(0.8f).Within(0.06f));
            Assert.That(recall.IsShown, Is.False);

            // 0이면 끕니다. 새 자리에서 연 패널은 멀리 떠나도 열려 있습니다.
            launcher.PanelLeaveDistance = 0f;
            launcher.Open();
            yield return Seconds(0.6f);
            _camera.transform.position = HeadAt + new Vector3(0f, 0f, -30f);
            yield return Seconds(0.2f);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Open));
        }

        [UnityTest]
        public IEnumerator MinimizeOrCloseBeforeAwakeCancelsStartOpen([Values(false, true)] bool close)
        {
            var template = WebViewLauncher.CreateScreen();
            template.gameObject.SetActive(false);
            var clone = UnityEngine.Object.Instantiate(template.gameObject);
            UnityEngine.Object.Destroy(template.gameObject);
            _root = clone;
            var launcher = clone.GetComponent<WebViewLauncher>();
            launcher.Panel.OpenOnStart = false;
            launcher.StartOpen = true;
            if (close)
                launcher.Close();
            else
                launcher.Minimize();
            clone.SetActive(true);
            yield return null;
            Assert.That(launcher.State, Is.EqualTo(close ? PanelState.Closed : PanelState.Minimized));
        }

        [UnityTest]
        public IEnumerator ViewLockedLauncherFollowsHeadAndPanelMeetsLauncherEdge()
        {
            var launcher = CreateWorld();
            launcher.Follow = LauncherFollow.ViewLocked;
            launcher.AlignPanelToLauncher = true;
            var launcherCanvas = _root.transform.Find("Launcher");
            var panelCanvas = _root.transform.Find("Panel");
            yield return null;

            // 시야 고정: 고개를 돌리고 기울여도 머리 기준 같은 자리, 화면 기준 수평입니다(편집기는 화각을 못 읽어 설정 각도 그대로).
            var head = Quaternion.Euler(-10f, 70f, 15f);
            _camera.transform.rotation = head;
            yield return null;
            AssertNear(launcherCanvas.position, HeadAt + head * LauncherLayout.Direction(0f, 0f, 24f, -22f) * 0.8f, 0.001f);
            // 화면 기준 수평: 캔버스의 가로축이 머리 위쪽과 직각입니다(런처가 아래 22°라 위쪽 축끼리는 22° 벌어짐).
            Assert.That(Mathf.Abs(Vector3.Dot(launcherCanvas.right, _camera.transform.up)), Is.LessThan(0.01f), "런처는 고개 기울임을 따라 화면 기준 수평이어야 합니다.");

            // 끝 맞춤: 글자 버튼(보이는 폭 전체 0.14m)의 바깥 끝에 패널(0.5m, 1.1m) 바깥 끝을 맞춥니다. 기준은 머리의 수평 방향입니다.
            launcher.Open();
            yield return Seconds(0.6f);
            var expected = LauncherAngles.AlignToLauncherEdge(24f, 0.14f, 1f, 0.8f, 0.5f, 1.1f);
            AssertNear(panelCanvas.position, HeadAt + LauncherLayout.Direction(70f, 0f, expected, 0f) * 1.1f, 0.01f);
        }

        [UnityTest]
        public IEnumerator RecallAtLauncherSideCenterIsFixedToHead()
        {
            var launcher = CreateWorld();
            var recall = _root.GetComponentInChildren<PanelRecallButton>(true);
            recall.Placement = RecallPlacement.LauncherSideCenter;
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);

            var head = Quaternion.Euler(0f, -120f, 20f);
            _camera.transform.rotation = head;
            yield return null;
            yield return null;
            Assert.That(recall.IsShown, Is.True);
            var yaw = LauncherAngles.AlignToLauncherEdge(24f, 0.14f, 1f, 0.8f, 0.132f, 0.8f);
            AssertNear(recall.transform.position, HeadAt + head * LauncherLayout.Direction(0f, 0f, yaw, 0f) * 0.8f, 0.001f);
            Assert.That(Mathf.Abs(Vector3.Dot(recall.transform.right, _camera.transform.up)), Is.LessThan(0.01f), "고개를 기울여도 화면 기준 수평이어야 합니다.");
            Assert.That(recall.GetComponentInChildren<Text>().text, Is.EqualTo("불러오기"), "이 자리에서는 화살표를 붙이지 않습니다.");
        }

        [UnityTest]
        public IEnumerator ScreenLauncherImageReplacesTextAndSize()
        {
            var template = WebViewLauncher.CreateScreen();
            template.gameObject.SetActive(false);
            var clone = UnityEngine.Object.Instantiate(template.gameObject);
            UnityEngine.Object.Destroy(template.gameObject);
            _root = clone;
            var launcher = clone.GetComponent<WebViewLauncher>();
            launcher.Panel.OpenOnStart = false;
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            launcher.ScreenLauncherImage = sprite;
            launcher.ScreenLauncherSize = new Vector2(156f, 156f);
            clone.SetActive(true);
            yield return null;

            var button = clone.transform.Find("Launcher Button");
            Assert.That(((RectTransform)button).sizeDelta, Is.EqualTo(new Vector2(156f, 156f)));
            Assert.That(button.GetComponent<Image>().sprite, Is.SameAs(sprite));
            Assert.That(button.GetComponentInChildren<Text>(true).enabled, Is.False, "그림이 있으면 글자를 숨깁니다.");
            UnityEngine.Object.Destroy(sprite);
            UnityEngine.Object.Destroy(texture);
        }

        [UnityTest]
        public IEnumerator ScreenLauncherImageAppliesAfterAwakeAndClearsBackToText()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            yield return null;
            var button = (RectTransform)launcher.transform.Find("Launcher Button");
            var image = button.GetComponent<Image>();
            var text = button.GetComponentInChildren<Text>(true);
            var plainSize = button.sizeDelta;
            var plainSprite = image.sprite;
            var plainColor = image.color;

            var sprite = NewSprite();
            launcher.ScreenLauncherImage = sprite;
            launcher.ScreenLauncherSize = new Vector2(156f, 156f);
            Assert.That(image.sprite, Is.SameAs(sprite), "켜진 뒤에 넣은 그림도 바로 보여야 합니다.");
            Assert.That(button.sizeDelta, Is.EqualTo(new Vector2(156f, 156f)));
            Assert.That(text.enabled, Is.False);

            var other = NewSprite();
            launcher.ScreenLauncherImage = other;
            Assert.That(image.sprite, Is.SameAs(other));

            launcher.ScreenLauncherImage = null;
            Assert.That(image.sprite, Is.SameAs(plainSprite), "그림을 비우면 글자 버튼으로 돌아갑니다.");
            Assert.That(image.color, Is.EqualTo(plainColor));
            Assert.That(button.sizeDelta, Is.EqualTo(plainSize));
            Assert.That(text.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator ScreenLauncherImageInsetPlacesTheVisiblePartAndShrinksTheHitArea()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ScreenLauncherDraggable = true;
            launcher.ScreenLauncherImage = NewSprite();
            launcher.ScreenLauncherSize = new Vector2(156f, 156f);
            launcher.ScreenLauncherImageInset = 36f;
            var area = (RectTransform)_root.transform.Find("Panel");
            var button = _root.transform.Find("Launcher Button").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            var image = button.GetComponent<Image>();
            yield return null;
            AssumeRoom(900f, 400f);
            var canvas = ((RectTransform)_root.transform).rect.size;
            var scale = _root.GetComponent<Canvas>().scaleFactor;

            // 보이는 버튼(84)이 화면 끝에서 28이고, 그림 사각형(156)은 여백 36만큼 바깥이라 화면 밖으로 8 나갑니다.
            Assert.That(launcher.ScreenLauncherGap, Is.EqualTo(new Vector2(28f, 28f)));
            AssertNear2(rect.anchoredPosition, new Vector2(8f, -8f));
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(156f, 156f)));
            Assert.That(image.raycastPadding, Is.EqualTo(new Vector4(36f, 36f, 36f, 36f)), "투명 여백은 클릭과 끌기를 받지 않습니다.");
            AssertNear2(area.anchoredPosition, new Vector2(-28f, 28f), "패널 자리는 여백과 무관합니다.");

            // 왼쪽으로 100, 위로 50 끌면 보이는 버튼의 간격이 그만큼 바뀝니다.
            var pointer = Drag(button, new Vector2(500f, 300f), new Vector2(-100f, 50f) * scale);
            AssertNear2(launcher.ScreenLauncherGap, new Vector2(128f, 78f));
            AssertNear2(rect.anchoredPosition, new Vector2(-92f, 42f));

            // 화면 밖으로 끌면 보이는 버튼이 화면 끝에 닿는 데서 멈춥니다(그림 사각형은 36 나감).
            pointer.position += new Vector2(5000f, -5000f) * scale;
            Send(button, ExecuteEvents.dragHandler, pointer);
            AssertNear2(launcher.ScreenLauncherGap, Vector2.zero);
            AssertNear2(rect.anchoredPosition, new Vector2(36f, -36f));
            pointer.position += new Vector2(-20000f, 20000f) * scale;
            Send(button, ExecuteEvents.dragHandler, pointer);
            AssertNear2(launcher.ScreenLauncherGap, new Vector2(canvas.x - 84f, canvas.y - 84f));
            Send(button, ExecuteEvents.pointerUpHandler, pointer);
            Send(button, ExecuteEvents.endDragHandler, pointer);

            // 여백을 0으로 되돌리면 그림 사각형 전체가 버튼입니다.
            launcher.ScreenLauncherGap = new Vector2(28f, 28f);
            launcher.ScreenLauncherImageInset = 0f;
            AssertNear2(rect.anchoredPosition, new Vector2(-28f, 28f));
            Assert.That(image.raycastPadding, Is.EqualTo(Vector4.zero));

            // 그림을 비우면 여백을 쓰지 않습니다(글자 버튼).
            launcher.ScreenLauncherImageInset = 36f;
            Assert.That(image.raycastPadding, Is.EqualTo(new Vector4(36f, 36f, 36f, 36f)));
            launcher.ScreenLauncherImage = null;
            AssertNear2(rect.anchoredPosition, new Vector2(-28f, 28f));
            Assert.That(image.raycastPadding, Is.EqualTo(Vector4.zero));
        }

        [UnityTest]
        public IEnumerator ScreenLauncherImageInsetAddsToThePaddingTheSceneAlreadyHad()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var image = _root.transform.Find("Launcher Button").GetComponent<Image>();
            // 장면에서 누르는 영역을 넓혀 둔 버튼(음수 여백)입니다.
            var scene = new Vector4(-4f, -6f, -4f, -6f);
            image.raycastPadding = scene;
            yield return null;

            launcher.ScreenLauncherImage = NewSprite();
            launcher.ScreenLauncherSize = new Vector2(156f, 156f);
            Assert.That(image.raycastPadding, Is.EqualTo(scene), "여백을 넣지 않으면 장면의 값을 건드리지 않습니다.");

            launcher.ScreenLauncherImageInset = 36f;
            Assert.That(image.raycastPadding, Is.EqualTo(new Vector4(32f, 30f, 32f, 30f)));
            launcher.ScreenLauncherImageInset = 0f;
            Assert.That(image.raycastPadding, Is.EqualTo(scene));

            launcher.ScreenLauncherImageInset = 36f;
            launcher.ScreenLauncherImage = null;
            Assert.That(image.raycastPadding, Is.EqualTo(scene), "글자 버튼으로 돌아가면 장면의 값입니다.");
        }

        [UnityTest]
        public IEnumerator WorldLauncherAndRecallImagesApplyAfterAwake()
        {
            var launcher = CreateWorld();
            yield return null;
            var recall = launcher.GetComponentInChildren<PanelRecallButton>(true);
            var launcherImage = launcher.transform.Find("Launcher/Launcher Button").GetComponent<Image>();
            var recallImage = recall.GetComponentInChildren<Button>(true).GetComponent<Image>();

            var sprite = NewSprite();
            var recallSprite = NewSprite();
            launcher.LauncherImage = sprite;
            recall.ButtonImage = recallSprite;
            Assert.That(launcherImage.sprite, Is.SameAs(sprite));
            Assert.That(recallImage.sprite, Is.SameAs(recallSprite));
            Assert.That(recall.GetComponentInChildren<Text>(true).enabled, Is.False);

            recall.ButtonImage = null;
            Assert.That(recallImage.sprite, Is.Not.SameAs(recallSprite));
            Assert.That(recall.GetComponentInChildren<Text>(true).enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator DesktopCursorIsFreedWhileOpenAndRestored()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.ManageDesktopCursor = true;
            yield return null;
            var visible = Cursor.visible;
            var lockState = Cursor.lockState;
            try
            {
                // 모든 데스크톱 플랫폼이 지원하는 Locked로 시험합니다(Confined는 macOS에서 지원하지 않음).
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                var applied = Cursor.lockState;
                launcher.Open();
                Assert.That(Cursor.visible, Is.True);
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                launcher.Minimize();
                Assert.That(Cursor.visible, Is.False);
                Assert.That(Cursor.lockState, Is.EqualTo(applied));
            }
            finally
            {
                Cursor.visible = visible;
                Cursor.lockState = lockState;
            }
        }

        [UnityTest]
        public IEnumerator XrOpenWaitingForCameraChecksAndReloadsOnce()
        {
            // 머리 카메라가 없는 동안 닫힌 패널을 열면 확인·다시 불러오기를 하지 않고 기다렸다가, 카메라가 생기면 한 번만 합니다.
            var launcher = WebViewLauncher.CreateWorld();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var checks = 0;
            launcher.OpenCheck = (out string reason) =>
            {
                checks++;
                reason = null;
                return true;
            };
            yield return null;
            launcher.Close();
            launcher.Open();
            yield return null;
            Assert.That(checks, Is.EqualTo(0), "카메라가 없으면 확인하지 않고 기다립니다.");
            Assert.That(launcher.State, Is.EqualTo(PanelState.Closed));

            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            _camera.transform.SetPositionAndRotation(HeadAt, Quaternion.identity);
            launcher.Head = _camera;
            yield return null;
            Assert.That(checks, Is.EqualTo(1));
            Assert.That(launcher.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator WorldMinimizeWithoutHeadCameraStillRaisesMinimized()
        {
            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            _camera.transform.SetPositionAndRotation(HeadAt, Quaternion.identity);
            var launcher = WebViewLauncher.CreateWorld();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.Head = _camera;
            yield return null;
            launcher.Open();
            Assert.That(launcher.IsOpen, Is.True);
            var minimized = 0;
            launcher.Minimized.AddListener(() => minimized++);

            // 장면 전환 등으로 머리 카메라가 잠시 없을 때 최소화하면 움직임 없이 바로 접습니다. 이때도 최소화 알림은 한 번 나갑니다.
            launcher.Head = null;
            Assume.That(launcher.HeadCamera(), Is.Null, "장면에 주 카메라가 없어야 하는 시험입니다.");
            launcher.Minimize();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            Assert.That(minimized, Is.EqualTo(1));
            yield return null;
            Assert.That(minimized, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseMinimizesWhenEnabled([Values(false, true)] bool enabled)
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            launcher.MinimizeOnPause = enabled;
            yield return null;
            launcher.Open();
            launcher.SendMessage("OnApplicationPause", true);
            Assert.That(launcher.IsOpen, Is.EqualTo(!enabled));
        }

        [UnityTest]
        public IEnumerator OpenCheckRefusesWithReason()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            yield return null;
            IPanelHost host = launcher;
            var allow = false;
            var reasons = new System.Collections.Generic.List<string>();
            host.OpenRefused += reasons.Add;
            host.OpenCheck = (out string reason) =>
            {
                reason = allow ? null : "실행값 없음";
                return allow;
            };

            host.Open();
            Assert.That(host.State, Is.EqualTo(PanelState.Minimized));
            host.Toggle();
            Assert.That(host.IsOpen, Is.False);
            Assert.That(reasons, Is.EqualTo(new[] { "실행값 없음", "실행값 없음" }));

            allow = true;
            host.Open();
            Assert.That(host.IsOpen, Is.True);

            // 확인이 예외를 던지면 열지 않습니다.
            host.Minimize();
            host.OpenCheck = (out string reason) => throw new InvalidOperationException("비밀 값 포함");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("OpenCheck.*InvalidOperationException"));
            host.Open();
            Assert.That(host.IsOpen, Is.False);
            Assert.That(reasons.Count, Is.EqualTo(3));

            // 거절 알림 안에서 다시 열어도 거절이 되풀이되지 않습니다.
            host.OpenCheck = (out string reason) =>
            {
                reason = "다시";
                return false;
            };
            host.OpenRefused += _ => host.Toggle();
            host.Open();
            Assert.That(reasons.Count, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator StateChangedHandlerMayCallOtherMethods()
        {
            var launcher = WebViewLauncher.CreateScreen();
            _root = launcher.gameObject;
            launcher.Panel.OpenOnStart = false;
            var group = _root.transform.Find("Panel").GetComponent<CanvasGroup>();
            yield return null;
            launcher.StateChanged += state =>
            {
                if (state == PanelState.Open)
                    launcher.Close();
            };
            launcher.Open();
            Assert.That(launcher.State, Is.EqualTo(PanelState.Closed));
            Assert.That(group.alpha, Is.EqualTo(0f), "구독자가 닫았으면 패널이 숨어 있어야 합니다.");
        }

        [Test]
        public void RecallSidesAndArc()
        {
            var facing = Quaternion.identity;
            Assert.That(LauncherLayout.SideOf(facing, new Vector3(1f, 0.2f, 1f)), Is.EqualTo(RecallSide.Right));
            Assert.That(LauncherLayout.SideOf(facing, new Vector3(-1f, 0.2f, 1f)), Is.EqualTo(RecallSide.Left));
            Assert.That(LauncherLayout.SideOf(facing, new Vector3(0.1f, -1f, 1f)), Is.EqualTo(RecallSide.Down));
            Assert.That(LauncherLayout.SideOf(facing, new Vector3(0.1f, 1f, 1f)), Is.EqualTo(RecallSide.Up));
            Assert.That(LauncherLayout.SideOf(facing, new Vector3(0.1f, 1f, -1f)), Is.EqualTo(RecallSide.Right), "머리 뒤면 좌우로 봅니다.");
            Assert.That(LauncherLayout.IsOutOfView(Vector3.zero, Vector3.forward, LauncherLayout.Direction(0f, 0f, 49f, 0f), 50f), Is.False);
            Assert.That(LauncherLayout.IsOutOfView(Vector3.zero, Vector3.forward, LauncherLayout.Direction(0f, 0f, 51f, 0f), 50f), Is.True);
            AssertNear(LauncherLayout.EdgeDirection(facing, RecallSide.Up, 30f, 20f), LauncherLayout.Direction(0f, 0f, 0f, 20f));
            var mid = LauncherLayout.ArcLerp(Vector3.zero, new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0.001f), 0.5f);
            Assert.That(mid.magnitude, Is.EqualTo(1f).Within(0.01f), "호를 따라가면 머리 가까이를 지나지 않습니다.");
        }

        [UnityTest]
        public IEnumerator OpenBeforeAwakeOpensWhenActivated()
        {
            // 다른 컴포넌트가 런처의 Awake보다 먼저 Open()을 불러도 활성화된 뒤 열려야 합니다.
            var template = WebViewLauncher.CreateScreen();
            template.gameObject.SetActive(false);
            var clone = UnityEngine.Object.Instantiate(template.gameObject);
            UnityEngine.Object.Destroy(template.gameObject);
            _root = clone;
            var launcher = clone.GetComponent<WebViewLauncher>();
            launcher.Panel.OpenOnStart = false;
            launcher.Open();
            clone.SetActive(true);
            yield return null;
            Assert.That(launcher.IsOpen, Is.True);
            Assert.That(clone.transform.Find("Panel").GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator WorldUnreadShowsOnLauncherAndClearsWhenPanelIsSeen()
        {
            var (launcher, _, normal, badge, _, _) = CreateWorldWithBadges();
            var launcherImage = LauncherImage();
            yield return null;
            Assert.That(launcherImage.sprite, Is.SameAs(normal));

            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "접힌 동안 온 것은 안 읽음입니다.");
            Assert.That(launcherImage.sprite, Is.SameAs(badge));

            launcher.Open();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "여는 이동 중에는 아직 보지 않은 것으로 둡니다.");
            yield return Seconds(0.6f);
            Assert.That(launcher.HasUnread, Is.False, "열린 패널이 시야 안에 멈추면 지웁니다.");
            Assert.That(launcherImage.sprite, Is.SameAs(normal));

            launcher.MarkUnread();
            yield return null;
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "보고 있는 동안 온 것은 무시합니다.");
            launcher.Minimize();
            yield return Seconds(0.6f);
            Assert.That(launcher.HasUnread, Is.False);
            Assert.That(launcherImage.sprite, Is.SameAs(normal));
        }

        [UnityTest]
        public IEnumerator SameFrameMarkUnreadThenMinimizeGoesToLauncher()
        {
            // 보고 있는 중 도착 → 같은 프레임에 최소화: 프레임 끝 상태(접힘)로 판정해 런처 N입니다.
            var (launcher, _, _, badge, _, _) = CreateWorldWithBadges();
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            launcher.MarkUnread();
            launcher.Minimize();
            yield return Seconds(0.6f);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            Assert.That(launcher.HasUnread, Is.True);
            Assert.That(LauncherImage().sprite, Is.SameAs(badge));
        }

        [UnityTest]
        public IEnumerator WorldUnreadOutOfViewShowsOnRecallAndClearsAfterRecall()
        {
            var (launcher, recall, normal, _, recallNormal, recallBadge) = CreateWorldWithBadges(moveSeconds: SlowMove);
            var recallImage = RecallImage(recall);
            yield return null;
            launcher.Open();
            yield return Seconds(SlowWait);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            Assert.That(recall.IsShown, Is.True);
            Assert.That(launcher.HasUnread, Is.True, "열렸지만 시야 밖이면 안 읽음입니다.");
            Assert.That(recallImage.sprite, Is.SameAs(recallBadge), "불러오기 버튼 그림은 판정한 프레임에 바뀌어야 합니다.");
            Assert.That(LauncherImage().sprite, Is.SameAs(normal), "열려 있으면 런처는 평소 그림입니다.");

            recall.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(launcher.IsMoving, Is.True);
            Assert.That(launcher.HasUnread, Is.True, "불러오는 중에는 일찍 지우지 않습니다.");
            yield return Seconds(SlowWait);
            Assert.That(launcher.HasUnread, Is.False, "불러와서 시야 안에 멈추면 지웁니다.");
            Assert.That(recallImage.sprite, Is.SameAs(recallNormal));
        }

        [UnityTest]
        public IEnumerator WorldMinimizeDuringRecallMovesUnreadToLauncher()
        {
            var (launcher, recall, _, badge, _, _) = CreateWorldWithBadges(moveSeconds: SlowMove);
            yield return null;
            launcher.Open();
            yield return Seconds(SlowWait);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            recall.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Assert.That(launcher.IsMoving, Is.True);
            launcher.Minimize();
            yield return Seconds(SlowWait);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            Assert.That(launcher.HasUnread, Is.True, "불러오는 중에 접으면 런처로 옮깁니다.");
            Assert.That(LauncherImage().sprite, Is.SameAs(badge));
        }

        [UnityTest]
        public IEnumerator ArrivalDuringOpenMoveIsKeptUntilPanelStopsInView()
        {
            var (launcher, _, _, _, _, _) = CreateWorldWithBadges(moveSeconds: SlowMove);
            yield return null;
            launcher.Open();
            yield return null;
            Assert.That(launcher.IsMoving, Is.True);
            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "여는 중 온 것은 아직 보지 않은 것입니다.");
            yield return Seconds(SlowWait);
            Assert.That(launcher.HasUnread, Is.False, "시야 안에 멈추면 지웁니다.");
        }

        [UnityTest]
        public IEnumerator OpenMoveEndingOutOfViewKeepsRecallBadge()
        {
            var (launcher, recall, _, _, _, recallBadge) = CreateWorldWithBadges(moveSeconds: SlowMove);
            yield return null;
            launcher.MarkUnread();
            yield return null;
            launcher.Open();
            yield return null;
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return Seconds(SlowWait);
            Assert.That(launcher.IsMoving, Is.False);
            Assert.That(launcher.HasUnread, Is.True, "이동이 끝났을 때 시야 밖이면 지우지 않습니다.");
            Assert.That(recall.IsShown, Is.True);
            Assert.That(RecallImage(recall).sprite, Is.SameAs(recallBadge));
        }

        [UnityTest]
        public IEnumerator ArrivalDuringMinimizeMoveGoesToLauncher()
        {
            var (launcher, _, _, badge, _, _) = CreateWorldWithBadges(moveSeconds: SlowMove);
            yield return null;
            launcher.Open();
            yield return Seconds(SlowWait);
            launcher.Minimize();
            yield return null;
            Assert.That(launcher.IsMoving, Is.True);
            launcher.MarkUnread();
            yield return Seconds(SlowWait);
            Assert.That(launcher.HasUnread, Is.True, "줄어드는 중 온 것은 런처에 표시합니다.");
            Assert.That(LauncherImage().sprite, Is.SameAs(badge));
        }

        [UnityTest]
        public IEnumerator ArrivalDuringRecallMoveIsClearedWhenPanelStopsInView()
        {
            var (launcher, recall, _, _, _, _) = CreateWorldWithBadges(moveSeconds: SlowMove);
            yield return null;
            launcher.Open();
            yield return Seconds(SlowWait);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return null;
            recall.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.IsMoving, Is.True);
            Assert.That(launcher.HasUnread, Is.True);
            yield return Seconds(SlowWait);
            Assert.That(launcher.HasUnread, Is.False);
        }

        [UnityTest]
        public IEnumerator WorldUnreadWithoutRecallButtonStaysWhileOutOfView()
        {
            var launcher = CreateWorld();
            UnityEngine.Object.DestroyImmediate(_root.GetComponentInChildren<PanelRecallButton>(true).gameObject);
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "불러오기 버튼이 없어도 시야 밖(50° 넘음)이면 지우지 않습니다.");
            _camera.transform.rotation = Quaternion.identity;
            yield return null;
            yield return null;
            Assert.That(launcher.HasUnread, Is.False);
        }

        [UnityTest]
        public IEnumerator LauncherUsesRecallShowAngleAndFallsBackWhenRecallIsDisabled()
        {
            var launcher = CreateWorld();
            var recall = _root.GetComponentInChildren<PanelRecallButton>(true);
            SetField(recall, "showAngle", 20f);
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            // 패널은 오른쪽 26°, 시선을 왼쪽 10°로 돌리면 36° 벌어집니다(20° 밖, 50° 안).
            _camera.transform.rotation = Quaternion.Euler(0f, -10f, 0f);
            launcher.MarkUnread();
            yield return null;
            yield return null;
            Assert.That(recall.IsShown, Is.True);
            Assert.That(launcher.HasUnread, Is.True, "런처는 불러오기 버튼의 각도(20°)로 시야 밖을 판정해야 합니다.");

            recall.enabled = false;
            Assert.That(recall.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0f), "꺼진 불러오기 버튼은 숨어야 합니다.");
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "불러오기 버튼이 꺼지면 기본 50°로 판정합니다.");
        }

        [UnityTest]
        public IEnumerator TextButtonsKeepTextEvenWithBadgeImages()
        {
            var (launcher, recall, _, _, _, _) = CreateWorldWithBadges(withNormal: false);
            var launcherButton = _root.transform.Find("Launcher/Launcher Button");
            var recallButton = recall.GetComponentInChildren<Button>();
            yield return null;
            var launcherBefore = launcherButton.GetComponent<Image>().sprite;
            var recallBefore = recallButton.GetComponent<Image>().sprite;
            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "그림이 없어도 안 읽음은 셉니다.");
            Assert.That(launcherButton.GetComponent<Image>().sprite, Is.SameAs(launcherBefore), "평소 그림이 없으면 안 읽음 그림을 쓰지 않습니다.");
            Assert.That(launcherButton.GetComponentInChildren<Text>(true).enabled, Is.True);

            launcher.Open();
            yield return Seconds(0.6f);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            yield return null;
            Assert.That(recall.IsShown, Is.True);
            Assert.That(launcher.HasUnread, Is.True);
            Assert.That(recallButton.GetComponent<Image>().sprite, Is.SameAs(recallBefore), "불러오기 버튼도 평소 그림이 없으면 그대로입니다.");
            Assert.That(recallButton.GetComponentInChildren<Text>(true).enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator NormalImagesStayWhenBadgeImagesAreEmpty()
        {
            var (launcher, recall, normal, _, recallNormal, _) = CreateWorldWithBadges(withBadge: false);
            yield return null;
            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True);
            Assert.That(LauncherImage().sprite, Is.SameAs(normal), "안 읽음 그림을 비우면 표시를 끈 것과 같습니다.");
            launcher.Open();
            yield return Seconds(0.6f);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            Assert.That(RecallImage(recall).sprite, Is.SameAs(recallNormal));
        }

        [UnityTest]
        public IEnumerator CloseAndNewAddressClearUnreadAndRestoreImagesAtOnce()
        {
            var (launcher, recall, normal, badge, recallNormal, recallBadge) = CreateWorldWithBadges();
            var recallImage = RecallImage(recall);
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            launcher.MarkUnread();
            yield return null;
            Assert.That(recallImage.sprite, Is.SameAs(recallBadge));
            launcher.Panel.Open("https://example.com/next");
            Assert.That(launcher.HasUnread, Is.False, "새 주소를 열면 지웁니다.");
            Assert.That(recallImage.sprite, Is.SameAs(recallNormal), "불러오기 버튼 그림도 바로 되돌립니다.");

            _camera.transform.rotation = Quaternion.identity;
            launcher.Minimize();
            yield return Seconds(0.6f);
            launcher.MarkUnread();
            yield return null;
            Assert.That(LauncherImage().sprite, Is.SameAs(badge));
            launcher.Close();
            Assert.That(launcher.HasUnread, Is.False, "세션을 닫으면 지웁니다.");
            Assert.That(LauncherImage().sprite, Is.SameAs(normal), "런처 그림을 바로 되돌립니다.");
        }

        [UnityTest]
        public IEnumerator ArrivalWhileClosedIsDroppedEvenIfOpenedInSameFrame([Values("", "https://example.com/")] string url)
        {
            var launcher = CreateWorld();
            launcher.Panel.Url = url;
            yield return null;
            launcher.Close();
            yield return null;
            launcher.MarkUnread();
            launcher.Open();
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "닫힌 동안 온 것은 주소 유무와 상관없이 버립니다.");
            _camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return Seconds(0.6f);
            Assert.That(launcher.HasUnread, Is.False);
        }

        [UnityTest]
        public IEnumerator ArrivalJudgedWhenLauncherIsDisabled()
        {
            var (launcher, _, normal, _, _, _) = CreateWorldWithBadges();
            yield return null;
            launcher.Open();
            yield return Seconds(0.6f);
            // 보는 중 도착 → 같은 프레임에 런처가 꺼짐 → 꺼진 동안 접힘: 이미 본 것이므로 다시 켜도 N이 아닙니다.
            launcher.MarkUnread();
            launcher.enabled = false;
            launcher.Minimize();
            yield return null;
            launcher.enabled = true;
            yield return Seconds(0.6f);
            Assert.That(launcher.State, Is.EqualTo(PanelState.Minimized));
            Assert.That(launcher.HasUnread, Is.False);
            Assert.That(LauncherImage().sprite, Is.SameAs(normal));
        }

        [UnityTest]
        public IEnumerator PanelHostInterfaceMarksUnread()
        {
            IPanelHost host = CreateWorld();
            yield return null;
            host.MarkUnread();
            yield return null;
            Assert.That(host.HasUnread, Is.True);
            host.Close();
            Assert.That(host.HasUnread, Is.False);
        }

        [UnityTest]
        public IEnumerator ScreenUnreadShowsOnFloatingButtonAndClearsOnOpenOrClose()
        {
            var template = WebViewLauncher.CreateScreen();
            template.gameObject.SetActive(false);
            var clone = UnityEngine.Object.Instantiate(template.gameObject);
            UnityEngine.Object.Destroy(template.gameObject);
            _root = clone;
            var launcher = clone.GetComponent<WebViewLauncher>();
            launcher.Panel.OpenOnStart = false;
            var normal = NewSprite();
            var badge = NewSprite();
            launcher.ScreenLauncherImage = normal;
            launcher.ScreenLauncherBadgeImage = badge;
            clone.SetActive(true);
            var image = clone.transform.Find("Launcher Button").GetComponent<Image>();
            yield return null;

            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True);
            Assert.That(image.sprite, Is.SameAs(badge));

            launcher.Open();
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "평면에서는 열면 본 것입니다.");
            Assert.That(image.sprite, Is.SameAs(normal));
            launcher.MarkUnread();
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "열린 동안 온 것은 무시합니다.");
            launcher.Minimize();
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "이미 무시한 것은 접어도 켜지지 않습니다.");

            launcher.Open();
            yield return null;
            launcher.MarkUnread();
            launcher.Minimize();
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "같은 프레임에 도착 뒤 접으면 접힌 상태로 봅니다.");
            Assert.That(image.sprite, Is.SameAs(badge));

            launcher.Close();
            Assert.That(launcher.HasUnread, Is.False, "데스크톱도 닫으면 지웁니다.");
            Assert.That(image.sprite, Is.SameAs(normal));
        }

        [UnityTest]
        public IEnumerator SimulateUnreadRefusesBeforePageIsReady()
        {
            var launcher = CreateWorld();
            yield return null;
            Assert.That(launcher.Panel.IsPageReady, Is.False);
            var simulate = SimulateMethod();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("안 읽음 흉내"));
            simulate.Invoke(launcher, null);
            yield return null;
            Assert.That(launcher.HasUnread, Is.False, "페이지가 준비되기 전(세션 전, 다시 불러오는 중)에는 거절합니다.");
        }

        [UnityTest]
        public IEnumerator SimulateUnreadMarksWhenPageIsReady()
        {
            UseFakeWebView();
            var launcher = CreateWorld();
            launcher.Panel.OpenOnStart = true;
            yield return null;
            Assert.That(launcher.Panel.IsPageReady, Is.True, "가짜 웹뷰가 페이지를 바로 불러와야 합니다.");
            SimulateMethod().Invoke(launcher, null);
            yield return null;
            Assert.That(launcher.HasUnread, Is.True, "페이지가 준비되면 개발용 메뉴로 안 읽음을 켭니다.");
        }

        [UnityTest]
        public IEnumerator FirstPageLoadClearsEarlierArrival()
        {
            UseFakeWebView();
            var launcher = CreateWorld();
            launcher.Panel.OpenOnStart = true;
            // 패널 Start가 첫 주소를 열기 전에 온 것은 이전 세션 것이 없으므로 버립니다.
            launcher.MarkUnread();
            yield return null;
            yield return null;
            Assert.That(launcher.Panel.IsPageReady, Is.True);
            Assert.That(launcher.HasUnread, Is.False);
        }

        // 이동이 1~2프레임 만에 끝나지 않게(편집기 프레임 지연 대비) 이동 시간을 늘린 시험에서 씁니다.
        private const float SlowMove = 1.5f;
        private const float SlowWait = 1.8f;

        private Image LauncherImage() => _root.transform.Find("Launcher/Launcher Button").GetComponent<Image>();

        private static Image RecallImage(PanelRecallButton recall) => recall.GetComponentInChildren<Button>().GetComponent<Image>();

        private static MethodInfo SimulateMethod()
        {
            var simulate = typeof(WebViewLauncher).GetMethod("SimulateUnread", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(simulate, Is.Not.Null, "개발용 메뉴 함수가 있어야 합니다(편집기).");
            Assert.That(simulate.GetCustomAttribute<ContextMenu>(), Is.Not.Null);
            return simulate;
        }

        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name + " 필드가 있어야 합니다.");
            field.SetValue(target, value);
        }

        // 페이지를 바로 불러온 것으로 치는 가짜 웹뷰를 씁니다. 실제 웹뷰 라이브러리가 있어도 먼저 잡히게 맨 앞에 등록합니다.
        private static void UseFakeWebView()
        {
            WebViewBackends.Register(new FakeBackend(), first: true);
            FakeBackend.Enabled = true;
        }

        // 그림이 Awake 전에 들어가야 하므로 꺼진 사본에 넣고 켭니다.
        private (WebViewLauncher launcher, PanelRecallButton recall, Sprite normal, Sprite badge, Sprite recallNormal, Sprite recallBadge) CreateWorldWithBadges(
            bool withNormal = true, bool withBadge = true, float moveSeconds = 0f)
        {
            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            _camera.transform.SetPositionAndRotation(HeadAt, Quaternion.identity);
            var template = WebViewLauncher.CreateWorld();
            template.gameObject.SetActive(false);
            var clone = UnityEngine.Object.Instantiate(template.gameObject);
            UnityEngine.Object.Destroy(template.gameObject);
            _root = clone;
            var launcher = clone.GetComponent<WebViewLauncher>();
            launcher.Head = _camera;
            launcher.Panel.OpenOnStart = false;
            if (moveSeconds > 0f)
                SetField(launcher, "moveSeconds", moveSeconds);
            var recall = clone.GetComponentInChildren<PanelRecallButton>(true);
            var normal = withNormal ? NewSprite() : null;
            var badge = withBadge ? NewSprite() : null;
            var recallNormal = withNormal ? NewSprite() : null;
            var recallBadge = withBadge ? NewSprite() : null;
            launcher.LauncherImage = normal;
            launcher.LauncherBadgeImage = badge;
            recall.ButtonImage = recallNormal;
            recall.BadgeImage = recallBadge;
            clone.SetActive(true);
            return (launcher, recall, normal, badge, recallNormal, recallBadge);
        }

        private Sprite NewSprite()
        {
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            _made.Add(sprite);
            _made.Add(texture);
            return sprite;
        }

        private WebViewLauncher CreateWorld()
        {
            _camera = new GameObject("Test Head", typeof(Camera)).GetComponent<Camera>();
            _camera.transform.SetPositionAndRotation(HeadAt, Quaternion.identity);
            var launcher = WebViewLauncher.CreateWorld();
            launcher.Head = _camera;
            launcher.Panel.OpenOnStart = false;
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
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
                yield return null;
        }

        private static void AssertNear(Vector3 actual, Vector3 expected, float tolerance = 0.001f)
        {
            if (Vector3.Distance(actual, expected) > tolerance)
                Assert.Fail("기대 " + expected.ToString("F3") + ", 실제 " + actual.ToString("F3"));
        }

        // 페이지를 바로 불러온 것으로 치는 가짜 웹뷰 생성기입니다. 켜 둔 시험에서만 지원한다고 답합니다.
        private sealed class FakeBackend : WebViewBackend
        {
            public static bool Enabled;
            public override string Name => "Fake";
            public override bool IsSupported => Enabled;
            public override IWebView Create(WebViewPanelContext context) => new FakeWebView();
        }

        private sealed class FakeWebView : IWebView
        {
            public string CurrentUrl { get; private set; }
            public bool IsVisible { get; private set; } = true;
            public UserActivation Activation { get; } = new UserActivation();
            public event Action<string> MessageReceived { add { } remove { } }
            public event Action<string> PageLoaded;
            public event Action Closed { add { } remove { } }
            public void Open(string url)
            {
                CurrentUrl = url;
                PageLoaded?.Invoke(url);
            }
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void Close() { }
            public void ExecuteScript(string script) { }
        }
    }
}
