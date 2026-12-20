// 런처 화각 비율 계산(가운데 시점 합치기, 투영 행렬 → 화각, yaw·pitch 비율 변환) 시험
using System;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class LauncherFovTests
    {
        private const float Tolerance = 0.01f;

        private static float Deg(double radians) => (float)(radians * 180.0 / Math.PI);

        // 화각이 좁은 기기 추정값: 같은 렌즈 계열 기기의 OpenXR 눈별 값(라디안)을 가운데 시점으로 합친 것. 언리얼 구현 시험과 같은 값.
        private static readonly FovAngles Narrow = LauncherFov.Combine(
            new FovAngles(Deg(-0.788016), Deg(0.824668), Deg(0.879646), Deg(-0.916298)),
            new FovAngles(Deg(-0.824668), Deg(0.788016), Deg(0.879646), Deg(-0.916298)));

        [Test]
        public void SameFovKeepsAngles()
        {
            var r = LauncherFov.Reference;
            Assert.That(LauncherFov.ScaleYaw(24f, r, r), Is.EqualTo(24f).Within(1e-4f));
            Assert.That(LauncherFov.ScalePitch(-22f, r, r), Is.EqualTo(-22f).Within(1e-4f));
            Assert.That(LauncherFov.ScaleYaw(-24f, r, r), Is.EqualTo(-24f).Within(1e-4f));
            Assert.That(LauncherFov.ScalePitch(10f, r, r), Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void ReferenceIsQuest3CenterView()
        {
            var r = LauncherFov.Reference;
            Assert.That(r.IsValid, Is.True);
            Assert.That(r.Left, Is.EqualTo(-56.7f));
            Assert.That(r.Right, Is.EqualTo(56.7f));
            Assert.That(r.Up, Is.EqualTo(46.2f));
            Assert.That(r.Down, Is.EqualTo(-57.75f));
        }

        [Test]
        public void CombineUsesOuterEdgesAndNarrowerVertical()
        {
            var left = new FovAngles(-54f, 40f, 44f, -55f);
            var right = new FovAngles(-41f, 53f, 43f, -56f);
            var c = LauncherFov.Combine(left, right);
            Assert.That(c.Left, Is.EqualTo(-54f));
            Assert.That(c.Right, Is.EqualTo(53f));
            Assert.That(c.Up, Is.EqualTo(43f));
            Assert.That(c.Down, Is.EqualTo(-55f));
        }

        [Test]
        public void NarrowFovMovesLauncherInward()
        {
            Assert.That(Narrow.Right, Is.EqualTo(45.15f).Within(Tolerance));
            Assert.That(Narrow.Down, Is.EqualTo(-52.5f).Within(Tolerance));
            var yaw = LauncherFov.ScaleYaw(24f, LauncherFov.Reference, Narrow);
            var pitch = LauncherFov.ScalePitch(-22f, LauncherFov.Reference, Narrow);
            Assert.That(yaw, Is.EqualTo(16.38f).Within(Tolerance));
            Assert.That(pitch, Is.EqualTo(-18.38f).Within(Tolerance));
        }

        [Test]
        public void WiderFovMovesLauncherOutward()
        {
            var wide = new FovAngles(-60f, 60f, 50f, -60f);
            Assert.That(LauncherFov.ScaleYaw(24f, LauncherFov.Reference, wide), Is.GreaterThan(24f));
            Assert.That(LauncherFov.ScalePitch(-22f, LauncherFov.Reference, wide), Is.LessThan(-22f));
        }

        [Test]
        public void ScaledAngleKeepsScreenRatio()
        {
            // 투영면에서 기준 끝 대비 비율이 같아야 합니다.
            var yaw = LauncherFov.ScaleYaw(24f, LauncherFov.Reference, Narrow);
            var before = Math.Tan(24.0 * Math.PI / 180) / Math.Tan(LauncherFov.Reference.Right * Math.PI / 180);
            var after = Math.Tan(yaw * Math.PI / 180) / Math.Tan(Narrow.Right * Math.PI / 180);
            Assert.That(after, Is.EqualTo(before).Within(1e-5));
        }

        [Test]
        public void LeftPlacementIsSymmetric()
        {
            var r = LauncherFov.Reference;
            Assert.That(LauncherFov.ScaleYaw(-24f, r, Narrow), Is.EqualTo(-LauncherFov.ScaleYaw(24f, r, Narrow)).Within(1e-4f));
        }

        [Test]
        public void EachSideUsesItsOwnEdge()
        {
            // 왼쪽만 좁은 화각: 왼쪽 배치만 안쪽으로 오고, 오른쪽 배치는 그대로입니다.
            var r = LauncherFov.Reference;
            var leftNarrow = new FovAngles(-45f, r.Right, r.Up, r.Down);
            Assert.That(LauncherFov.ScaleYaw(24f, r, leftNarrow), Is.EqualTo(24f).Within(1e-4f));
            Assert.That(LauncherFov.ScaleYaw(-24f, r, leftNarrow), Is.GreaterThan(-24f));
            // 위만 좁은 화각: 위쪽 배치만 바뀝니다.
            var upNarrow = new FovAngles(r.Left, r.Right, 35f, r.Down);
            Assert.That(LauncherFov.ScalePitch(-22f, r, upNarrow), Is.EqualTo(-22f).Within(1e-4f));
            Assert.That(LauncherFov.ScalePitch(22f, r, upNarrow), Is.LessThan(22f));
        }

        [Test]
        public void MissingOrInvalidFovKeepsAngles()
        {
            var r = LauncherFov.Reference;
            var cases = new[]
            {
                default(FovAngles),
                new FovAngles(float.NaN, 50f, 45f, -50f),
                new FovAngles(-50f, float.PositiveInfinity, 45f, -50f),
                new FovAngles(50f, 50f, 45f, -50f),
                new FovAngles(-50f, 50f, 45f, 0f),
                new FovAngles(-90f, 50f, 45f, -50f),
            };
            foreach (var current in cases)
            {
                Assert.That(current.IsValid, Is.False, current.ToString());
                Assert.That(LauncherFov.ScaleYaw(24f, r, current), Is.EqualTo(24f), current.ToString());
                Assert.That(LauncherFov.ScalePitch(-22f, r, current), Is.EqualTo(-22f), current.ToString());
                // 기준 화각이 비정상이어도 그대로입니다.
                Assert.That(LauncherFov.ScaleYaw(24f, current, Narrow), Is.EqualTo(24f), current.ToString());
            }
        }

        [Test]
        public void AnglesBeyondRangeAreKept()
        {
            Assert.That(LauncherFov.ScaleYaw(95f, LauncherFov.Reference, Narrow), Is.EqualTo(95f));
            Assert.That(LauncherFov.ScalePitch(-90f, LauncherFov.Reference, Narrow), Is.EqualTo(-90f));
        }

        [Test]
        public void FromProjectionRecoversAsymmetricFov()
        {
            // Matrix4x4.Frustum과 같은 꼴: m00 = 2/(r-l), m02 = (r+l)/(r-l), m11 = 2/(t-b), m12 = (t+b)/(t-b) (탄젠트 단위)
            var expected = new FovAngles(-56.7f, 42f, 46.2f, -57.75f);
            double l = Math.Tan(expected.Left * Math.PI / 180), rt = Math.Tan(expected.Right * Math.PI / 180);
            double t = Math.Tan(expected.Up * Math.PI / 180), b = Math.Tan(expected.Down * Math.PI / 180);
            var fov = LauncherFov.FromProjection(
                (float)(2 / (rt - l)), (float)((rt + l) / (rt - l)),
                (float)(2 / (t - b)), (float)((t + b) / (t - b)),
                -1f, 0f);
            Assert.That(fov.Left, Is.EqualTo(expected.Left).Within(Tolerance));
            Assert.That(fov.Right, Is.EqualTo(expected.Right).Within(Tolerance));
            Assert.That(fov.Up, Is.EqualTo(expected.Up).Within(Tolerance));
            Assert.That(fov.Down, Is.EqualTo(expected.Down).Within(Tolerance));
            Assert.That(fov.IsValid, Is.True);
        }

        [Test]
        public void FromProjectionRejectsNonPerspective()
        {
            Assert.That(LauncherFov.FromProjection(0f, 0f, 1f, 0f, -1f, 0f).IsValid, Is.False);
            Assert.That(LauncherFov.FromProjection(1f, 0f, -1f, 0f, -1f, 0f).IsValid, Is.False);
            Assert.That(LauncherFov.FromProjection(float.NaN, 0f, 1f, 0f, -1f, 0f).IsValid, Is.False);
        }

        [Test]
        public void FromProjectionRejectsIdentityAndOrthographic()
        {
            // XR 디스플레이가 준비되기 전의 단위 행렬은 m00·m11이 1이라 네 성분만 보면 45° 화각으로 읽힙니다.
            Assert.That(LauncherFov.FromProjection(1f, 0f, 1f, 0f, 0f, 1f).IsValid, Is.False);
            // 직교 투영(Matrix4x4.Ortho 꼴)도 m32 = 0, m33 = 1입니다.
            Assert.That(LauncherFov.FromProjection(0.5f, 0f, 0.5f, 0f, 0f, 1f).IsValid, Is.False);
            // 같은 네 성분이라도 투시 투영이면 45°입니다.
            var perspective = LauncherFov.FromProjection(1f, 0f, 1f, 0f, -1f, 0f);
            Assert.That(perspective.IsValid, Is.True);
            Assert.That(perspective.Right, Is.EqualTo(45f).Within(Tolerance));
        }

        [Test]
        public void CombineRejectsWhenEitherEyeIsInvalid()
        {
            var eye = new FovAngles(-54f, 40f, 44f, -55f);
            Assert.That(LauncherFov.Combine(eye, default).IsValid, Is.False);
            Assert.That(LauncherFov.Combine(default, eye).IsValid, Is.False);
            Assert.That(LauncherFov.Combine(eye, eye).IsValid, Is.True);
        }

        [Test]
        public void CombineRejectsWhenOnlyUnusedEdgeIsInvalid()
        {
            // 합칠 때 쓰지 않는 끝(왼쪽 눈의 Right, 오른쪽 눈의 Left)만 비정상이어도 그 눈 전체를 못 믿으므로 설정 각도 그대로입니다.
            var r = LauncherFov.Reference;
            var good = new FovAngles(-50f, 50f, 45f, -50f);
            var leftBadRight = new FovAngles(-50f, 0f, 45f, -50f);
            var rightBadLeft = new FovAngles(0f, 50f, 45f, -50f);
            foreach (var combined in new[] { LauncherFov.Combine(leftBadRight, good), LauncherFov.Combine(good, rightBadLeft) })
            {
                Assert.That(combined.IsValid, Is.False);
                Assert.That(LauncherFov.ScaleYaw(24f, r, combined), Is.EqualTo(24f));
                Assert.That(LauncherFov.ScalePitch(-22f, r, combined), Is.EqualTo(-22f));
            }
        }

        [Test]
        public void ValidRangeExcludesBoundaries()
        {
            Assert.That(new FovAngles(-1f, 50f, 45f, -50f).IsValid, Is.False);
            Assert.That(new FovAngles(-1.01f, 50f, 45f, -50f).IsValid, Is.True);
            Assert.That(new FovAngles(-50f, 89f, 45f, -50f).IsValid, Is.False);
            Assert.That(new FovAngles(-50f, 88.99f, 45f, -50f).IsValid, Is.True);
        }

        [Test]
        public void AnglesAtOrBeyond89AreKept()
        {
            var r = LauncherFov.Reference;
            Assert.That(LauncherFov.ScaleYaw(89f, r, Narrow), Is.EqualTo(89f));
            Assert.That(LauncherFov.ScaleYaw(-89f, r, Narrow), Is.EqualTo(-89f));
            Assert.That(LauncherFov.ScalePitch(float.NaN, r, Narrow), Is.NaN);
            Assert.That(LauncherFov.ScaleYaw(88.9f, r, Narrow), Is.LessThan(88.9f));
            Assert.That(LauncherFov.ScaleYaw(0f, r, Narrow), Is.EqualTo(0f));
        }
    }
}
