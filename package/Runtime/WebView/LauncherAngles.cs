// 런처의 보이는 끝에 패널·불러오기 버튼의 끝을 맞추는 각도 계산(머리 기준, 도)
using System;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 머리 기준 좌우 각도 계산입니다. 각도는 도, 길이는 m이고 yaw는 오른쪽이 양수입니다.
    /// 런처가 오른쪽(yaw ≥ 0)이면 오른쪽 끝끼리, 왼쪽이면 왼쪽 끝끼리 맞춥니다.
    /// </summary>
    public static class LauncherAngles
    {
        /// <summary>거리 <paramref name="distance"/>에 놓인 폭의 절반 <paramref name="halfWidth"/>가 머리에서 차지하는 각도입니다. 값이 비정상이면 0입니다.</summary>
        public static float HalfAngle(float halfWidth, float distance) =>
            halfWidth > 0f && distance > 0f && !float.IsInfinity(halfWidth) && !float.IsInfinity(distance)
                ? (float)(Math.Atan(halfWidth / distance) * 180.0 / Math.PI)
                : 0f;

        /// <summary>
        /// 런처 그림에서 보이는 부분(폭 × <paramref name="visibleRatio"/>)의 바깥 끝 각도입니다.
        /// 예: 폭 15cm, 보이는 원 62.5%, 0.8m, yaw 24°면 24 + 3.35 = 27.35°.
        /// </summary>
        public static float LauncherOuterEdge(float launcherYaw, float launcherWidth, float visibleRatio, float launcherDistance)
        {
            var ratio = Clamp01(visibleRatio);
            return launcherYaw + Side(launcherYaw) * HalfAngle(launcherWidth * ratio * 0.5f, launcherDistance);
        }

        /// <summary>
        /// 폭 <paramref name="width"/>인 물체를 거리 <paramref name="distance"/>에 놓을 때, 그 바깥 끝이 런처의 보이는 바깥 끝과 같은 각도가 되는 가운데 yaw입니다.
        /// </summary>
        public static float AlignToLauncherEdge(float launcherYaw, float launcherWidth, float visibleRatio, float launcherDistance, float width, float distance) =>
            LauncherOuterEdge(launcherYaw, launcherWidth, visibleRatio, launcherDistance) -
            Side(launcherYaw) * HalfAngle(width * 0.5f, distance);

        private static float Side(float yaw) => yaw >= 0f ? 1f : -1f;

        private static float Clamp01(float value) => float.IsNaN(value) ? 1f : Math.Max(0f, Math.Min(1f, value));
    }
}
