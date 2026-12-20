// 웹뷰를 Unity 화면 위에 덮는 어댑터가 쓰는 화면 여백 계산(패널 사각형 → 네 여백, 엔진과 무관)
using System;

namespace UnityUtils.WebView
{
    /// <summary>화면 네 변에서 웹뷰까지의 여백(픽셀)입니다. <see cref="IsEmpty"/>면 보일 부분이 없습니다.</summary>
    public readonly struct OverlayMargins
    {
        public OverlayMargins(int left, int top, int right, int bottom, bool isEmpty)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
            IsEmpty = isEmpty;
        }

        public int Left { get; }
        public int Top { get; }
        public int Right { get; }
        public int Bottom { get; }

        /// <summary>패널이 화면 밖에 있거나 크기가 없어 웹뷰를 숨겨야 하면 true입니다.</summary>
        public bool IsEmpty { get; }
    }

    /// <summary>덮는 방식 웹뷰의 자리 계산입니다.</summary>
    public static class OverlayLayout
    {
        /// <summary>
        /// 패널의 화면 사각형(왼쪽 아래가 원점, 픽셀)에서 화면 네 변까지의 여백을 구합니다.
        /// 화면 밖으로 나간 부분은 잘라 내고, 두 모서리는 어느 순서로 줘도 됩니다.
        /// </summary>
        public static OverlayMargins Margins(float screenWidth, float screenHeight, float x0, float y0, float x1, float y1)
        {
            var width = Round(screenWidth);
            var height = Round(screenHeight);
            var left = Clamp(Round(Math.Min(x0, x1)), width);
            var rightEdge = Clamp(Round(Math.Max(x0, x1)), width);
            var bottom = Clamp(Round(Math.Min(y0, y1)), height);
            var topEdge = Clamp(Round(Math.Max(y0, y1)), height);
            var empty = rightEdge - left < 1 || topEdge - bottom < 1;
            return new OverlayMargins(left, height - topEdge, width - rightEdge, bottom, empty);
        }

        private static int Round(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

        private static int Clamp(int value, int max) => Math.Max(0, Math.Min(value, Math.Max(0, max)));
    }
}
