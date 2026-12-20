// unity-webview의 WebViewObject(WKWebView)를 IWebView로 감싸 패널 사각형 위에 덮는 어댑터(Mac·iOS)
using System;
using System.Collections.Generic;
using System.Reflection;
using Gree.UnityWebView;
using UnityEngine;

namespace UnityUtils.WebView.Gree
{
    /// <summary>
    /// 웹뷰를 패널의 화면 사각형에 맞춰 Unity 화면 위에 덮습니다(Mac은 스냅샷을 그리고, iOS는 네이티브 뷰를 얹음).
    /// 그래서 웹뷰는 늘 Unity UI 위에 보이고 마스크가 먹지 않으며, 화면 캔버스 패널에서만 씁니다.
    /// 패널이 숨으면(오브젝트 비활성, 캔버스 꺼짐, 부모 CanvasGroup alpha 0) 웹뷰도 숨깁니다.
    /// <para>이 라이브러리는 메시지를 보낸 프레임의 출처를 알려 주지 않습니다. 출처 확인은 마지막으로 로드가 끝난 최상위 페이지 주소로만 하므로,
    /// 믿을 수 없는 다른 출처 iframe이 들어 있는 페이지는 열지 마세요.</para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class GreeWebView : MonoBehaviour, IWebView
    {
        private const string Blank = "about:blank";
        private const string ProcessGone = "webViewWebContentProcessDidTerminate";

        private static readonly List<CanvasGroup> Groups = new List<CanvasGroup>();
        private static readonly Vector3[] Corners = new Vector3[4];

        private WebViewObject _web;
        private GreeWebViewTicker _ticker;
        private string _requested;
        private bool _overlayShown;
        private OverlayMargins _margins;
        private int _screenWidth, _screenHeight;
        private bool _marginFlip;

        public string CurrentUrl { get; private set; }
        public bool IsVisible => gameObject.activeSelf;
        public UserActivation Activation { get; } = new UserActivation();

        public event Action<string> MessageReceived;
        public event Action<string> PageLoaded;
        public event Action Closed;

        /// <summary>패널이 넘긴 구성 값입니다(웹 프로세스가 죽었을 때 패널에 알리는 데 씀). 생성기가 넣습니다.</summary>
        internal WebViewPanelContext Context { get; set; }

        /// <summary>웹뷰가 지금 화면에 덮여 있으면 true입니다(시험·진단용).</summary>
        public bool IsOverlayShown => _overlayShown;

        private void Awake() => EnsureCreated();

        // LateUpdate를 기다리지 않고 바로 숨깁니다(늦게 꺼진 프레임에 웹뷰가 한 번 더 보이지 않게).
        private void OnDisable() => SetOverlay(false);

        private void OnDestroy()
        {
            SetOverlay(false);
            if (_ticker != null)
            {
                _ticker.Owner = null;
                Destroy(_ticker.gameObject);
            }
            _ticker = null;
            _web = null;
        }

        public void Open(string url)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentException("주소가 비어 있습니다.", nameof(url));
            EnsureCreated();
            _requested = url;
            // 새 페이지의 로드가 끝날 때까지는 어느 출처의 메시지도 받지 않습니다(이전 문서나 이동 중인 문서가 새 주소의 출처로 통과하지 않게).
            CurrentUrl = null;
            _web.LoadURL(url);
        }

        public void Show() => gameObject.SetActive(true);

        public void Hide() => gameObject.SetActive(false);

        /// <summary>패널을 숨기고 <see cref="Closed"/>를 냅니다. 웹뷰는 다시 열 수 있게 유지합니다.</summary>
        public void Close()
        {
            Hide();
            Closed?.Invoke();
        }

        public void ExecuteScript(string script)
        {
            // 이 라이브러리의 Mac 플러그인은 null 스크립트를 받으면 죽습니다.
            if (_web != null && !string.IsNullOrEmpty(script))
                _web.EvaluateJS(script);
        }

