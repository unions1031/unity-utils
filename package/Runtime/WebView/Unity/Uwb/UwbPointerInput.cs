// VR 레이 등 UI 포인터 이벤트를 UWB 마우스 입력으로 바꾸는 컴포넌트(월드 공간 패널용)
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VoltstroStudios.UnityWebBrowser.Core;
using VoltstroStudios.UnityWebBrowser.Shared.Events;

namespace UnityUtils.WebView.Uwb
{
    /// <summary>
    /// 웹뷰를 그리는 RawImage와 같은 오브젝트에 붙입니다. UWB 기본 입력(WebBrowserUIBasic·Full)은 마우스 커서
    /// 위치를 읽어 VR 레이와 맞지 않으므로, 이 컴포넌트가 UWB 마우스 처리를 끄고 포인터 이벤트로 대신 보냅니다.
    /// 키보드는 UWB 입력 처리기가 그대로 맡습니다. 누를 때 사용자 활성화도 기록합니다.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class UwbPointerInput : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerMoveHandler, IScrollHandler
    {
        [SerializeField] private UwbWebView webView;

        [Tooltip("스크롤 한 칸을 페이지 픽셀로 얼마나 움직일지")]
        [SerializeField] private float scrollPixelsPerUnit = 100f;

        private RawImage _image;

        private void Awake()
        {
            _image = GetComponent<RawImage>();
            if (webView == null)
                webView = GetComponentInParent<UwbWebView>();
            // UWB 자체 마우스 처리(커서 위치 기준)와 겹치지 않게 끕니다. 키보드 처리는 그대로 둡니다.
            if (webView != null && webView.Browser is RawImageUwbClientInputHandler handler)
                handler.disableMouseInputs = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            webView.Activation.Notify();
            SendClick(eventData, MouseEventType.Down);
        }

        public void OnPointerUp(PointerEventData eventData) => SendClick(eventData, MouseEventType.Up);

        public void OnPointerMove(PointerEventData eventData)
        {
            if (TryGetPagePixel(eventData, out var pos))
                webView.Browser.browserClient.SendMouseMove(pos);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!TryGetPagePixel(eventData, out var pos))
                return;
            var amount = (int)(eventData.scrollDelta.y * scrollPixelsPerUnit);
            if (amount != 0)
                webView.Browser.browserClient.SendMouseScroll(pos, amount);
        }

        private void SendClick(PointerEventData eventData, MouseEventType type)
        {
            if (!TryGetPagePixel(eventData, out var pos))
                return;
            MouseClickType button;
            switch (eventData.button)
            {
                case PointerEventData.InputButton.Right: button = MouseClickType.Right; break;
                case PointerEventData.InputButton.Middle: button = MouseClickType.Middle; break;
                default: button = MouseClickType.Left; break;
            }
            webView.Browser.browserClient.SendMouseClick(pos, Mathf.Max(1, eventData.clickCount), button, type);
        }

        private bool TryGetPagePixel(PointerEventData eventData, out Vector2 pos)
        {
            pos = default;
            var client = webView != null ? webView.Browser.browserClient : null;
            if (client == null || !client.IsConnected || !client.ReadySignalReceived || client.BrowserTexture == null)
                return false;

            var rectTransform = _image.rectTransform;
            var camera = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, camera, out var local))
                return false;

            var rect = rectTransform.rect;
            var texture = client.BrowserTexture;
            if (!PanelMapping.TryToPagePixel(local.x, local.y, rect.x, rect.y, rect.width, rect.height,
                    texture.width, texture.height, out var x, out var y))
                return false;
            pos = new Vector2(x, y);
            return true;
        }
    }
}
