// TLab을 WebViewPanel 생성기로 등록하고 패널에 TLab 웹뷰·입력·BrowserManager를 구성(Android)
using System;
using System.Reflection;
using TLab.WebView;
using UnityEngine;
using UnityEngine.UI;

namespace UnityUtils.WebView.Tlab
{
    internal sealed class TlabBackend : WebViewBackend
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => WebViewBackends.Register(new TlabBackend());

        public override string Name => "TLab";

        // TLab은 편집기에서 그려지지 않으므로 Android 기기에서만 씁니다.
        public override bool IsSupported => Application.platform == RuntimePlatform.Android;

        public override IWebView Create(WebViewPanelContext context)
        {
            var host = context.Host;
            if (UnityEngine.Object.FindFirstObjectByType<BrowserManager>() == null)
                new GameObject("TLab BrowserManager").AddComponent<BrowserManager>();

            var browser = host.AddComponent<TlabPanelBrowser>();
            browser.Configure(host.GetComponent<RawImage>(), context.PixelSize);
            var container = host.AddComponent<BrowserContainer>();
            SetPrivate(container, "m_browser", browser);
            SetPrivate(host.AddComponent<BrowserInputListener>(), "m_container", container);

            var view = host.AddComponent<TlabWebView>();
            view.Container = container;
            host.AddComponent<PointerActivation>().WebView = view;
            return view;
        }

        // TLab 1.0의 BrowserContainer·BrowserInputListener는 참조를 인스펙터로만 받으므로 직렬화 필드에 넣습니다.
        private static void SetPrivate(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
                throw new InvalidOperationException("이 TLab 버전에서 " + target.GetType().Name + "." + name + "을 찾지 못했습니다.");
            field.SetValue(target, value);
        }
    }
}
