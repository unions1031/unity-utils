// XRI가 있으면 WebViewPanel의 월드 공간 캔버스에 컨트롤러 레이용 레이캐스터를 붙임
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace UnityUtils.WebView.Xri
{
    internal static class XriWorldPanel
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            WebViewPanel.WorldCanvasCreated -= Prepare;
            WebViewPanel.WorldCanvasCreated += Prepare;
        }

        private static void Prepare(Canvas canvas)
        {
            if (canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            if (canvas.worldCamera == null)
                canvas.worldCamera = Camera.main;
        }
    }
}
