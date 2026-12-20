// 웹에서 새 내용이 왔을 때 안 읽음 표시를 런처·불러오기 버튼 중 어디에 둘지 정하는 규칙(엔진과 무관)
namespace UnityUtils.WebView
{
    /// <summary>안 읽음 표시를 두는 자리입니다.</summary>
    public enum BadgeSpot
    {
        /// <summary>표시 없음.</summary>
        None,

        /// <summary>런처 버튼(패널이 접혀 있을 때).</summary>
        Launcher,

        /// <summary>불러오기 버튼(패널이 열렸지만 보고 있지 않을 때).</summary>
        Recall
    }

    /// <summary>
    /// 안 읽음 표시 규칙입니다. <see cref="Arrive"/>는 도착만 기록하고, 매 프레임 끝 <see cref="Update"/>에서 그때 상태로 자리를 정합니다.
    /// 접힘이면 런처, 열렸지만 보고 있지 않으면(시야 밖이거나 움직이는 중) 불러오기 버튼, 보고 있으면 지웁니다.
    /// 보고 있는 동안 온 것과 닫힌 동안 온 것은 버립니다.
    /// </summary>
    public sealed class UnreadBadge
    {
        private bool _arrived;

        /// <summary>지금 표시 자리입니다.</summary>
        public BadgeSpot Spot { get; private set; }

        /// <summary>안 읽은 것이 있으면 true입니다(도착 뒤 첫 <see cref="Update"/>부터).</summary>
        public bool HasUnread => Spot != BadgeSpot.None;

        /// <summary>새 내용이 왔음을 기록합니다.</summary>
        public void Arrive() => _arrived = true;

        /// <summary>표시와 아직 판정하지 않은 도착을 모두 지웁니다(세션 닫기, 새 주소 열기).</summary>
        public void Clear()
        {
            _arrived = false;
            Spot = BadgeSpot.None;
        }

        /// <summary>프레임 끝 상태로 표시 자리를 정합니다.</summary>
        /// <param name="state">패널 상태</param>
        /// <param name="seeing">패널이 열려 있고 멈춰 있으며 시야 안이면 true(데스크톱은 열려 있으면 true)</param>
        public void Update(PanelState state, bool seeing)
        {
            if (state == PanelState.Closed)
            {
                Clear();
                return;
            }
            var arrived = _arrived;
            _arrived = false;
            if (!arrived && Spot == BadgeSpot.None)
                return;
            if (state == PanelState.Minimized)
                Spot = BadgeSpot.Launcher;
            else
                Spot = seeing ? BadgeSpot.None : BadgeSpot.Recall;
        }
    }
}
