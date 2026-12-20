// 웹뷰 메시지를 웹 통신 규격으로 읽어 메인 스레드의 Bridge 라우터에 연결합니다.
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityUtils.Bridge;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰와 Bridge 라우터를 잇습니다. 받은 문자열은 <see cref="IBridgeProtocol"/>(없으면 기본 규격)로 읽고,
    /// 그 규격이 null을 돌려주면 기본 규격으로 읽습니다. 응답은 요청을 읽은 규격으로, 이벤트는 지정한 규격으로 보냅니다.
    /// </summary>
    public sealed class WebViewBridge : IDisposable
    {
        private readonly IWebView _view;
        private readonly BridgeRouter _router;
        private readonly IBridgeProtocol _protocol;
        private readonly SynchronizationContext _mainThread;
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        private readonly object _gate = new object();
        private bool _disposed;
        private int _page;

        public WebViewBridge(IWebView view, BridgeRouter router, SynchronizationContext mainThread = null)
            : this(view, router, mainThread, null)
        {
        }

        /// <param name="protocol">바꿔 끼울 웹 통신 규격입니다. null이면 기본 규격만 씁니다.</param>
        public WebViewBridge(IWebView view, BridgeRouter router, SynchronizationContext mainThread, IBridgeProtocol protocol)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _mainThread = mainThread ?? SynchronizationContext.Current;
            _protocol = protocol ?? DefaultBridgeProtocol.Instance;
            _view.MessageReceived += OnMessageReceived;
            _view.PageLoaded += OnPageLoaded;
        }

        // 페이지가 바뀌면 이전 페이지 요청의 응답을 새 페이지에 보내지 않도록 번호를 올립니다.
        /// <summary>
        /// 바꿔 끼운 규격(<see cref="IBridgeProtocol"/>)이 예외를 던졌습니다. 메시지 처리와 페이지 로드 알림은 계속됩니다.
        /// 메인 스레드에서 옵니다. 패널은 이것을 로그로 남깁니다.
        /// </summary>
        public event Action<Exception> ProtocolFailed;

        // 바꿔 끼운 규격의 페이지 스크립트도 새 페이지마다 넣습니다. 규격이 실패해도 뒤 구독자(패널의 로드 알림)는 돌아야 합니다.
        private void OnPageLoaded(string url)
        {
            lock (_gate)
            {
                _page++;
                if (_disposed)
                    return;
            }
            try
            {
                var script = _protocol.PageScript;
                if (!string.IsNullOrEmpty(script))
                    _view.ExecuteScript(script);
            }
            catch (Exception e)
            {
                ProtocolFailed?.Invoke(e);
            }
        }

        private void OnMessageReceived(string message)
        {
            int page;
            lock (_gate)
            {
                if (_disposed)
                    return;
                page = _page;
            }

            var context = new BridgeContext(_view.CurrentUrl, _view.Activation.IsActive);
            if (_mainThread == null || ReferenceEquals(SynchronizationContext.Current, _mainThread))
                _ = HandleAsync(context, message, page);
            else
                _mainThread.Post(_ => { _ = HandleAsync(context, message, page); }, null);
        }

        private async Task HandleAsync(BridgeContext context, string message, int page)
        {
            try
            {
                lock (_gate)
                {
                    if (_disposed)
                        return;
                }

                if (!_router.IsAllowed(context))
                    return;
                IBridgeProtocol protocol;
                BridgeResponse response;
                if (message == null || message.Length > _router.MaxMessageLength)
                {
                    protocol = DefaultBridgeProtocol.Instance;
                    response = BridgeResponse.Failure(null, "bad_request", "잘못된 요청입니다.");
                }
                else
                {
                    var request = Read(_protocol, message);
                    protocol = _protocol;
                    if (request == null && !ReferenceEquals(_protocol, DefaultBridgeProtocol.Instance))
                    {
                        request = Read(DefaultBridgeProtocol.Instance, message);
                        protocol = DefaultBridgeProtocol.Instance;
                    }
                    response = await _router.DispatchAsync(context, request, _cancellation.Token);
                }
                if (response == null)
                    return;
                string script;
                try
                {
                    script = protocol.ResponseScript(response);
                }
                catch (Exception e)
                {
                    ProtocolFailed?.Invoke(e);
                    return;
                }
                // 응답을 보내지 않는 규격은 null이나 빈 글자를 돌려줍니다. 빈 스크립트를 받으면 죽는 웹뷰 라이브러리가 있어 실행하지 않습니다.
                if (string.IsNullOrEmpty(script))
                    return;
                lock (_gate)
                {
                    if (!_disposed && page == _page)
                        _view.ExecuteScript(script);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        public void SendEvent(string name, object payload)
        {
            lock (_gate)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(WebViewBridge));
                if (!BridgeRouter.IsValidName(name))
                    throw new ArgumentException("잘못된 이벤트 이름입니다.", nameof(name));
                var script = _protocol.EventScript(name, BridgeJson.ToToken(payload));
                if (!string.IsNullOrEmpty(script))
                    _view.ExecuteScript(script);
            }
        }

        // 규격 구현의 예외가 메시지 처리를 멈추지 않게, 읽다가 실패하면 형식이 틀린 요청(번호 없음)으로 봅니다.
        private static BridgeRequest Read(IBridgeProtocol protocol, string message)
        {
            try
            {
                return protocol.Parse(message);
            }
            catch (Exception)
            {
                return new BridgeRequest(null, null, null);
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                    return;
                _disposed = true;
                _view.MessageReceived -= OnMessageReceived;
                _view.PageLoaded -= OnPageLoaded;
                _cancellation.Cancel();
            }
        }
    }
}
