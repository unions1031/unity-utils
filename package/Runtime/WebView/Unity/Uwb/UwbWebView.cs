// UnityWebBrowser(UWB)를 IWebView로 감싸는 어댑터(PC VR·데스크톱)
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using VoltstroStudios.UnityWebBrowser.Communication;
using VoltstroStudios.UnityWebBrowser.Core;
using VoltstroStudios.UnityWebBrowser.Helper;
#if UNITY_UTILS_UWB_PIPES
using VoltstroStudios.UnityWebBrowser.Communication.Pipes;
#endif

namespace UnityUtils.WebView.Uwb
{
    /// <summary>
    /// UWB 클라이언트 관리자(WebBrowserUIFull 또는 WebBrowserUIBasic)를 IWebView로 씁니다.
    /// 페이지 로드가 끝날 때마다 shim과 전송 함수를 넣은 뒤 <see cref="PageLoaded"/>를 냅니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UwbWebView : MonoBehaviour, IWebView
    {
        /// <summary>페이지가 Unity로 메시지를 보낼 때 부르는 UWB JS 메서드 이름입니다.</summary>
        public const string JsMethodName = "unityUtilsMessage";

        // UWB는 ExecuteJs 호출을 스레드 풀에서 따로 보내 순서를 보장하지 않습니다. 전송 설정이 shim보다 먼저 실행되면
        // 아무 일도 하지 않아 페이지 메시지가 대기열에 남으므로, shim과 전송 설정을 한 스크립트로 보냅니다.
        private const string InjectScript = WebScripts.Shim +
            "\nwindow.unityUtils._setTransport(function(t){uwb.ExecuteJsMethod('" + JsMethodName + "',t);});";

        [Tooltip("UWB 클라이언트 관리자. 비우면 같은 오브젝트에서 찾습니다.")]
        [SerializeField] private BaseUwbClientManager browser;

        [Tooltip("보이기·숨기기 대상. 비우면 클라이언트 관리자의 오브젝트입니다.")]
        [SerializeField] private GameObject panel;

        [Tooltip("웹뷰마다 통신 채널(파이프 이름·포트)과 캐시·로그 파일을 나눕니다. 웹뷰를 여러 개 쓸 때 필요합니다.")]
        [SerializeField] private bool separateInstance = true;

        private const int ReleaseTimeoutMs = 100;

        private CommunicationLayer _channelCopy;
        private CacheFolderClaim _cache;
        private string _pendingUrl;
        private bool _connected;
        private readonly List<string> _scripts = new List<string>();
        private bool _flushPosted;

        public string CurrentUrl { get; private set; }
        public bool IsVisible => Panel.activeSelf;
        public UserActivation Activation { get; } = new UserActivation();

        public event Action<string> MessageReceived;
        public event Action<string> PageLoaded;
        public event Action Closed;

        /// <summary>
        /// 페이지 확대 비율입니다(1이면 그대로). 생성기가 화면 패널의 캔버스 배율을 넣습니다.
        /// CEF는 확대를 호스트별로 기억하므로 페이지가 바뀔 때마다 다시 줍니다.
        /// </summary>
        public float PageScale { get; set; } = 1f;

        /// <summary>감싼 UWB 클라이언트 관리자입니다(입력 컴포넌트가 씁니다).</summary>
        public BaseUwbClientManager Browser => browser != null ? browser : (browser = GetComponent<BaseUwbClientManager>());

        private GameObject Panel => panel != null ? panel : browser.gameObject;

        private void Awake()
        {
            if (browser == null)
                browser = GetComponent<BaseUwbClientManager>();
            if (browser == null)
                throw new InvalidOperationException("UwbWebView에 UWB 클라이언트 관리자가 지정되지 않았습니다.");

            // 클라이언트 관리자의 Start(엔진 시작) 전에 통신 설정과 JS 메서드를 준비해야 합니다.
            var client = browser.browserClient;
            if (separateInstance)
            {
                SeparateChannel(client);
                SeparateCache(client);
            }
            client.jsMethodManager.jsMethodsEnable = true;
            client.RegisterJsMethod<string>(JsMethodName, OnJsMessage);
            client.OnClientConnected += OnClientConnected;
            client.OnUrlChanged += OnUrlChanged;
            client.OnLoadStart += OnLoadStart;
            client.OnLoadFinish += OnLoadFinish;
        }

        /// <summary>이 웹뷰만 쓰는 입력 처리기입니다. 웹뷰와 함께 지웁니다.</summary>
        internal ScriptableObject OwnedInput { get; set; }

        private void OnDestroy()
        {
            if (OwnedInput != null)
                Destroy(OwnedInput);
            if (_channelCopy != null)
                Destroy(_channelCopy);
            if (browser == null)
            {
                _cache?.Dispose();
                return;
            }
            var client = browser.browserClient;
            client.OnClientConnected -= OnClientConnected;
            client.OnUrlChanged -= OnUrlChanged;
            client.OnLoadStart -= OnLoadStart;
            client.OnLoadFinish -= OnLoadFinish;
            // 클라이언트 관리자가 뒤에 다시 불러도 한 번만 정리합니다. 대기를 풀려면 정리가 먼저 끝나 있어야 합니다.
            client.Dispose();
            // 다른 앱이 바로 가져갈 수 있으므로 엔진을 끝낸 뒤에 폴더를 놓습니다.
            _cache?.Dispose();
            ReleaseListener(client.communicationLayer);
        }

        /// <summary>
        /// UWB는 엔진이 연결돼 있지 않을 때(시작 직후, 엔진이 죽은 뒤) 파이프에서 다음 연결을 끝없이 기다리고, 정리해도 그 대기를 풀지 않습니다.
        /// 그 스레드가 남으면 앱을 꺼도 프로세스가 끝나지 않으므로, 빈 연결을 한 번 보내 대기를 끝냅니다. 정리된 뒤라 다시 기다리지 않습니다.
        /// </summary>
        private static void ReleaseListener(CommunicationLayer layer)
        {
#if UNITY_UTILS_UWB_PIPES
            if (!(layer is PipesCommunicationLayer pipes))
                return;
            try
            {
                using (var pipe = new NamedPipeClientStream(".", pipes.outPipeName, PipeDirection.InOut))
                    pipe.Connect(ReleaseTimeoutMs);
            }
            catch (Exception)
            {
                // 기다리는 쪽이 없으면(이미 끝남) 연결되지 않는 것이 정상입니다.
            }
#endif
        }

        public void Open(string url)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentException("주소가 비어 있습니다.", nameof(url));
            if (_connected)
                browser.browserClient.LoadUrl(url);
            else
                _pendingUrl = url;
        }

