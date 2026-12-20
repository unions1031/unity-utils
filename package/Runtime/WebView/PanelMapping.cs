// 패널 위 로컬 좌표를 웹 페이지 픽셀 좌표(왼쪽 위 원점)로 바꿉니다.
using System;

namespace UnityUtils.WebView
{
    public static class PanelMapping
    {
        /// <summary>
        /// 패널 사각형(왼쪽 아래 원점, 위쪽이 +y) 안의 점을 페이지 픽셀(왼쪽 위 원점, 아래쪽이 +y)로 바꿉니다.
        /// 점이 패널 밖이거나 크기가 0 이하이면 false를 돌려줍니다.
        /// </summary>
        public static bool TryToPagePixel(
            float localX, float localY,
            float rectX, float rectY, float rectWidth, float rectHeight,
            int pageWidth, int pageHeight,
            out int pixelX, out int pixelY)
        {
            pixelX = 0;
            pixelY = 0;
            if (rectWidth <= 0 || rectHeight <= 0 || pageWidth <= 0 || pageHeight <= 0)
                return false;

            var u = (localX - rectX) / rectWidth;
            var v = (localY - rectY) / rectHeight;
            if (float.IsNaN(u) || float.IsNaN(v) || u < 0 || u > 1 || v < 0 || v > 1)
                return false;

            pixelX = Math.Min(pageWidth - 1, (int)(u * pageWidth));
            pixelY = Math.Min(pageHeight - 1, (int)((1 - v) * pageHeight));
            return true;
        }
    }
}