        // 패널이 숨겨져도 메시지를 받고 웹뷰를 숨길 수 있게, 따로 둔 숨은 오브젝트에 WebViewObject를 만듭니다.
        // (iOS는 오브젝트 이름으로 메시지를 보내므로 그 오브젝트가 늘 켜져 있어야 합니다.)
        private void EnsureCreated()
        {
            if (_ticker != null)
                return;
            var receiver = new GameObject("UnityUtilsWK_" + Guid.NewGuid().ToString("N"));
            receiver.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(receiver);
            _ticker = receiver.AddComponent<GreeWebViewTicker>();
            _ticker.Owner = this;
            _web = receiver.AddComponent<WebViewObject>();
            _web.Init(cb: OnMessage, err: OnError, ld: OnLoaded, enableWKWebView: true);
            _web.SetVisibility(false);
        }

        // 숨은 오브젝트의 LateUpdate에서 부릅니다. 패널 사각형과 보임 여부를 웹뷰에 맞춥니다(바뀔 때만 네이티브 호출).
        internal void Tick()
        {
            if (_web == null)
                return;
            var margins = default(OverlayMargins);
            var shown = _requested != null && _requested != Blank && IsPanelVisible() && TryMargins(out margins);
            if (shown && (!Same(margins, _margins) || Screen.width != _screenWidth || Screen.height != _screenHeight))
            {
                _margins = margins;
                _screenWidth = Screen.width;
                _screenHeight = Screen.height;
                ApplyMargins(margins);
            }
            SetOverlay(shown);
        }

        private void ApplyMargins(OverlayMargins m)
        {
#if UNITY_IOS && !UNITY_EDITOR
            // 비율로 넘겨야 Unity 렌더 해상도와 기기 해상도가 달라도 패널 자리와 맞습니다.
            _web.SetMargins(m.Left, m.Top, m.Right, m.Bottom, true);
#else
            // 라이브러리는 여백 값이 같으면 다시 계산하지 않아, 화면 크기만 바뀐 경우(전체 화면 패널 등) 웹뷰가 옛 크기로 남습니다.
            // Mac은 relative 값을 계산에 쓰지 않고 그 비교에만 쓰므로, 부를 때마다 뒤집어 늘 다시 계산하게 합니다.
            _marginFlip = !_marginFlip;
            _web.SetMargins(m.Left, m.Top, m.Right, m.Bottom, _marginFlip);
#endif
        }

        private void SetOverlay(bool shown)
        {
            if (shown == _overlayShown || _web == null)
                return;
            _overlayShown = shown;
            _web.SetVisibility(shown);
            if (!shown)
                DropPendingKeys();
        }

        // Mac에서 라이브러리는 웹뷰에 포커스가 있으면 숨은 동안에도 키 입력을 모아 두었다가 다시 보일 때 보냅니다.
        // 숨길 때 포커스와 모아 둔 글자를 지웁니다. 비공개 필드라 이름이 바뀐 버전에서는 건너뜁니다.
        private void DropPendingKeys()
        {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(WebViewObject);
            var focus = type.GetField("hasFocus", flags);
            if (focus != null && focus.FieldType == typeof(bool))
                focus.SetValue(_web, false);
            var input = type.GetField("inputString", flags);
            if (input != null && input.FieldType == typeof(string))
                input.SetValue(_web, string.Empty);
#endif
        }

