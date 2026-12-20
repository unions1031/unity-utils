// 런처의 보이는 끝에 패널·불러오기 버튼을 맞추는 각도 계산 시험(언리얼 R2 배포 수치와 비교)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class LauncherAnglesTests
    {
        [Test]
        public void HalfAngleOfLauncherCircleAndPanel()
        {
            Assert.That(LauncherAngles.HalfAngle(0.15f * 0.625f / 2f, 0.8f), Is.EqualTo(3.35f).Within(0.01f));
            Assert.That(LauncherAngles.HalfAngle(0.25f, 1.1f), Is.EqualTo(12.80f).Within(0.01f));
            Assert.That(LauncherAngles.HalfAngle(0f, 1f), Is.EqualTo(0f));
            Assert.That(LauncherAngles.HalfAngle(0.1f, 0f), Is.EqualTo(0f));
            Assert.That(LauncherAngles.HalfAngle(float.NaN, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void PanelRightEdgeMeetsLauncherVisibleRightEdge()
        {
            // 기본값(24°, 0.8m)에 15cm·62.5% 그림이면 24 + 3.35 − 12.80 ≈ 14.55°입니다.
            var yaw = LauncherAngles.AlignToLauncherEdge(24f, 0.15f, 0.625f, 0.8f, 0.5f, 1.1f);
            Assert.That(yaw, Is.EqualTo(14.55f).Within(0.01f));
            var edge = LauncherAngles.LauncherOuterEdge(24f, 0.15f, 0.625f, 0.8f);
            Assert.That(yaw + LauncherAngles.HalfAngle(0.25f, 1.1f), Is.EqualTo(edge).Within(1e-4f));
        }

        [Test]
        public void RecallButtonMatchesR2Layout()
        {
            // R2 시험 맵 값: 런처 15cm·62.5%, 0.8m, yaw 17.293319 → 불러오기 버튼(13.2cm, 0.8m) 가운데 yaw 15.930438°
            var yaw = LauncherAngles.AlignToLauncherEdge(17.293319f, 0.15f, 0.625f, 0.8f, 0.132f, 0.8f);
            Assert.That(yaw, Is.EqualTo(15.930438f).Within(0.001f));
        }

        [Test]
        public void LeftLauncherMirrors()
        {
            var right = LauncherAngles.AlignToLauncherEdge(24f, 0.15f, 0.625f, 0.8f, 0.5f, 1.1f);
            var left = LauncherAngles.AlignToLauncherEdge(-24f, 0.15f, 0.625f, 0.8f, 0.5f, 1.1f);
            Assert.That(left, Is.EqualTo(-right).Within(1e-4f));
        }

        [Test]
        public void VisibleRatioIsClamped()
        {
            Assert.That(LauncherAngles.LauncherOuterEdge(24f, 0.14f, 2f, 0.8f), Is.EqualTo(LauncherAngles.LauncherOuterEdge(24f, 0.14f, 1f, 0.8f)));
            Assert.That(LauncherAngles.LauncherOuterEdge(24f, 0.14f, -1f, 0.8f), Is.EqualTo(24f));
        }
    }
}
