// UWB를 WebViewPanel 생성기로 등록하고 패널에 UWB 컴포넌트(화면: Full, 월드: Basic + 레이 입력)를 구성
using System;
using System.Reflection;
using UnityEngine;
using VoltstroStudios.UnityWebBrowser;
using VoltstroStudios.UnityWebBrowser.Communication;
using VoltstroStudios.UnityWebBrowser.Core;
using VoltstroStudios.UnityWebBrowser.Core.Engines;
using VoltstroStudios.UnityWebBrowser.Input;

namespace UnityUtils.WebView.Uwb
{
    internal sealed class UwbBackend : WebViewBackend
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => WebViewBackends.Register(new UwbBackend());

        public override string Name => "UWB";

        public override bool IsSupported =>
            Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer;

        public override IWebView Create(WebViewPanelContext context)
        {
            var host = context.Host;
            // 화면 패널은 UWB가 마우스·키보드를 직접 읽고, 월드 패널은 UwbPointerInput이 UI 포인터(레이)를 넘깁니다.
            RawImageUwbClientInputHandler ui = context.WorldSpace
                ? (RawImageUwbClientInputHandler)host.AddComponent<WebBrowserUIBasic>()
                : host.AddComponent<WebBrowserUIFull>();

            var client = ui.browserClient;
            client.engine = Load<Engine>("Cef Engine Configuration");
            client.communicationLayer = LoadChannel();
            client.initialUrl = "about:blank";
            client.engineStartupTimeout = EngineStartupTimeoutMs;
            if (context.DisableSandbox)
                client.noSandbox = true;
            var input = UwbInputHandler.Wrap(Load<WebBrowserInputHandler>(InputHandlerName));
            ui.inputHandler = input;
            SetResolution(client, context.PixelSize);

            var view = host.AddComponent<UwbWebView>();
            view.PageScale = context.PageScale;
            view.OwnedInput = input;
            host.AddComponent<UwbEngineWatch>().Init(client, context);
            if (context.WorldSpace)
                host.AddComponent<UwbPointerInput>();
            else
                host.AddComponent<PointerActivation>().WebView = view;
            return view;
        }

        // UWB 기본값 4초는 새로 빌드한 앱의 첫 실행에서 모자랄 때가 있고, 그러면 그 실행 내내 웹뷰가 뜨지 않습니다.
        // 엔진이 죽은 경우는 UwbEngineWatch가 0.5초 안에 알리므로 길게 잡아도 그 안내는 늦어지지 않습니다.
        private const int EngineStartupTimeoutMs = 60000;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        private const string InputHandlerName = "Input System Handler";
#else
        private const string InputHandlerName = "Old Input Handler";
#endif

        private static CommunicationLayer LoadChannel()
        {
#if UNITY_UTILS_UWB_PIPES
            var pipes = Resources.Load<CommunicationLayer>("Pipes Communication Layer");
            if (pipes != null)
                return pipes;
#endif
            return Load<CommunicationLayer>("TCP Communication Layer");
        }

        private static T Load<T>(string name) where T : UnityEngine.Object
        {
            var asset = Resources.Load<T>(name);
            if (asset == null)
                throw new InvalidOperationException("UWB 기본 에셋 '" + name + "'을 찾지 못했습니다. UWB 엔진 패키지 설치를 확인하세요.");
            return asset;
        }

        // Resolution 속성은 엔진 연결 뒤에만 바꿀 수 있어, 시작 전 값은 직렬화 필드에 넣습니다(UWB 2.2 기준).
        private static readonly FieldInfo ResolutionField =
            typeof(WebBrowserClient).GetField("resolution", BindingFlags.Instance | BindingFlags.NonPublic);

        private static void SetResolution(WebBrowserClient client, Vector2Int size)
        {
            if (ResolutionField == null)
            {
                Debug.LogWarning("[UnityUtils] 이 UWB 버전에서는 패널 해상도를 정하지 못해 기본 해상도를 씁니다.");
                return;
            }
            ResolutionField.SetValue(client, new VoltstroStudios.UnityWebBrowser.Shared.Resolution((uint)size.x, (uint)size.y));
        }
    }
}
