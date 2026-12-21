// 데스크톱 런처 버튼을 끌어 옮길 때의 자리 계산(버튼·패널이 화면 오른쪽·아래에서 떨어진 간격, 엔진과 무관)
using System;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 데스크톱(화면 캔버스) 런처 버튼과 패널의 자리를 "화면 오른쪽·아래 끝에서 떨어진 간격"(캔버스 단위)으로 다룹니다.
    /// 축 하나씩 계산하며, 다른 엔진 구현과 같은 규칙입니다.
    /// </summary>
    public static class ScreenLauncherLayout
    {
        /// <summary>
        /// 버튼이 화면 안에 남게 간격을 0 ~ (화면 - 버튼)으로 가둡니다. <paramref name="screen"/>은 그 축의 화면 크기,
        /// <paramref name="button"/>은 버튼 크기입니다. 화면 크기를 모르면(0 이하) 그대로 두고, 화면이 버튼보다 작으면 0입니다.
        /// 수가 아니거나 끝없는 간격은 0으로 봅니다.
        /// </summary>
        public static float ClampButtonGap(float gap, float screen, float button)
        {
            if (float.IsNaN(gap) || float.IsInfinity(gap))
                gap = 0f;
            if (!(screen > 0f))
                return gap;
            return Math.Max(0f, Math.Min(gap, screen - button));
        }

        /// <summary>
        /// 버튼 그림 둘레의 투명 여백(그림자·빛 번짐 자리)을 0 ~ 그 축 그림 크기의 절반으로 가둡니다.
        /// 수가 아니거나 끝없는 값, 크기를 모를 때(0 이하이거나 수가 아님)는 0입니다.
        /// </summary>
        public static float ClampInset(float inset, float size)
        {
            if (float.IsNaN(inset) || float.IsInfinity(inset) || !(size > 0f) || float.IsInfinity(size))
                return 0f;
            return Math.Max(0f, Math.Min(inset, size / 2f));
        }

        /// <summary>
        /// 그림 크기 <paramref name="size"/>에서 양쪽 투명 여백(<paramref name="inset"/>)을 뺀, 보이는 버튼의 크기입니다.
        /// 버튼 자리와 화면 안 가둠은 이 크기로 계산합니다.
        /// </summary>
        public static float VisibleSize(float size, float inset)
        {
            return size - 2f * ClampInset(inset, size);
        }

        /// <summary>
        /// 패널을 버튼 자리(<paramref name="buttonGap"/>)에서 열되 화면 밖으로 나가지 않게
        /// <paramref name="nearMargin"/> ~ (화면 - 패널 - <paramref name="farMargin"/>)으로 가둡니다.
        /// 화면이 패널과 두 여백보다 작으면(크기를 모를 때 포함) <paramref name="nearMargin"/>입니다. 패널 크기는 바꾸지 않습니다.
        /// 음수인 <paramref name="farMargin"/>은 0으로 봅니다(패널이 화면 밖으로 나가지 않게).
        /// </summary>
        public static float PanelGap(float buttonGap, float screen, float panel, float nearMargin, float farMargin)
        {
            var max = screen - panel - Math.Max(0f, farMargin);
            if (!(max > nearMargin) || float.IsNaN(buttonGap))
                return nearMargin;
            return Math.Max(nearMargin, Math.Min(buttonGap, max));
        }

        /// <summary>
        /// 끄는 동안의 간격입니다. <paramref name="pointerMove"/>는 누른 자리에서 포인터가 움직인 화면 픽셀,
        /// <paramref name="scale"/>은 캔버스 배율(화면 픽셀 ÷ 캔버스 단위)입니다. <paramref name="shrinks"/>가 참이면 포인터가 + 쪽으로 갈 때
        /// 간격이 줄고(오른쪽 간격), 거짓이면 늡니다(아래 간격, 화면 y는 위가 +).
        /// </summary>
        public static float DraggedGap(float startGap, float pointerMove, float scale, bool shrinks)
        {
            var move = pointerMove / (scale > 0f ? scale : 1f);
            return shrinks ? startGap - move : startGap + move;
        }

        /// <summary>
        /// 화면 크기에 맞춰 늘어나는 캔버스의 배율(화면 픽셀 ÷ 캔버스 단위)입니다. 캔버스가 아직 스스로 계산하기 전(켜지는 순간)에도
        /// 같은 값을 얻으려고 씁니다. <paramref name="widthOrHeight"/>는 <see cref="ScreenMatch.WidthOrHeight"/>일 때의 맞춤 값(0은 폭, 1은 높이)입니다.
        /// 크기를 모르면(0 이하) 0입니다.
        /// </summary>
        public static float CanvasScale(float screenWidth, float screenHeight, float referenceWidth, float referenceHeight, ScreenMatch match, float widthOrHeight)
        {
            if (!(screenWidth > 0f) || !(screenHeight > 0f) || !(referenceWidth > 0f) || !(referenceHeight > 0f))
                return 0f;
            var width = screenWidth / referenceWidth;
            var height = screenHeight / referenceHeight;
            switch (match)
            {
                case ScreenMatch.Expand:
                    return Math.Min(width, height);
                case ScreenMatch.Shrink:
                    return Math.Max(width, height);
                default:
                    var t = Math.Max(0f, Math.Min(1f, widthOrHeight));
                    var log = Math.Log(width, 2.0) * (1.0 - t) + Math.Log(height, 2.0) * t;
                    return (float)Math.Pow(2.0, log);
            }
        }
    }

    /// <summary>화면 크기에 맞춰 늘어나는 캔버스가 배율을 고르는 방식입니다.</summary>
    public enum ScreenMatch
    {
        /// <summary>폭 비율과 높이 비율을 맞춤 값으로 섞습니다.</summary>
        WidthOrHeight,

        /// <summary>캔버스가 기준보다 작아지지 않게 작은 비율을 씁니다.</summary>
        Expand,

        /// <summary>캔버스가 기준보다 커지지 않게 큰 비율을 씁니다.</summary>
        Shrink
    }
}
