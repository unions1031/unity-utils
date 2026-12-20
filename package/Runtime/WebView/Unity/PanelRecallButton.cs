// 열린 XR 패널이 시야에서 크게 벗어나면 시야 가장자리에 뜨고, 누르면 패널을 시선 앞으로 불러오는 버튼(런처와 따로 붙는 부품)
using UnityEngine;
using UnityEngine.UI;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 패널이 열려 있고 움직이지 않을 때, 머리에서 패널로 가는 방향과 시선 사이 각도가 <c>showAngle</c>(50°)을 넘으면 나타납니다.
    /// 기본 자리(<see cref="RecallPlacement.PanelSide"/>)는 머리에서 0.8m, 패널이 있는 쪽 시야 가장자리(좌우는 30°, 위아래는 20°)에 화살표와 함께 붙어 따라다닙니다.
    /// <see cref="RecallPlacement.LauncherSideCenter"/>는 시야 가운데 높이에서 버튼 바깥 끝을 런처 그림의 보이는 바깥 끝에 맞춰 머리에 바로 고정합니다(화살표 없음).
    /// 누르면 <see cref="WebViewLauncher.Recenter"/>를 부릅니다. <see cref="WebViewLauncher.CreateWorld"/>가 만들어 두며, 필요 없으면 지우면 됩니다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    public sealed class PanelRecallButton : MonoBehaviour
    {
        /// <summary>버튼 캔버스 크기(캔버스 단위). 폭 0.132m로 줄여 씁니다.</summary>
        public static readonly Vector2 CanvasSize = new Vector2(264f, 99f);

        // 시야 밖 판정 각도의 기본값입니다. 런처가 이 버튼이 없을 때 안 읽음 판정에도 씁니다.
        internal const float DefaultShowAngle = 50f;

        [Tooltip("비우면 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;
        [SerializeField] private Button button;
        [SerializeField] private Text label;

        [Tooltip("화살표 없이 보일 글자")]
        [SerializeField] private string labelText = "불러오기";
        [Tooltip("패널이 시선에서 이 각도(도)보다 멀면 나타납니다.")]
        [SerializeField] private float showAngle = DefaultShowAngle;
        [SerializeField] private float distance = 0.8f;
        [Tooltip("좌우 가장자리 각도(도)")]
        [SerializeField] private float sideAngle = 30f;
        [Tooltip("위아래 가장자리 각도(도)")]
        [SerializeField] private float verticalAngle = 20f;
        [SerializeField] private float width = 0.132f;
        [SerializeField] private float followSpeed = 10f;
        [Tooltip("자리. 패널 쪽 가장자리(기본)는 패널이 있는 쪽 시야 가장자리에 화살표와 함께 붙어 따라오고, 런처 쪽 가운데는 시야 가운데 높이에서 버튼 끝을 런처 그림의 보이는 끝에 맞춰 머리에 고정합니다.")]
        [SerializeField] private RecallPlacement placement = RecallPlacement.PanelSide;
        [Tooltip("버튼 그림. 비우면 글자 버튼입니다. 높이는 그림 비율을 따릅니다.")]
        [SerializeField] private Sprite image;
        [Tooltip("패널이 열렸지만 보지 않는 동안 새 내용이 오면 보일 그림. 비우거나 버튼 그림이 없으면 쓰지 않습니다.")]
        [SerializeField] private Sprite badgeImage;

        private Canvas _canvas;
        private CanvasGroup _group;
        private bool _shown = true;
        private RecallSide _side = (RecallSide)(-1);
        private Image _buttonImage;
        private Sprite _lookSprite;
        private bool _awake;
        private WebViewLauncher.PlainLook _plainLook;
        private Vector2 _plainSize;
        private bool _plainLabel;

        public string Label
        {
            get => labelText;
            set
            {
                labelText = value;
                _side = (RecallSide)(-1);
            }
        }

        /// <summary>버튼이 보이면 true입니다.</summary>
        public bool IsShown => _shown;

        /// <summary>버튼 자리입니다.</summary>
        public RecallPlacement Placement
        {
            get => placement;
            set
            {
                placement = value;
                _side = (RecallSide)(-1);
            }
        }

        /// <summary>버튼 그림입니다. 비우면 글자 버튼입니다. 켜진 뒤에 바꿔도 바로 적용됩니다.</summary>
        public Sprite ButtonImage
        {
            get => image;
            set
            {
                image = value;
                if (!_awake)
                    return;
                ApplyLook();
                ApplyBadge();
            }
        }

        /// <summary>패널이 열렸지만 보지 않는 동안 새 내용이 오면 보일 그림입니다(<see cref="WebViewLauncher.MarkUnread"/>). 비우거나 <see cref="ButtonImage"/>가 없으면 쓰지 않습니다.</summary>
        public Sprite BadgeImage
        {
            get => badgeImage;
            set => badgeImage = value;
        }

        // 런처가 안 읽음의 시야 안 판정에 같은 각도를 씁니다.
        internal float ShowAngle => showAngle;

        private void Awake()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>(true);
            _canvas = GetComponent<Canvas>();
            _group = GetComponent<CanvasGroup>();
            WebViewPanel.PrepareWorldCanvas(_canvas);
            if (button != null)
                button.onClick.AddListener(OnClick);
            _awake = true;
            ApplyLook();
            Show(false);
        }

        // 버튼 그림을 적용합니다. 그림이 있으면 글자를 숨기고 높이를 그림 비율에 맞춥니다. 그림을 비우면 글자 버튼으로 되돌립니다.
        private void ApplyLook()
        {
            if (button == null)
                return;
            var rect = (RectTransform)transform;
            if (image == null)
            {
                if (_plainLook == null)
                    return;
                _plainLook.Restore();
                _plainLook = null;
                _lookSprite = null;
                rect.sizeDelta = _plainSize;
                if (label != null)
                    label.enabled = _plainLabel;
                return;
            }
            _buttonImage = button.GetComponent<Image>();
            if (_plainLook == null)
            {
                _plainLook = new WebViewLauncher.PlainLook(_buttonImage);
                _plainSize = rect.sizeDelta;
                _plainLabel = label != null && label.enabled;
            }
            _lookSprite = _buttonImage != null ? image : null;
            WebViewLauncher.UseSprite(_buttonImage, image);
            if (label != null)
                label.enabled = false;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, rect.sizeDelta.x * image.rect.height / Mathf.Max(1f, image.rect.width));
        }

        // 켜져 있는 동안만 런처에 알립니다. 런처는 이 버튼의 각도로 안 읽음의 시야 안을 판정하고, 같은 프레임에 이 버튼의 그림을 맞춥니다.
        private void OnEnable()
        {
            if (launcher != null)
                launcher.Recall = this;
        }

        // 꺼지면 숨고 런처에서 빠집니다(런처는 기본 각도 50°로 판정).
        private void OnDisable()
        {
            if (launcher != null && launcher.Recall == this)
                launcher.Recall = null;
            Show(false);
        }

        private void LateUpdate()
        {
            var cam = launcher != null && launcher.IsWorld ? launcher.HeadCamera() : null;
            if (cam == null || launcher.State != PanelState.Open || launcher.IsMoving)
            {
                Show(false);
                return;
            }
            var head = cam.transform;
            var panelCenter = launcher.PanelRoot.position;
            if (!LauncherLayout.IsOutOfView(head.position, head.forward, panelCenter, showAngle))
            {
                Show(false);
                return;
            }
            if (_canvas.worldCamera != cam)
                _canvas.worldCamera = cam;
            var rect = (RectTransform)transform;
            rect.localScale = Vector3.one * (width / Mathf.Max(1f, rect.rect.width));
            if (placement == RecallPlacement.LauncherSideCenter)
            {
                // 시야 가운데 높이, 버튼 바깥 끝을 런처 그림의 보이는 바깥 끝에 맞춘 자리에 바로 둡니다. 고개를 기울여도 화면 기준 수평입니다.
                var yaw = LauncherAngles.AlignToLauncherEdge(launcher.LauncherYawNow, launcher.LauncherWidth, launcher.LauncherVisibleRatioNow,
                    launcher.LauncherDistance, width, distance);
                var at = head.position + head.rotation * LauncherLayout.Direction(0f, 0f, yaw, 0f) * distance;
                rect.SetPositionAndRotation(at, LauncherLayout.FaceHead(at, head.position, head.up));
                SetPlainLabel();
                Show(true);
                return;
            }
            var side = LauncherLayout.SideOf(head.rotation, panelCenter - head.position);
            var target = head.position + LauncherLayout.EdgeDirection(head.rotation, side, sideAngle, verticalAngle) * distance;
            var position = _shown ? Vector3.Lerp(rect.position, target, Mathf.Clamp01(Time.unscaledDeltaTime * followSpeed)) : target;
            rect.SetPositionAndRotation(position, LauncherLayout.FaceHead(position, head.position));
            SetSide(side);
            Show(true);
        }

        // 안 읽음이 이 버튼 자리면 안 읽음 그림, 아니면 Awake 때의 버튼 그림으로 둡니다. 버튼 그림이 없는 글자 버튼은 그대로 둡니다.
        // 런처가 안 읽음 자리를 정한 곳(LateUpdate, Close, 새 주소 열기)에서 바로 불러 두 버튼이 같은 프레임에 바뀌게 합니다.
        internal void ApplyBadge()
        {
            if (_buttonImage == null || _lookSprite == null)
                return;
            var sprite = badgeImage != null && launcher != null && launcher.UnreadSpot == BadgeSpot.Recall ? badgeImage : _lookSprite;
            if (_buttonImage.sprite != sprite)
                _buttonImage.sprite = sprite;
        }

        private void OnClick()
        {
            if (launcher != null)
                launcher.Recenter();
        }

        private void SetPlainLabel()
        {
            if (label == null || _side == (RecallSide)(-2))
                return;
            _side = (RecallSide)(-2);
            label.text = labelText;
        }

        private void SetSide(RecallSide side)
        {
            if (side == _side || label == null)
                return;
            _side = side;
            switch (side)
            {
                case RecallSide.Right: label.text = labelText + " →"; break;
                case RecallSide.Left: label.text = "← " + labelText; break;
                case RecallSide.Up: label.text = "↑ " + labelText; break;
                default: label.text = "↓ " + labelText; break;
            }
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

        /// <summary>parent 아래에 불러오기 버튼 캔버스를 만듭니다. 실행 중에 월드 좌표로 옮겨지므로 부모 위치는 상관없습니다.</summary>
        public static PanelRecallButton Create(Transform parent)
        {
            var canvas = WebViewLauncher.NewCanvas("Recall", parent, RenderMode.WorldSpace, CanvasSize);
            canvas.gameObject.AddComponent<CanvasGroup>();
            var image = WebViewLauncher.NewImage("Recall Button", canvas.transform, WebViewLauncher.ButtonColor, 50f);
            WebViewLauncher.Stretch(image.rectTransform, 0f);
            var text = WebViewLauncher.NewText(image.rectTransform, "불러오기", 34);
            var recall = canvas.gameObject.AddComponent<PanelRecallButton>();
            recall.button = image.gameObject.AddComponent<Button>();
            recall.label = text;
            return recall;
        }
    }

    /// <summary>불러오기 버튼 자리입니다.</summary>
    public enum RecallPlacement
    {
        /// <summary>패널이 있는 쪽 시야 가장자리에 화살표와 함께 붙어 따라옵니다(기본).</summary>
        PanelSide,

        /// <summary>시야 가운데 높이, 런처 쪽에서 버튼 바깥 끝을 런처 그림의 보이는 바깥 끝에 맞춰 머리에 고정합니다.</summary>
        LauncherSideCenter
    }
}