        public void Show() => Panel.SetActive(true);

        public void Hide() => Panel.SetActive(false);

        /// <summary>패널을 숨기고 <see cref="Closed"/>를 냅니다. 엔진은 다시 열 수 있게 유지합니다.</summary>
        public void Close()
        {
            Hide();
            Closed?.Invoke();
        }

        public void ExecuteScript(string script)
        {
            if (!_connected)
            {
                Debug.LogWarning("[UnityUtils] 웹뷰가 아직 연결되지 않아 스크립트를 실행하지 않았습니다.");
                return;
            }
            Enqueue(script);
        }

        // UWB는 ExecuteJs 호출을 스레드 풀에서 따로 보내 순서를 보장하지 않습니다(연달아 보낸 이벤트의 순서가 바뀜).
        // 그래서 모아 두었다가 메인 스레드의 다음 차례에 한 스크립트로 묶어 보냅니다. 패널이 꺼져 있어도 보내야 하므로 Update를 쓰지 않습니다.
        private void Enqueue(string script)
        {
            _scripts.Add(script);
            if (_flushPosted)
                return;
            var context = SynchronizationContext.Current;
            if (context == null)
            {
                Flush();
                return;
            }
            _flushPosted = true;
            context.Post(_ => Flush(), null);
        }

        private void Flush()
        {
            _flushPosted = false;
            if (_scripts.Count == 0)
                return;
            var script = WebScripts.Batch(_scripts);
            _scripts.Clear();
            // 보내기 전에 이 컴포넌트나 브라우저가 파괴됐으면 버립니다.
            if (this != null && browser != null && _connected)
                browser.browserClient.ExecuteJs(script);
        }

