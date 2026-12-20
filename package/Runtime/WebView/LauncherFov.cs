// 기기 화각에 맞춰 런처 각도를 바꾸는 순수 계산(눈별 화각, 가운데 시점, 탄젠트 비율)
using System;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 한 시점의 화각입니다(도). OpenXR <c>XrFovf</c>와 같이 Left·Down은 음수, Right·Up은 양수입니다.
    /// </summary>
    [Serializable]
    public struct FovAngles
    {
        public float Left;
        public float Right;
        public float Up;
        public float Down;

        public FovAngles(float left, float right, float up, float down)
        {
            Left = left;
            Right = right;
            Up = up;
            Down = down;
        }

        /// <summary>네 값이 모두 유한하고, 부호가 맞고, 크기가 1°보다 크고 89°보다 작으면 true입니다.</summary>
        public bool IsValid =>
            InRange(-Left) && InRange(Right) && InRange(Up) && InRange(-Down);

        private static bool InRange(float outward) =>
            !float.IsNaN(outward) && !float.IsInfinity(outward) && outward > 1f && outward < 89f;

        public override string ToString() => $"(left {Left:0.##}, right {Right:0.##}, up {Up:0.##}, down {Down:0.##})";
    }

    /// <summary>
    /// 런처 각도를 기기 화각 비율로 바꿉니다. 설정 각도는 기준 화각(<see cref="Reference"/>)에서의 각도로 보고,
    /// 축마다 각도의 탄젠트가 화각 끝 대비 같은 비율이 되는 각도를 돌려줍니다(가로·세로를 따로 계산). 각도는 도이고, yaw는 오른쪽, pitch는 위쪽이 양수입니다.
    /// </summary>
    public static class LauncherFov
    {
        /// <summary>
        /// 기준 화각: Quest 3의 가운데 시점(왼쪽 눈 angleLeft, 오른쪽 눈 angleRight, 위아래는 두 눈 중 좁은 쪽).
        /// 추정값입니다. 공개 개발자 포럼 글에 적힌 PC 스트리밍 런타임의 Quest 3 OpenXR 눈별 값(라디안)
        /// 왼쪽 눈 (−0.989602, 0.733038, 0.806342, −1.007928)에서 바깥 56.7°, 위 46.2°, 아래 57.75°를 얻었습니다.
        /// 기기 단독 실행 값과 다를 수 있어 런처의 시작 로그로 실측해 바꿀 자리입니다. 다른 엔진 구현과 같은 값을 씁니다.
        /// </summary>
        public static readonly FovAngles Reference = new FovAngles(-56.7f, 56.7f, 46.2f, -57.75f);

        /// <summary>
        /// 두 눈의 화각을 가운데 시점 하나로 합칩니다. 좌우 끝은 바깥 눈의 값, 위아래는 두 눈 중 좁은 쪽입니다.
        /// 한쪽 눈이라도 비정상이면 <see cref="FovAngles.IsValid"/>가 false인 값을 돌려줍니다.
        /// </summary>
        public static FovAngles Combine(FovAngles leftEye, FovAngles rightEye) =>
            leftEye.IsValid && rightEye.IsValid
                ? new FovAngles(
                    leftEye.Left,
                    rightEye.Right,
                    Math.Min(leftEye.Up, rightEye.Up),
                    Math.Max(leftEye.Down, rightEye.Down))
                : default;

        /// <summary>
        /// OpenGL 꼴 투영 행렬(Unity <c>Camera.projectionMatrix</c>·<c>GetStereoProjectionMatrix</c>)의 m00·m02·m11·m12에서 화각을 구합니다.
        /// 투시 투영(m32 = −1, m33 = 0)이 아니면 <see cref="FovAngles.IsValid"/>가 false인 값을 돌려줍니다.
        /// XR 디스플레이가 준비되기 전에 오는 단위 행렬이 45° 화각으로 읽히지 않게 하려는 것입니다.
        /// </summary>
        public static FovAngles FromProjection(float m00, float m02, float m11, float m12, float m32, float m33)
        {
            if (!(Math.Abs(m32 + 1f) < 1e-3f) || !(Math.Abs(m33) < 1e-3f))
                return default;
            if (!(m00 > 0f) || !(m11 > 0f) || float.IsInfinity(m00) || float.IsInfinity(m11))
                return default;
            return new FovAngles(
                Degrees((m02 - 1f) / m00),
                Degrees((m02 + 1f) / m00),
                Degrees((m12 + 1f) / m11),
                Degrees((m12 - 1f) / m11));
        }

        /// <summary>좌우 각도를 바꿉니다. 오른쪽(양수)은 Right, 왼쪽(음수)은 Left 끝을 기준으로 탄젠트 비율을 맞춥니다.</summary>
        public static float ScaleYaw(float yaw, FovAngles reference, FovAngles current) =>
            yaw >= 0f
                ? Scale(yaw, reference.Right, current.Right, reference, current)
                : Scale(yaw, -reference.Left, -current.Left, reference, current);

        /// <summary>위아래 각도를 바꿉니다. 위(양수)는 Up, 아래(음수)는 Down 끝을 기준으로 탄젠트 비율을 맞춥니다.</summary>
        public static float ScalePitch(float pitch, FovAngles reference, FovAngles current) =>
            pitch >= 0f
                ? Scale(pitch, reference.Up, current.Up, reference, current)
                : Scale(pitch, -reference.Down, -current.Down, reference, current);

        // tan(결과) = tan(angle) / tan(기준 끝) * tan(지금 끝). 화각이 비정상이거나 각도가 ±89° 밖이면 그대로 둡니다.
        private static float Scale(float angle, float referenceEdge, float currentEdge, FovAngles reference, FovAngles current)
        {
            if (!reference.IsValid || !current.IsValid || !(Math.Abs(angle) < 89f))
                return angle;
            var ratio = Math.Tan(Radians(currentEdge)) / Math.Tan(Radians(referenceEdge));
            return (float)(Math.Atan(Math.Tan(Radians(angle)) * ratio) * 180.0 / Math.PI);
        }

        private static double Radians(float degrees) => degrees * Math.PI / 180.0;

        private static float Degrees(float tangent) => (float)(Math.Atan(tangent) * 180.0 / Math.PI);
    }
}
