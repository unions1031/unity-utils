// 장면에 놓고 TextAsset 웹 파일을 등록하면 루프백 주소로 내보내는 컴포넌트(LocalWebServer 감쌈)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 앱에 넣은 웹 파일을 <c>http://127.0.0.1:포트</c>로 내보냅니다. <see cref="WebViewPanel"/>의 사이트로 지정하면
    /// 패널 주소가 이 사이트 안 경로가 되고, 허용 출처도 자동으로 들어갑니다.
    /// Unity가 TextAsset으로 가져오는 확장자(.html, .json, .txt, .bytes 등)만 쓸 수 있으므로 스크립트·스타일은 HTML 안에 넣습니다.
    /// Android는 평문 http를 막으므로 127.0.0.1을 허용하는 네트워크 보안 설정이 필요합니다(README 참고).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocalWebSite : MonoBehaviour
    {
        [Serializable]
        public struct WebFile
        {
            [Tooltip("/로 시작하는 경로. /index.html은 / 로도 열립니다.")]
            public string path;
            public TextAsset asset;
        }

        [SerializeField] private List<WebFile> files = new List<WebFile>();

        [Tooltip("0이면 빈 포트를 고릅니다.")]
        [SerializeField] private int port;

        private LocalWebServer _server;

        /// <summary>서버입니다. 처음 쓸 때 시작합니다.</summary>
        public LocalWebServer Server
        {
            get
            {
                EnsureStarted();
                return _server;
            }
        }

        /// <summary>허용 출처로 쓸 주소입니다.</summary>
        public string Origin => Server.Origin;

        /// <summary>경로의 전체 주소입니다.</summary>
        public string UrlFor(string path) => Server.UrlFor(path);

        /// <summary>실행 중에 파일을 더합니다(예: 앱이 만든 JSON).</summary>
        public void Add(string path, string text, string contentType = null) => Server.Add(path, text, contentType);

        public void Add(string path, byte[] body, string contentType = null) => Server.Add(path, body, contentType);

        private void Awake() => EnsureStarted();

        private void OnDestroy()
        {
            _server?.Dispose();
            _server = null;
        }

        private void EnsureStarted()
        {
            if (_server != null)
                return;
            var server = new LocalWebServer();
            foreach (var file in files)
            {
                if (file.asset == null)
                {
                    Debug.LogWarning("[UnityUtils] LocalWebSite에 비어 있는 파일 항목이 있습니다: " + file.path);
                    continue;
                }
                server.Add(file.path, file.asset.bytes);
            }
            server.Start(port);
            _server = server;
        }
    }
}
