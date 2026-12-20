// TLabWebView(Android WebView)를 IWebView로 감싸는 어댑터(Quest)
using System;
using TLab.WebView;
using UnityEngine;
using UnityEngine.Events;

namespace UnityUtils.WebView.Tlab
{
    /// <summary>
    /// TLab의 BrowserContainer를 IWebView로 씁니다. 편집기에서는 TLab이 페이지를 그리지 않으므로 Android 기기에서 확인합니다.
    /// 입력은 TLab의 BrowserInputListener가 맡고, 같은 화면에 PointerActivation을 붙여 사용자 활성화를 기록합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TlabWebView : MonoBehaviour, IWebView
    {
        private const string ReceiverMethod = nameof(TlabMessageReceiver.OnUnityUtilsMessage);

        [Tooltip("TLab BrowserContainer. 비우면 같은 오브젝트에서 찾습니다.")]
        [SerializeField] private BrowserContainer container;

        [Tooltip("보이기·숨기기 대상. 비우면 BrowserContainer의 오브젝트입니다.")]
        [SerializeField] private GameObject panel;

        private TlabMessageReceiver _receiver;
        private string _pendingUrl;

        public string CurrentUrl { get; private set; }
        public bool IsVisible => Panel.activeSelf;
        public UserActivation Activation { get; } = new UserActivation();

        public event Action<string> MessageReceived;
        public event Action<string> PageLoaded;
        public event Action Closed;

        /// <summary>코드로 구성할 때 Awake 전에 넣는 컨테이너입니다.</summary>
        internal BrowserContainer Container
        {
            set => container = value;
        }

        private Browser Browser => container.browser;

        // IsInitialized()는 네이티브 준비만 보고, LoadUrl은 내부 상태가 Initialized일 때만 동작합니다.
        // 그 사이에 주소를 넘기면 무시되므로 내부 상태로 판단합니다.
        private bool IsReady => Browser.state == FragmentCapture.State.Initialized;
        private GameObject Panel => panel != null ? panel : container.gameObject;

        private void Awake()
        {
            if (container == null)
                container = GetComponent<BrowserContainer>();
            if (container == null || container.browser == null)
                throw new InvalidOperationException("TlabWebView에 BrowserContainer(브라우저 포함)가 지정되지 않았습니다.");

            // unitySendMessage는 이름으로 활성 오브젝트를 찾으므로, 패널을 숨겨도 받을 수 있게 별도 루트 오브젝트를 둡니다.
            var receiverObject = new GameObject("UnityUtilsTlab_" + Guid.NewGuid().ToString("N"));
            receiverObject.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(receiverObject);
            _receiver = receiverObject.AddComponent<TlabMessageReceiver>();
            _receiver.Owner = this;

            // 코드로 붙인 Browser는 직렬화 기본값이 비어 이벤트가 null일 수 있습니다.
            var callback = Browser.eventCallback;
            if (callback != null)
            {
                if (callback.onPageFinish == null)
                    callback.onPageFinish = new UnityEvent<string>();
                callback.onPageFinish.AddListener(OnPageFinish);
            }
            else
            {
                Debug.LogWarning("[UnityUtils] TLab Browser의 eventCallback이 비어 있어 로드 완료를 받을 수 없습니다.");
            }
        }

        private void Start()
        {
            if (!Browser.IsInitialized())
                Browser.Init();
        }

        private void OnDestroy()
        {
            if (container != null && container.browser != null && container.browser.eventCallback?.onPageFinish != null)
                container.browser.eventCallback.onPageFinish.RemoveListener(OnPageFinish);
            if (_receiver != null)
                Destroy(_receiver.gameObject);
        }

        // 패널이 숨겨져도 이벤트를 받도록 수신 오브젝트의 Update에서 부릅니다.
        internal void Tick()
        {
            if (container == null || !IsReady)
                return;
            Browser.DispatchMessageQueue();
            if (_pendingUrl != null)
            {
                var url = _pendingUrl;
                _pendingUrl = null;
                Browser.LoadUrl(url);
            }
        }

        public void Open(string url)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentException("주소가 비어 있습니다.", nameof(url));
            if (IsReady)
                Browser.LoadUrl(url);
            else
                _pendingUrl = url;
        }

        public void Show() => Panel.SetActive(true);

        public void Hide() => Panel.SetActive(false);

        /// <summary>패널을 숨기고 <see cref="Closed"/>를 냅니다.</summary>
        public void Close()
        {
            Hide();
            Closed?.Invoke();
        }

        public void ExecuteScript(string script) => Browser.EvaluateJS(script);

        private void OnPageFinish(string url)
        {
            CurrentUrl = Browser.GetUrl() ?? url;
            Browser.EvaluateJS(WebScripts.Shim);
            Browser.EvaluateJS(
                "window.unityUtils&&window.unityUtils._setTransport(function(t){window.tlab.unitySendMessage('" +
                _receiver.gameObject.name + "','" + ReceiverMethod + "',t);});");
            PageLoaded?.Invoke(CurrentUrl);
        }

        internal void Receive(string message) => MessageReceived?.Invoke(message);
    }
}
