// 열린 XR 패널이 머리에서 멀어지면 저절로 최소화할지 정하는 규칙입니다(엔진과 무관).
namespace UnityUtils.WebView
{
    /// <summary>
    /// 걸어서 패널에서 멀어지면 패널이 그 자리에 남고 불러오기 버튼만 보이는 일을 막으려고, 열린 패널이 머리에서 기준 거리보다
    /// 멀어지면 최소화합니다. 거리는 머리와 패널 가운데 사이의 3차원 거리(m)입니다. 기본값은 다른 엔진 구현과 같습니다.
    /// </summary>
    public static class PanelLeave
    {
        /// <summary>기본 기준 거리(m)입니다.</summary>
        public const float DefaultDistance = 3f;

        /// <summary>
        /// 최소화할 때면 참입니다. <paramref name="openAndSettled"/>는 패널이 열려 있고 열리는·불러오는 중이 아님,
        /// <paramref name="distance"/>는 머리와 패널 가운데 거리, <paramref name="leaveDistance"/>는 기준 거리입니다.
        /// 기준과 같은 거리는 안쪽으로 보고, 기준이 0 이하이면 끕니다.
        /// </summary>
        public static bool ShouldMinimize(bool openAndSettled, float distance, float leaveDistance) =>
            openAndSettled && leaveDistance > 0f && distance > leaveDistance;
    }
}
