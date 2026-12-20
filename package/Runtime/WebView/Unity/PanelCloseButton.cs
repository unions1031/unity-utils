// 열린 XR 패널 위쪽 가운데에 붙는 닫기(최소화) 버튼. 런처와 따로 붙는 부품이라 지워도 패널은 그대로 동작한다
using UnityEngine;
using UnityEngine.UI;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 패널이 열려 있을 때만 보이고, 누르면 <see cref="WebViewLauncher.Minimize"/>를 부릅니다.
    /// <see cref="WebViewLauncher.CreateWorld"/>가 패널 캔버스 위쪽에 만들어 둡니다. 필요 없으면 오브젝트를 지우면 됩니다.
    /// </summary>
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class PanelCloseButton : MonoBehaviour
    {
        [Tooltip("비우면 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;

        private CanvasGroup _group;
        private bool _shown = true;

        public WebViewLauncher Launcher
        {
            get => launcher;
            set => launcher = value;
        }

        private void Awake()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>(true);
            _group = GetComponent<CanvasGroup>();
            GetComponent<Button>().onClick.AddListener(OnClick);
            Show(false);
        }

        private void Update()
        {
            Show(launcher != null && launcher.State == PanelState.Open && !launcher.IsMoving);
        }

        private void OnClick()
        {
            if (launcher != null)
                launcher.Minimize();
        }

        private void Show(bool shown)
        {
            if (_shown == shown)
                return;
            _shown = shown;
            _group.alpha = shown ? 1f : 0f;
            _group.interactable = shown;
            _group.blocksRaycasts = shown;
        }

        /// <summary>패널 캔버스 위쪽 가운데(12 띄움)에 지름 56짜리 닫기 버튼을 만듭니다.</summary>
        public static PanelCloseButton Create(Transform panelCanvas, float size = 56f, float gap = 12f)
        {
            var image = WebViewLauncher.NewImage("Close Button", panelCanvas, WebViewLauncher.ButtonColor, size / 2f);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, gap);
            rect.sizeDelta = new Vector2(size, size);
            var text = WebViewLauncher.NewText(rect, "×", Mathf.RoundToInt(size * 0.7f));
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            image.gameObject.AddComponent<Button>();
            image.gameObject.AddComponent<CanvasGroup>();
            return image.gameObject.AddComponent<PanelCloseButton>();
        }
    }
}
