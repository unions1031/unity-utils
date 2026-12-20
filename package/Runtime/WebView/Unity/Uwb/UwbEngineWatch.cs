// UWB 엔진 프로세스가 죽었는지 살피고, 죽으면 WebViewPanel에 알려 웹뷰를 끄게 하는 컴포넌트
using System.Reflection;
using UnityEngine;
using VoltstroStudios.UnityWebBrowser.Core;

namespace UnityUtils.WebView.Uwb
{
    /// <summary>
    /// UWB는 엔진 프로세스가 죽어도 연결 상태를 그대로 두어, 입력을 보낼 때마다 오류 로그를 남깁니다.
    /// 0.5초마다 엔진 프로세스를 확인하고, 죽었으면 <see cref="WebViewPanelContext.ReportFailure"/>를 부릅니다.
    /// </summary>
    internal sealed class UwbEngineWatch : MonoBehaviour
    {
        // 엔진 프로세스는 공개 API가 없어 내부 필드로 확인합니다(UWB 2.2 기준). 못 찾으면 확인하지 않습니다.
        private static readonly FieldInfo EngineProcessField =
            typeof(WebBrowserClient).GetField("engineProcess", BindingFlags.Instance | BindingFlags.NonPublic);

        private const float Interval = 0.5f;

        private WebBrowserClient _client;
        private WebViewPanelContext _context;
        private float _next;
        private bool _reported;

        public void Init(WebBrowserClient client, WebViewPanelContext context)
        {
            _client = client;
            _context = context;
        }

        private void Update()
        {
            if (_reported || _client == null || EngineProcessField == null || Time.unscaledTime < _next)
                return;
            _next = Time.unscaledTime + Interval;
            if (!HasExited(out var exitCode))
                return;

            _reported = true;
            var message = "웹 엔진(UWB)이 종료됐습니다(코드 0x" + exitCode.ToString("X8") + ").\n" +
                          (_context.DisableSandbox
                              ? "엔진 로그(Library/UnityWebBrowser.Engine.Cef.log)를 확인하세요."
                              : "이 PC에서 반복되면 패널의 Disable Sandbox를 켜 보세요(README 문제 해결).");
            _context.ReportFailure(message);
        }

        private bool HasExited(out int exitCode)
        {
            exitCode = 0;
            var process = EngineProcessField.GetValue(_client);
            if (process == null)
                return false;
            var type = process.GetType();
            var exited = type.GetProperty("HasExited")?.GetValue(process);
            if (!(exited is bool b) || !b)
                return false;
            if (type.GetProperty("ExitCode")?.GetValue(process) is int code)
                exitCode = code;
            return true;
        }
    }
}
