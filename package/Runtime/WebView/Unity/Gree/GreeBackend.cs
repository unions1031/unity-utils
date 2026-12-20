// unity-webview(WKWebView)를 WebViewPanel 생성기로 등록하고 패널에 덮는 방식 웹뷰를 구성(Mac·iOS)
using UnityEngine;
using UnityEngine.UI;

namespace UnityUtils.WebView.Gree
{
    internal sealed class GreeBackend : WebViewBackend
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => WebViewBackends.Register(new GreeBackend());

        public override string Name => "WKWebView";

        // Windows·Android는 기존 어댑터(UWB·TLab)가 맡고, 여기서는 Apple 기기만 맡습니다.
        public override bool IsSupported =>
            Application.platform == RuntimePlatform.OSXEditor ||
            Application.platform == RuntimePlatform.OSXPlayer ||
            Application.platform == RuntimePlatform.IPhonePlayer;

        public override IWebView Create(WebViewPanelContext context)
        {
            // 화면 위에 덮는 방식이라 월드 공간 패널은 못 띄웁니다. null을 돌려주면 패널이 안내를 띄웁니다.
            if (context.WorldSpace)
                return null;
            var host = context.Host;
            // 웹뷰는 이 화면 위에 따로 덮입니다. 호스트의 빈 화면은 투명하게 두되 누름(사용자 활성화)은 계속 받습니다.
            host.GetComponent<RawImage>().color = Color.clear;
            var view = host.AddComponent<GreeWebView>();
            view.Context = context;
            host.AddComponent<PointerActivation>().WebView = view;
            return view;
        }
    }
}
