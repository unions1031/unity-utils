// 장면에 놓고 주소만 넣으면 데스크톱·PC VR·Quest에서 같은 방식으로 뜨는 웹뷰 패널(Bridge 내장)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityUtils.Bridge;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰 패널입니다. 캔버스 안 RectTransform에 붙이면 실행할 때 환경에 맞는 웹뷰 라이브러리
    /// (Windows → UWB, Android → TLab)를 자식 오브젝트에 구성합니다.
    /// 월드 공간 캔버스면 VR 레이 입력, 화면 캔버스면 마우스·키보드 입력을 씁니다.
    /// <para>웹 페이지와는 <see cref="Bridge"/>(명령 등록)와 <see cref="SendEvent"/>(이벤트)로 주고받습니다.</para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class WebViewPanel : MonoBehaviour
    {
        [Tooltip("열 주소. 사이트를 지정하면 그 사이트 안 경로(예: /index.html)입니다.")]
        [SerializeField] private string url = "https://example.com/";

        [Tooltip("앱에 넣은 웹 파일을 내보내는 사이트. 지정하면 주소는 경로로 쓰고, 사이트 출처를 허용합니다.")]
        [SerializeField] private LocalWebSite site;

        [Tooltip("시작할 때 주소를 엽니다.")]
        [SerializeField] private bool openOnStart = true;

        [Tooltip("Bridge 메시지를 받을 출처(예: https://example.com). 비우면 주소의 출처만 받습니다.")]
        [SerializeField] private List<string> allowedOrigins = new List<string>();

        [Tooltip("Windows(UWB)에서 CEF 샌드박스를 끕니다. 일부 PC에서 페이지가 안 그려질 때만 켜세요.")]
        [SerializeField] private bool disableSandbox;

        [Tooltip("허용 출처(위 목록, 사이트, 주소의 출처) 밖으로 이동하면 이전 페이지로 되돌립니다. 되돌려도 곧바로 다시 벗어나면 페이지를 내립니다.")]
        [SerializeField] private bool restrictNavigation;

        [Tooltip("Windows(UWB) 화면 패널에서 캔버스 배율만큼 페이지를 확대합니다. 배율이 높은 화면(4K 등)에서도 페이지가 패널 크기(캔버스 단위)를 폭으로 봅니다.")]
        [SerializeField] private bool scalePageWithCanvas = true;

        [Tooltip("페이지 로드가 끝날 때(주소)")]
        [SerializeField] private UnityEvent<string> pageLoaded = new UnityEvent<string>();

        [Tooltip("웹 페이지가 close를 부르거나 Close()로 닫힐 때")]
        [SerializeField] private UnityEvent closed = new UnityEvent();

        private BridgeRouter _router;
        private WebViewBridge _bridge;
        private string _pendingUrl;
        private bool _pageReady;
        private bool _unloaded;
        private GameObject _host;
        private NavigationGuard _guard;
        private GameObject _blockedNotice;

        /// <summary>
        /// 웹 페이지가 부를 명령을 등록하는 곳입니다. Awake에서부터 쓸 수 있습니다.
        /// 허용 출처는 처음 쓸 때 정해지므로, 그 뒤에 다른 출처의 주소를 열면 그 페이지의 메시지는 받지 않습니다.
        /// </summary>
        public BridgeRouter Bridge => _router ?? (_router = CreateRouter());

        /// <summary>구성된 웹뷰입니다. Start 전이나 쓸 수 있는 라이브러리가 없으면 null입니다.</summary>
        public IWebView View { get; private set; }

        /// <summary>쓰고 있는 웹뷰 라이브러리 이름(UWB, TLab)입니다. Start 전이나 없으면 null입니다.</summary>
        public string BackendName { get; private set; }

        /// <summary>페이지 로드가 끝나 이벤트를 보낼 수 있는지입니다.</summary>
        public bool IsPageReady => _pageReady;

        public string CurrentUrl => View?.CurrentUrl;

        // 아래 설정은 코드로 패널을 만들 때 Start 전에 바꿉니다. 허용 출처는 Bridge를 처음 쓸 때 정해집니다.

        /// <summary>시작할 때 열 주소(사이트가 있으면 경로)입니다.</summary>
        public string Url
        {
            get => url;
            set => url = value;
        }

        public LocalWebSite Site
        {
            get => site;
            set => site = value;
        }

        public bool OpenOnStart
        {
            get => openOnStart;
            set => openOnStart = value;
        }

        public List<string> AllowedOrigins => allowedOrigins;

        /// <summary>
        /// 웹 통신 규격입니다(design.md 3.7). 비우면 기본 규격(<c>window.unityUtils</c>)만 씁니다.
        /// 바꿔 끼운 규격은 기본 규격 위에 더해지고, 이벤트(<see cref="SendEvent"/>)는 이 규격으로 보냅니다. Start 전에 정합니다.
        /// </summary>
        public IBridgeProtocol Protocol { get; set; }

        public bool DisableSandbox
        {
            get => disableSandbox;
            set => disableSandbox = value;
        }

        /// <summary>
        /// 허용 출처 밖으로 이동한 페이지를 되돌릴지입니다. 로드가 끝난 주소를 보고 되돌리므로 그 페이지가 잠깐 보일 수 있고,
        /// 페이지 안 프레임(iframe)의 이동은 다루지 않습니다.
        /// </summary>
        public bool RestrictNavigation
        {
            get => restrictNavigation;
            set => restrictNavigation = value;
        }

        /// <summary>화면 패널에서 캔버스 배율만큼 페이지를 확대할지입니다(UWB). Start 전에 정합니다.</summary>
        public bool ScalePageWithCanvas
        {
            get => scalePageWithCanvas;
            set => scalePageWithCanvas = value;
        }

        public UnityEvent<string> PageLoaded => pageLoaded;

        public UnityEvent Closed => closed;

        /// <summary>월드 공간 캔버스 패널을 만들 때 부르는 훅입니다(XR 입력 어셈블리가 레이캐스터를 붙임).</summary>
        public static event Action<Canvas> WorldCanvasCreated;

        /// <summary>주소(사이트가 있으면 경로)를 엽니다. Start 전에 부르면 Start에서 엽니다.</summary>
        public void Open(string urlOrPath)
        {
            var resolved = Resolve(urlOrPath);
            _pageReady = false;
            _unloaded = false;
            ResetGuard();
            LoadStarted?.Invoke();
            if (View == null)
                _pendingUrl = resolved;
            else
                View.Open(resolved);
        }

        public void Show() => View?.Show();

        public void Hide() => View?.Hide();

        /// <summary>패널을 숨기고 <see cref="Closed"/>를 냅니다. <see cref="WebViewLauncher"/> 아래에 있으면 런처로 최소화합니다.</summary>
        public void Close()
        {
            if (CloseHandler == null)
            {
                View?.Close();
                return;
            }
            CloseHandler();
            closed.Invoke();
        }

        // 런처가 닫기를 최소화로 바꿉니다. 웹뷰를 끄지 않아 다시 열면 같은 페이지가 그대로 보입니다.
        internal Action CloseHandler { get; set; }

        // 앱이 새 주소를 열기 시작할 때(Open, 닫은 뒤 다시 불러오기, Start의 첫 주소) 냅니다. 런처가 안 읽음 표시를 지웁니다.
        // 페이지 안 링크 이동과 View.Open 직접 호출에서는 내지 않습니다.
        internal event Action LoadStarted;

        // 런처의 Close: 웹 세션을 끝내려고 빈 페이지로 바꿉니다. 웹뷰 엔진은 그대로 두고, 빈 페이지 로드는 PageLoaded로 내지 않습니다.
        internal void Unload()
        {
            _pendingUrl = null;
            _pageReady = false;
            _unloaded = true;
            ResetGuard();
            View?.Open("about:blank");
        }

        // 새 주소를 열거나 세션을 내리면 이동 막기의 기억(마지막 허용 주소, 되돌린 시각)과 막았다는 안내를 지웁니다.
        private void ResetGuard()
        {
            _guard = null;
            if (_blockedNotice != null)
                Destroy(_blockedNotice);
            _blockedNotice = null;
        }

        // 런처가 Close 뒤 다시 열 때 설정한 주소를 새로 불러옵니다.
        internal void Reload()
        {
            if (!string.IsNullOrEmpty(url))
                Open(url);
        }

        // 런처 버튼 캔버스처럼 패널 밖의 월드 캔버스에도 XR 레이캐스터를 붙입니다.
        internal static void PrepareWorldCanvas(Canvas canvas) => WorldCanvasCreated?.Invoke(canvas);

        /// <summary>
        /// 웹 페이지에 이벤트를 보냅니다(페이지는 <c>unityUtils.on(name, handler)</c>로 받음).
        /// 페이지가 준비되기 전에 보낸 이벤트는 버립니다. 페이지가 준비됐다고 알리는 명령을 등록해 그 뒤에 보내세요.
        /// </summary>
        /// <returns>보냈으면 true</returns>
        public bool SendEvent(string name, object payload = null)
        {
            if (_bridge == null || !_pageReady)
                return false;
            _bridge.SendEvent(name, payload);
            return true;
        }

        private void Start()
        {
            var router = Bridge;
            var backend = WebViewBackends.FindSupported();
            if (backend == null)
            {
                var names = string.Join(", ", WebViewBackends.Names);
                var message = "이 환경에서 쓸 웹뷰 라이브러리가 없습니다.\n" +
                              (names.Length > 0 ? "설치됨: " + names + "(이 플랫폼 미지원)\n" : "") +
                              "Windows는 UnityWebBrowser, Android는 TLabWebView, Mac·iOS는 unity-webview를 설치하세요(README 참고).";
                Debug.LogWarning("[UnityUtils] " + message.Replace("\n", " "), this);
                ShowNotice(message);
                return;
            }

            var host = new GameObject("WebView (" + backend.Name + ")", typeof(RectTransform), typeof(RawImage));
            host.SetActive(false);
            _host = host;
            var rect = (RectTransform)host.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var canvas = GetComponentInParent<Canvas>();
            var world = canvas != null && canvas.renderMode == RenderMode.WorldSpace;
            if (world)
                WorldCanvasCreated?.Invoke(canvas.rootCanvas);

            var pageScale = !world && canvas != null && scalePageWithCanvas ? canvas.scaleFactor : 1f;
            var view = backend.Create(new WebViewPanelContext(host, world, PixelSize(canvas, world), disableSandbox, OnBackendFailed, pageScale));
            if (view == null)
            {
                // 이 라이브러리가 이 패널 종류를 못 띄우는 경우입니다(예: 화면 위에 덮는 웹뷰와 월드 공간 패널).
                var unsupported = backend.Name + " 웹뷰는 " + (world ? "월드 공간" : "화면") + " 패널에서 쓸 수 없습니다.";
                Debug.LogWarning("[UnityUtils] " + unsupported, this);
                _host = null;
                Destroy(host);
                ShowNotice(unsupported);
                return;
            }
            BackendName = backend.Name;
            View = view;
            _bridge = new WebViewBridge(View, router, null, Protocol);
            _bridge.ProtocolFailed += e => Debug.LogException(e, this);
            View.PageLoaded += OnPageLoaded;
            View.Closed += OnClosed;
            host.SetActive(true);

            if (_pendingUrl == null && openOnStart && !_unloaded && !string.IsNullOrEmpty(url))
                _pendingUrl = Resolve(url);
            if (_pendingUrl != null)
            {
                LoadStarted?.Invoke();
                View.Open(_pendingUrl);
                _pendingUrl = null;
            }
        }

        private void OnDestroy()
        {
            _bridge?.Dispose();
            if (View != null)
            {
                View.PageLoaded -= OnPageLoaded;
                View.Closed -= OnClosed;
            }
        }

        private void OnPageLoaded(string loaded)
        {
            if (_unloaded)
                return;
            // 빈 페이지는 엔진이 시작할 때나 세션을 내린 뒤 늦게 완료가 올 수 있어 이동으로 보지 않습니다.
            // 막기를 꺼 둔 동안에도 허용한 주소는 기억해 두어, 실행 중에 켜도 되돌아갈 곳이 있게 합니다.
            if (loaded != "about:blank" && (restrictNavigation || Bridge.IsAllowedOrigin(loaded)))
            {
                _guard ??= new NavigationGuard(Bridge.IsAllowedOrigin);
                // 주소는 로그에 남기지 않습니다.
                switch (_guard.PageLoaded(loaded, out var returnTo))
                {
                    case NavigationAction.Return:
                        Debug.LogWarning("[UnityUtils] 허용하지 않은 출처로 이동해 이전 페이지로 되돌립니다.", this);
                        _pageReady = false;
                        View.Open(returnTo);
                        return;
                    case NavigationAction.Stop:
                        const string blocked = "허용하지 않은 출처로 계속 이동해 페이지를 내렸습니다.\n패널을 닫았다 다시 열거나 주소를 다시 여세요.";
                        Debug.LogWarning("[UnityUtils] " + blocked.Replace("\n", " "), this);
                        Unload();
                        _blockedNotice = ShowNotice(blocked);
                        return;
                }
            }
            _pageReady = true;
            pageLoaded.Invoke(loaded);
        }

        private void OnClosed() => closed.Invoke();

        // 엔진이 죽은 뒤에도 입력을 계속 보내면 매 프레임 오류 로그가 쌓여 편집기가 느려지므로, 웹뷰를 끄고 안내합니다.
        private void OnBackendFailed(string message)
        {
            if (_host == null || !_host.activeSelf)
                return;
            Debug.LogError("[UnityUtils] " + message.Replace("\n", " "), this);
            _pageReady = false;
            _host.SetActive(false);
            ShowNotice(message);
        }

        private BridgeRouter CreateRouter()
        {
            var origins = new List<string>();
            foreach (var origin in allowedOrigins)
            {
                if (!string.IsNullOrWhiteSpace(origin))
                    origins.Add(origin.Trim());
            }
            if (site != null)
                origins.Add(site.Origin);
            if (origins.Count == 0 && TryOrigin(url, out var fromUrl))
                origins.Add(fromUrl);
            if (origins.Count == 0)
                Debug.LogWarning("[UnityUtils] WebViewPanel에 허용 출처가 없어 웹 페이지 메시지를 받지 않습니다.", this);

            return new BridgeRouter(new BridgeOptions
            {
                AllowedOrigins = origins.Distinct().ToList(),
                OnClose = Close,
                OpenExternal = uri => Application.OpenURL(uri.AbsoluteUri),
            });
        }

        private string Resolve(string urlOrPath)
        {
            if (string.IsNullOrEmpty(urlOrPath))
                throw new ArgumentException("주소가 비어 있습니다.", nameof(urlOrPath));
            return site != null && urlOrPath.StartsWith("/", StringComparison.Ordinal) ? site.UrlFor(urlOrPath) : urlOrPath;
        }

        private static bool TryOrigin(string value, out string origin)
        {
            origin = null;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return false;
            origin = uri.GetLeftPart(UriPartial.Authority);
            return true;
        }

        // 패널 크기(캔버스 단위)를 페이지 해상도로 씁니다. 화면 캔버스는 배율을 곱해 화면 픽셀과 맞춥니다.
        private Vector2Int PixelSize(Canvas canvas, bool world)
        {
            var size = ((RectTransform)transform).rect.size;
            if (!world && canvas != null)
                size *= canvas.scaleFactor;
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(size.x), 64, 4096), Mathf.Clamp(Mathf.RoundToInt(size.y), 64, 4096));
        }

        private GameObject ShowNotice(string message)
        {

            var back = new GameObject("Notice", typeof(RectTransform), typeof(Image));
            var backRect = (RectTransform)back.transform;
            backRect.SetParent(transform, false);
            backRect.anchorMin = Vector2.zero;
            backRect.anchorMax = Vector2.one;
            backRect.offsetMin = backRect.offsetMax = Vector2.zero;
            back.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.14f, 1f);
            var go = new GameObject("Text", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(backRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24f, 24f);
            rect.offsetMax = new Vector2(-24f, -24f);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = message;
            text.raycastTarget = false;
            return back;
        }
    }
}
