// WebViewPanel이 실행할 때 고르는 웹뷰 라이브러리 생성기(UWB·TLab 어댑터 어셈블리가 등록)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰 라이브러리 하나를 패널에 구성하는 생성기입니다. 어댑터 어셈블리가 시작할 때
    /// <see cref="WebViewBackends.Register"/>로 등록하므로, 앱 코드는 이 형식을 직접 쓰지 않아도 됩니다.
    /// </summary>
    public abstract class WebViewBackend
    {
        /// <summary>안내 문구에 쓰는 이름(예: UWB, TLab)입니다.</summary>
        public abstract string Name { get; }

        /// <summary>지금 실행 환경에서 쓸 수 있는지입니다.</summary>
        public abstract bool IsSupported { get; }

        /// <summary>
        /// 꺼진 <see cref="WebViewPanelContext.Host"/>에 라이브러리 컴포넌트를 붙이고 구성한 뒤 IWebView를 돌려줍니다.
        /// 호스트는 패널이 나중에 켭니다.
        /// 이 패널 종류를 못 띄우면(예: 화면 위에 덮는 웹뷰와 월드 공간 패널) null을 돌려주고, 패널이 안내를 띄웁니다.
        /// </summary>
        public abstract IWebView Create(WebViewPanelContext context);
    }

    /// <summary>생성기에 넘기는 패널 정보입니다.</summary>
    public sealed class WebViewPanelContext
    {
        private readonly Action<string> _failed;

        public WebViewPanelContext(GameObject host, bool worldSpace, Vector2Int pixelSize, bool disableSandbox,
            Action<string> failed = null, float pageScale = 1f)
        {
            PageScale = pageScale;
            Host = host;
            WorldSpace = worldSpace;
            PixelSize = pixelSize;
            DisableSandbox = disableSandbox;
            _failed = failed;
        }

        /// <summary>패널을 가득 채우는 꺼진 자식 오브젝트(RectTransform, RawImage 있음)입니다.</summary>
        public GameObject Host { get; }

        /// <summary>월드 공간 캔버스(VR 레이 입력)면 true, 화면 캔버스(마우스·키보드)면 false입니다.</summary>
        public bool WorldSpace { get; }

        /// <summary>웹 페이지 해상도입니다.</summary>
        public Vector2Int PixelSize { get; }

        /// <summary>
        /// 페이지 확대 비율입니다(1이면 그대로). 화면 패널에서 캔버스 배율만큼 해상도를 키웠을 때, 같은 비율로 확대해
        /// 페이지가 패널 크기(캔버스 단위)를 CSS 크기로 보게 합니다. 지금은 UWB만 씁니다.
        /// </summary>
        public float PageScale { get; }

        /// <summary>UWB(CEF) 샌드박스를 끌지입니다. 다른 라이브러리는 무시합니다.</summary>
        public bool DisableSandbox { get; }

        /// <summary>
        /// 웹뷰를 더 쓸 수 없을 때(예: 엔진 프로세스 종료) 생성기가 부릅니다.
        /// 패널은 웹뷰를 끄고 안내 문구를 띄웁니다.
        /// </summary>
        public void ReportFailure(string message) => _failed?.Invoke(message);
    }

    /// <summary>등록된 웹뷰 생성기 목록입니다.</summary>
    public static class WebViewBackends
    {
        private static readonly List<WebViewBackend> Registered = new List<WebViewBackend>();

        /// <summary>
        /// 생성기를 등록합니다. 같은 형식이 이미 있으면 바꿉니다(도메인 재로드를 끈 편집기 대비).
        /// <paramref name="first"/>가 참이면 맨 앞에 넣어, 같은 환경을 지원하는 다른 생성기보다 먼저 고르게 합니다.
        /// </summary>
        public static void Register(WebViewBackend backend, bool first = false)
        {
            Registered.RemoveAll(b => b.GetType() == backend.GetType());
            if (first)
                Registered.Insert(0, backend);
            else
                Registered.Add(backend);
        }

        /// <summary>지금 환경에서 쓸 수 있는 첫 생성기입니다. 없으면 null입니다.</summary>
        public static WebViewBackend FindSupported() => Registered.Find(b => b.IsSupported);

        /// <summary>등록된 생성기 이름들입니다(안내 문구용).</summary>
        public static IEnumerable<string> Names
        {
            get
            {
                foreach (var backend in Registered)
                    yield return backend.Name;
            }
        }
    }
}
