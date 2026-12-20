// 상위 계층이 패널을 여닫고 상태를 듣는 패널 호스트 계약과 열기 전 확인 자리입니다.
using System;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰 패널을 띄우는 쪽의 계약입니다(design.md 3.7). 기본 구현은 <c>WebViewLauncher</c>입니다.
    /// 공개 함수는 메인 스레드에서 부르고, 이벤트도 메인 스레드에서 옵니다.
    /// </summary>
    public interface IPanelHost
    {
        /// <summary>패널 상태입니다. 열리는 중은 Open, 줄어드는 중은 Minimized로 봅니다.</summary>
        PanelState State { get; }

        /// <summary><see cref="State"/>가 Open이면 true입니다.</summary>
        bool IsOpen { get; }

        /// <summary>
        /// 열기 전에 부르는 확인입니다(null이면 늘 엶). false를 돌려주면 열지 않고 <see cref="OpenRefused"/>에 이유를 냅니다.
        /// 예: 상위 계층이 실행값이나 토큰이 없을 때 열지 않고 안내를 띄움. 확인이 예외를 던지면 열지 않습니다.
        /// </summary>
        PanelOpenCheck OpenCheck { get; set; }

        /// <summary>패널을 엽니다. 이미 열려 있으면 아무것도 하지 않습니다.</summary>
        void Open();

        /// <summary>패널을 숨깁니다. 웹 세션은 유지합니다.</summary>
        void Minimize();

        /// <summary>열린 패널을 지금 시선 앞으로 다시 놓습니다.</summary>
        void Recenter();

        /// <summary>웹 세션을 끝냅니다. 다시 열면 주소를 새로 불러옵니다.</summary>
        void Close();

        /// <summary>열려 있으면 최소화하고, 아니면 엽니다.</summary>
        void Toggle();

        /// <summary>
        /// 안 읽은 새 내용이 있으면 true입니다. 도착(<see cref="MarkUnread"/>)과 패널을 봐서 지우는 것은 그 프레임 끝(LateUpdate)에 반영되고,
        /// <see cref="Close"/>와 새 주소 열기(WebViewPanel.Open)는 바로 지웁니다. 그래서 Open 직후 같은 프레임에는 아직 true일 수 있습니다.
        /// </summary>
        bool HasUnread { get; }

        /// <summary>
        /// 웹에서 새 내용(예: 답변)이 왔다고 알립니다. 프레임 끝 상태로 판정해, 패널이 접혀 있으면 런처, 열렸지만 보고 있지 않으면 불러오기 버튼에
        /// 안 읽음 표시를 하고, 보고 있으면 무시합니다. 패널을 실제로 보거나 세션을 닫거나 새 주소를 열면 지웁니다.
        /// 어떤 웹 메시지에서 부를지는 상위 계층이 정합니다. 2026-12-09에 더한 멤버라, 이 인터페이스를 직접 구현한 코드는 두 멤버를 더해야 합니다.
        /// </summary>
        void MarkUnread();

        /// <summary><see cref="State"/>가 바뀔 때 새 상태로 부릅니다. 공개 함수가 할 일을 마친 뒤 냅니다.</summary>
        event Action<PanelState> StateChanged;

        /// <summary><see cref="OpenCheck"/>가 열기를 거절했습니다(이유, 없으면 빈 문자열).</summary>
        event Action<string> OpenRefused;
    }

    /// <summary>패널을 열어도 되면 true를 돌려줍니다. 안 되면 false와 이유(웹에 보이지 않는 앱 내부 문구)를 돌려줍니다.</summary>
    public delegate bool PanelOpenCheck(out string reason);

    /// <summary>패널 상태입니다.</summary>
    public enum PanelState
    {
        /// <summary>웹 세션이 끝남. 패널은 숨고 런처 버튼이 보임. 다시 열면 주소를 새로 불러옴.</summary>
        Closed,

        /// <summary>패널은 숨고 런처 버튼이 보임. 웹 세션은 유지됨.</summary>
        Minimized,

        /// <summary>패널이 열려 있음.</summary>
        Open
    }
}
