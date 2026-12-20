// 런처·웹뷰 패널을 머리 기준으로 놓는 계산(방향, 늦게 따라오기 조건, 패널 자세, 불러오기 버튼 자리)
using UnityEngine;

namespace UnityUtils.WebView
{
    /// <summary>
    /// <see cref="WebViewLauncher"/>가 쓰는 배치 계산입니다. 각도는 도, 길이는 m입니다.
    /// yaw는 오른쪽이 양수, pitch는 위쪽이 양수입니다.
    /// </summary>
    public static class LauncherLayout
    {
        /// <summary>기준 방향(anchorYaw, anchorPitch)을 정면으로 볼 때 (yaw, pitch) 쪽 단위 벡터입니다.</summary>
        public static Vector3 Direction(float anchorYaw, float anchorPitch, float yaw, float pitch) =>
            Quaternion.Euler(-anchorPitch, anchorYaw, 0f) * Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;

        /// <summary>머리가 보는 방향의 수평 각도입니다.</summary>
        public static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>머리가 보는 방향의 위아래 각도입니다.</summary>
        public static float Pitch(Vector3 forward) => Mathf.Asin(Mathf.Clamp(forward.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>
        /// 런처가 따라오기 시작할 조건입니다. 런처 쪽(launcherYaw 부호)으로 |launcherYaw|+pastAngle을 넘게 돌거나,
        /// 반대쪽으로 awayAngle을 넘게 돌면 따라옵니다. 그 안에서는 런처가 제자리에 있어 쳐다보고 누를 수 있습니다.
        /// </summary>
        public static bool ShouldFollow(float launcherYaw, float awayAngle, float pastAngle, float anchorYaw, float headYaw)
        {
            var error = Mathf.DeltaAngle(anchorYaw, headYaw);
            var towardButton = launcherYaw >= 0f ? error : -error;
            return towardButton < -awayAngle || towardButton > Mathf.Abs(launcherYaw) + pastAngle;
        }

        /// <summary>머리를 바라보고 기울지 않은(롤 0) 회전입니다. 캔버스 앞면이 머리 쪽을 봅니다.</summary>
        public static Quaternion FaceHead(Vector3 position, Vector3 head)
        {
            var away = position - head;
            return away.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(away, Vector3.up);
        }

        /// <summary>머리를 바라보고, 위쪽은 <paramref name="up"/>(머리의 위쪽을 주면 고개를 기울여도 화면 기준 수평)인 회전입니다.</summary>
        public static Quaternion FaceHead(Vector3 position, Vector3 head, Vector3 up)
        {
            var away = position - head;
            return away.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(away, up);
        }

        /// <summary>시선(gazeYaw, gazePitch) 기준 (yaw, pitch) 방향 distance 거리에서 머리를 바라보는 자세입니다.</summary>
        public static Pose PanelPose(Vector3 head, float gazeYaw, float gazePitch, float yaw, float pitch, float distance)
        {
            var position = head + Direction(gazeYaw, gazePitch, yaw, pitch) * distance;
            return new Pose(position, FaceHead(position, head));
        }

        /// <summary>머리에서 패널 가운데로 가는 방향과 시선 사이 각도가 angle을 넘으면 true입니다(좌우·위아래를 합친 3차원 각도).</summary>
        public static bool IsOutOfView(Vector3 head, Vector3 forward, Vector3 panelCenter, float angle) =>
            Vector3.Angle(forward, panelCenter - head) > angle;

        /// <summary>
        /// 패널이 머리 기준 어느 쪽 가장자리 밖에 있는지 고릅니다. 머리 뒤에 있거나 좌우로 벗어난 양이 위아래 이상이면 좌우,
        /// 아니면 위아래입니다.
        /// </summary>
        public static RecallSide SideOf(Quaternion headRotation, Vector3 toPanel)
        {
            var local = Quaternion.Inverse(headRotation) * toPanel;
            if (local.z < 0f || Mathf.Abs(local.x) >= Mathf.Abs(local.y))
                return local.x >= 0f ? RecallSide.Right : RecallSide.Left;
            return local.y >= 0f ? RecallSide.Up : RecallSide.Down;
        }

        /// <summary>머리 기준 side 쪽 가장자리 방향입니다. 좌우는 sideAngle, 위아래는 verticalAngle만큼 시선에서 벌어집니다.</summary>
        public static Vector3 EdgeDirection(Quaternion headRotation, RecallSide side, float sideAngle, float verticalAngle)
        {
            Quaternion offset;
            switch (side)
            {
                case RecallSide.Right: offset = Quaternion.Euler(0f, sideAngle, 0f); break;
                case RecallSide.Left: offset = Quaternion.Euler(0f, -sideAngle, 0f); break;
                case RecallSide.Up: offset = Quaternion.Euler(-verticalAngle, 0f, 0f); break;
                default: offset = Quaternion.Euler(verticalAngle, 0f, 0f); break;
            }
            return headRotation * offset * Vector3.forward;
        }

        /// <summary>머리 둘레의 호를 따라 from에서 to로 가는 중간 위치입니다(직선으로 가면 크게 돌 때 머리 가까이를 지나서).</summary>
        public static Vector3 ArcLerp(Vector3 head, Vector3 from, Vector3 to, float t)
        {
            var a = from - head;
            var b = to - head;
            if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f)
                return Vector3.Lerp(from, to, t);
            return head + Vector3.Slerp(a.normalized, b.normalized, t) * Mathf.Lerp(a.magnitude, b.magnitude, t);
        }
    }

    /// <summary>시야 밖 패널이 있는 쪽입니다.</summary>
    public enum RecallSide
    {
        Right,
        Left,
        Up,
        Down
    }
}
