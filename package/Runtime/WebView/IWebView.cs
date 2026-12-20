// 플랫폼별 웹뷰가 제공해야 하는 공통 계약을 정의합니다.
using System;

namespace UnityUtils.WebView
{
    public interface IWebView
    {
        string CurrentUrl { get; }
        bool IsVisible { get; }
        UserActivation Activation { get; }

        void Open(string url);
        void Show();
        void Hide();
        void Close();
        void ExecuteScript(string script);

        event Action<string> MessageReceived;

        /// <summary>
        /// 페이지 로드 완료를 알립니다. 어댑터는 이 이벤트 전에 WebScripts.Shim과
        /// 자체 전송 함수를 페이지에 설치해야 합니다.
        /// </summary>
        event Action<string> PageLoaded;
        event Action Closed;
    }
}
