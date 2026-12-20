// 웹뷰 패널을 실제로 누른 순간을 사용자 활성화로 기록하는 컴포넌트(마우스·VR 레이 공통)
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰 화면(RawImage 등 레이캐스트 대상)과 같은 오브젝트에 붙입니다.
    /// 포인터를 누를 때마다 대상 웹뷰의 <see cref="UserActivation.Notify"/>를 부릅니다.
    /// </summary>
    public sealed class PointerActivation : MonoBehaviour, IPointerDownHandler
    {
        [Tooltip("IWebView를 구현한 컴포넌트")]
        [SerializeField] private MonoBehaviour webView;

        public IWebView WebView
        {
            get => webView as IWebView;
            set => webView = value as MonoBehaviour;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            WebView?.Activation.Notify();
        }
    }
}