        // CEF의 확대 비율은 1.2의 거듭제곱입니다(UWB의 SetZoomLevelPercent는 식이 달라 쓰지 않습니다).
        private void ApplyPageScale()
        {
            // 배율이 1이어도 0단계를 줍니다. 전에 다른 배율로 열었던 호스트는 캐시에 확대가 남아 있을 수 있습니다.
            if (PageScale > 0f)
                browser.browserClient.SetZoomLevel(Mathf.Abs(PageScale - 1f) > 0.01f ? Math.Log(PageScale) / Math.Log(1.2) : 0.0);
        }

        /// <summary>
        /// 같은 통신 에셋을 두 웹뷰가 같이 쓰면 두 번째 엔진이 시작되지 않으므로(UWB가 "already in use"로 거절),
        /// 에셋을 복사해 고유한 파이프 이름이나 빈 포트를 줍니다. 모르는 통신 방식은 그대로 둡니다.
        /// </summary>
        private void SeparateChannel(WebBrowserClient client)
        {
            switch (client.communicationLayer)
            {
                case TCPCommunicationLayer tcp:
                {
                    var copy = Instantiate(tcp);
                    FreePorts(out copy.inPort, out copy.outPort);
                    _channelCopy = copy;
                    break;
                }
#if UNITY_UTILS_UWB_PIPES
                case PipesCommunicationLayer pipes:
                {
                    var copy = Instantiate(pipes);
                    var suffix = Guid.NewGuid().ToString("N");
                    copy.inPipeName = pipes.inPipeName + suffix;
                    copy.outPipeName = pipes.outPipeName + suffix;
                    _channelCopy = copy;
                    break;
                }
#endif
                default:
                    return;
            }
            client.communicationLayer = _channelCopy;
        }

        /// <summary>
        /// 첫 웹뷰는 UWB 기본 캐시 폴더를 그대로 쓰고, 동시에 뜬 두 번째부터는 "-2", "-3" 폴더와 로그 파일을 줍니다.
        /// CEF는 한 폴더를 한 프로세스만 쓸 수 있어, 같은 앱을 하나 더 켠 경우에도 나눕니다.
        /// 번호는 생성 순서로 정해지므로 같은 장면이면 실행할 때마다 같은 폴더(쿠키·저장소)를 씁니다.
        /// </summary>
        private void SeparateCache(WebBrowserClient client)
        {
            var dir = WebBrowserUtils.GetAdditionFilesDirectory();
            var basePath = client.CachePath?.FullName ?? Path.Combine(dir, "UWBCache");
            _cache = CacheFolderClaim.Take(basePath);
            var n = _cache.Number;
            if (n == 1)
                return;
            client.CachePath = new FileInfo(_cache.Path);
            if (client.engine != null)
            {
                var name = Path.GetFileNameWithoutExtension(client.engine.GetEngineExecutableName());
                client.LogPath = new FileInfo(Path.Combine(dir, name + "-" + n + ".log"));
            }
        }

        // 두 포트를 동시에 잡았다가 놓아 서로 다른 빈 포트를 고릅니다.
        private static void FreePorts(out int first, out int second)
        {
            var a = new TcpListener(IPAddress.Loopback, 0);
            var b = new TcpListener(IPAddress.Loopback, 0);
            a.Start();
            b.Start();
            first = ((IPEndPoint)a.LocalEndpoint).Port;
            second = ((IPEndPoint)b.LocalEndpoint).Port;
            a.Stop();
            b.Stop();
        }

        private void OnClientConnected()
        {
            _connected = true;
            if (_pendingUrl == null)
                return;
            var url = _pendingUrl;
            _pendingUrl = null;
            browser.browserClient.LoadUrl(url);
        }

        private void OnUrlChanged(string url) => CurrentUrl = url;

        private void OnLoadStart(string url) => ApplyPageScale();

        private void OnLoadFinish(string url)
        {
            CurrentUrl = url;
            ApplyPageScale();
            // 이전 페이지에 보내려던 스크립트는 버리고, shim을 맨 앞에 둡니다. PageLoaded 처리기가 보내는 스크립트는 그 뒤에 같은 묶음으로 갑니다.
            _scripts.Clear();
            Enqueue(InjectScript);
            PageLoaded?.Invoke(url);
        }

        private void OnJsMessage(string message) => MessageReceived?.Invoke(message);
    }
}