        private bool IsPanelVisible()
        {
            if (!isActiveAndEnabled)
                return false;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.enabled || !canvas.rootCanvas.enabled)
                return false;
            GetComponentsInParent(true, Groups);
            var visible = true;
            // 가까운 부모부터 옵니다. ignoreParentGroups를 만나면 그 위는 보지 않습니다.
            foreach (var group in Groups)
            {
                if (!group.enabled)
                    continue;
                if (group.alpha <= 0f)
                {
                    visible = false;
                    break;
                }
                if (group.ignoreParentGroups)
                    break;
            }
            Groups.Clear();
            return visible;
        }

        private bool TryMargins(out OverlayMargins margins)
        {
            margins = default;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
                return false;
            canvas = canvas.rootCanvas;
            if (canvas.renderMode == RenderMode.WorldSpace)
                return false;
            // 카메라가 없는 Screen Space - Camera 캔버스는 Unity가 오버레이처럼 그리므로 모서리가 이미 화면 좌표입니다.
            var cam = canvas.renderMode == RenderMode.ScreenSpaceCamera ? canvas.worldCamera : null;
            ((RectTransform)transform).GetWorldCorners(Corners);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            // 패널이 돌아가 있어도 네 모서리를 모두 감싸는 사각형을 씁니다.
            foreach (var corner in Corners)
            {
                Vector2 p = cam != null ? RectTransformUtility.WorldToScreenPoint(cam, corner) : (Vector2)corner;
                x0 = Mathf.Min(x0, p.x);
                y0 = Mathf.Min(y0, p.y);
                x1 = Mathf.Max(x1, p.x);
                y1 = Mathf.Max(y1, p.y);
            }
            margins = OverlayLayout.Margins(Screen.width, Screen.height, x0, y0, x1, y1);
            return !margins.IsEmpty;
        }

        private static bool Same(OverlayMargins a, OverlayMargins b) =>
            a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

        private void OnLoaded(string url)
        {
            // 세션을 내리려고 연 빈 페이지의 완료 알림이 새 주소를 연 뒤에 늦게 올 수 있습니다. 그것을 새 페이지의 완료로 보지 않습니다.
            if (url == Blank && _requested != Blank)
                return;
            // 주소는 최상위 페이지의 로드가 끝났을 때만 확정합니다(TLab 어댑터와 같음). 이동 시작 알림은 하위 프레임에서도 와서 쓰지 않습니다.
            CurrentUrl = string.IsNullOrEmpty(url) ? null : url;
            _web.EvaluateJS(WebScripts.Shim);
            _web.EvaluateJS("window.unityUtils&&window.unityUtils._setTransport(function(t){window.Unity.call(" +
                            (PageReportsActivation ? ActivationFlag + "+" : "") + Outgoing + ");});");
            PageLoaded?.Invoke(CurrentUrl);
        }

        // 라이브러리는 Android가 아닌 빌드 대상에서 받은 문자열에 URL 디코딩을 한 번 합니다.
        // 그대로 보내면 값 안의 %2F·%22 같은 글자가 바뀌어 JSON이 깨지므로, 그 경우에만 한 번 인코딩해 보냅니다.
#if UNITY_ANDROID
        private const string Outgoing = "t";
#else
        private const string Outgoing = "encodeURIComponent(t)";
#endif

        // iOS에서는 터치가 네이티브 웹뷰로 가서 Unity가 누름을 알 수 없습니다. 그래서 페이지가 메시지 앞에 사용자 활성화 여부를 한 글자로 붙여 보냅니다.
        // 페이지가 스스로 알리는 값이라 페이지 안 스크립트가 꾸밀 수 있습니다. 믿을 수 있는 페이지만 여세요.
        private static bool PageReportsActivation => Application.platform == RuntimePlatform.IPhonePlayer;

        private const string ActivationFlag = "(navigator.userActivation&&navigator.userActivation.isActive?'1':'0')";

        private void OnMessage(string message)
        {
            if (PageReportsActivation)
            {
                // 표시가 없는 메시지(전송 함수를 거치지 않은 호출)는 그대로 넘겨 Bridge가 형식 오류로 다루게 합니다.
                if (!string.IsNullOrEmpty(message) && (message[0] == '0' || message[0] == '1'))
                {
                    if (message[0] == '1')
                        Activation.Notify();
                    message = message.Substring(1);
                }
            }
            MessageReceived?.Invoke(message);
        }

        private void OnError(string error)
        {
            if (error == ProcessGone)
            {
                // 웹 내용 프로세스가 죽으면 페이지가 사라집니다. 준비된 것처럼 남지 않게 패널에 알립니다.
                CurrentUrl = null;
                Context?.ReportFailure("웹뷰(WKWebView)의 웹 프로세스가 종료됐습니다.\n패널을 다시 만들거나 앱을 다시 시작하세요.");
                return;
            }
            // 오류 문구에는 주소가 들어 있을 수 있어 그대로 남기지 않습니다.
            Debug.LogWarning("[UnityUtils] 웹뷰(WKWebView)가 페이지를 불러오지 못했습니다.", this);
        }
    }

    /// <summary>패널이 꺼져 있어도 매 프레임 <see cref="GreeWebView"/>를 돌리는 숨은 오브젝트입니다.</summary>
    [AddComponentMenu("")]
    public sealed class GreeWebViewTicker : MonoBehaviour
    {
        internal GreeWebView Owner;

        private void LateUpdate()
        {
            // 주인이 한 번도 켜지지 않은 채 파괴되면 주인의 OnDestroy가 불리지 않으므로 여기서 스스로 정리합니다.
            if (Owner == null)
                Destroy(gameObject);
            else
                Owner.Tick();
        }
    }
}
