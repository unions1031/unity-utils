// 런처 버튼을 누르면 웹뷰 패널이 열리는 배치(XR: 늦게 따라오는 런처와 시선 앞 패널, 데스크톱: 오른쪽 아래 플로팅 버튼)
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹뷰 패널을 런처 버튼으로 여닫습니다. 패키지 프리팹 <c>WebView Launcher (World)</c>·<c>(Screen)</c>에 들어 있고,
    /// 코드로는 <see cref="CreateWorld"/>·<see cref="CreateScreen"/>으로 만듭니다.
    /// <para>XR(월드 캔버스): 런처는 시야 오른쪽 아래(0.8m, 기준 화각에서 오른쪽 24°, 아래 22°)에 있고 고개를 크게 돌릴 때만 수평으로 늦게 따라옵니다.
    /// 런처 각도는 기기 화각에 맞춰 축마다 같은 비율 자리로 옮깁니다(<see cref="LauncherFov"/>).
    /// 누르면 패널(50×75cm, 웹 608×928)이 시선 오른쪽 앞 1.1m에 런처 자리에서 커지며 열리고, 열린 뒤에는 그 자리에 머뭅니다.</para>
    /// <para>데스크톱(화면 캔버스): 오른쪽 아래 플로팅 버튼(또는 <see cref="LauncherHotkey"/>의 T 키)을 누르면 같은 자리에 390×680 패널이 열립니다.
    /// 버튼은 기본으로 그 자리에 고정이고, <see cref="ScreenLauncherDraggable"/>을 켜면 끌어 옮길 수 있습니다(<see cref="ScreenLauncherGap"/>). 패널은 버튼 자리에서 화면 안에 열립니다.</para>
    /// <para>웹 페이지의 close 명령은 패널을 런처로 최소화합니다. 웹뷰는 끄지 않아 다시 열면 같은 페이지입니다.
    /// XR 닫기 버튼(<see cref="PanelCloseButton"/>)과 불러오기 버튼(<see cref="PanelRecallButton"/>)은 따로 붙는 부품이라 지워도 됩니다.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WebViewLauncher : MonoBehaviour, IPanelHost
    {
        /// <summary>XR 패널 캔버스 크기(캔버스 단위). 16 테두리 안에 웹 608×928이 들어갑니다.</summary>
        public static readonly Vector2 WorldPanelSize = new Vector2(640f, 960f);

        /// <summary>데스크톱 패널 크기(캔버스 단위). 높이는 화면이 작으면 줄어듭니다.</summary>
        public static readonly Vector2 ScreenPanelSize = new Vector2(390f, 680f);

        private const float WorldBorder = 16f;
        private const float ScreenMargin = 28f;
        private const string DefaultLabel = "웹뷰";

        [Header("구성")]
        [SerializeField] private WebViewPanel panel;
        [Tooltip("XR은 패널 캔버스, 데스크톱은 패널 영역")]
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private CanvasGroup panelGroup;
        [Tooltip("XR은 런처 캔버스, 데스크톱은 런처 버튼")]
        [SerializeField] private RectTransform launcherRoot;
        [SerializeField] private Button launcherButton;
        [SerializeField] private Text label;

        [Header("동작")]
        [Tooltip("런처 버튼 글자")]
        [SerializeField] private string labelText = DefaultLabel;
        [Tooltip("시작할 때 패널을 열어 둡니다.")]
        [SerializeField] private bool startOpen;
        [Tooltip("XR 머리 카메라. 비우면 Camera.main")]
        [SerializeField] private Camera head;
        [Tooltip("앱이 뒤로 가면(일시 정지) 패널을 최소화합니다.")]
        [SerializeField] private bool minimizeOnPause;
        [Tooltip("데스크톱 패널이 열려 있는 동안 마우스 커서를 보이고 잠금을 풉니다. 최소화·닫을 때 원래대로 돌립니다.")]
        [SerializeField] private bool manageDesktopCursor;
        [Tooltip("데스크톱 런처 버튼을 끌어 옮길 수 있게 합니다. 기본은 꺼져 있어 버튼이 제자리에 고정입니다. 옮긴 자리는 실행 중에만 기억합니다.")]
        [SerializeField] private bool screenLauncherDraggable;

        [Header("XR 배치(m, 도)")]
        [SerializeField] private float launcherDistance = 0.8f;
        [SerializeField] private float launcherYaw = 24f;
        [SerializeField] private float launcherPitch = -22f;
        [SerializeField] private float launcherWidth = 0.14f;
        [SerializeField] private float panelDistance = 1.1f;
        [SerializeField] private float panelYaw = 26f;
        [SerializeField] private float panelPitch = 0f;
        [SerializeField] private float panelWidth = 0.5f;
        [Tooltip("런처 반대쪽으로 이만큼 넘게 돌면 따라옵니다.")]
        [SerializeField] private float followAwayAngle = 20f;
        [Tooltip("런처 쪽으로 런처 각도+이만큼 넘게 돌면 따라옵니다.")]
        [SerializeField] private float followPastAngle = 10f;
        [Tooltip("따라올 때 시선과 이만큼 안으로 들어오면 멈춥니다.")]
        [SerializeField] private float settleAngle = 2f;
        [SerializeField] private float turnSpeed = 6f;
        [SerializeField] private float followSpeed = 10f;
        [Tooltip("런처가 이보다 멀리 벌어지면(텔레포트 등) 바로 옮깁니다.")]
        [SerializeField] private float snapDistance = 1f;
        [SerializeField] private float moveSeconds = 0.4f;
        [Tooltip("열린 패널이 머리에서 이만큼(m)보다 멀어지면(걸어서 떠나면) 저절로 최소화합니다. 0이면 끕니다.")]
        [SerializeField, Min(0f)] private float panelLeaveDistance = PanelLeave.DefaultDistance;
        [Tooltip("런처를 두는 방식. 늦게 따라오기(기본)는 고개를 크게 돌릴 때만 수평으로 따라오고, 시야 고정은 매 프레임 머리 방향 기준 같은 자리(화면 기준 수평)에 둡니다.")]
        [SerializeField] private LauncherFollow launcherFollow = LauncherFollow.Lazy;
        [Tooltip("켜면 패널 여는 좌우 각도를 panelYaw 대신, 패널 바깥 끝이 런처 그림의 보이는 바깥 끝과 같은 각도가 되게 계산합니다.")]
        [SerializeField] private bool alignPanelToLauncher;

        [Header("그림(비우면 글자 버튼)")]
        [Tooltip("XR 런처 그림. 높이는 그림 비율을 따르고 폭은 launcherWidth입니다.")]
        [SerializeField] private Sprite launcherImage;
        [Tooltip("XR 런처 그림에서 보이는 부분의 폭 비율(예: 투명 정사각형 안의 원이면 0.625). 패널·불러오기 버튼 끝 맞춤에 씁니다.")]
        [SerializeField, Range(0.05f, 1f)] private float launcherVisibleRatio = 1f;
        [Tooltip("데스크톱 런처 그림")]
        [SerializeField] private Sprite screenLauncherImage;
        [Tooltip("데스크톱 런처 그림을 쓸 때의 버튼 크기(캔버스 단위). 글자 버튼이면 쓰지 않습니다.")]
        [SerializeField] private Vector2 screenLauncherSize = new Vector2(180f, 64f);
        [Tooltip("데스크톱 런처 그림의 가장자리에서 보이는 버튼까지의 투명 여백(캔버스 단위, 그림자·빛 번짐 자리). 버튼 자리·화면 안 가둠·누르는 영역을 보이는 부분으로 잡습니다. 글자 버튼이면 쓰지 않습니다.")]
        [SerializeField, Min(0f)] private float screenLauncherImageInset;

        [Header("안 읽음 그림(비우면 표시 안 함, 평소 그림이 있을 때만 씀)")]
        [Tooltip("접힌 동안 새 내용이 오면 XR 런처에 보일 그림")]
        [SerializeField] private Sprite launcherBadgeImage;
        [Tooltip("접힌 동안 새 내용이 오면 데스크톱 런처에 보일 그림")]
        [SerializeField] private Sprite screenLauncherBadgeImage;

        [Header("화각 비율")]
        [Tooltip("켜면 런처 각도를 기준 화각에서의 각도로 보고, 기기 화각에서 축마다 같은 비율 자리로 옮깁니다. 화각을 못 읽으면(편집기, 데스크톱) 설정 각도 그대로입니다.")]
        [SerializeField] private bool useFovRatio = true;
        [Tooltip("런처 각도를 맞춘 기준 기기의 가운데 시점 화각(도, Left·Down은 음수). 기본값은 Quest 3 추정값이고, 시작 로그의 실측값으로 바꿀 수 있습니다.")]
        [SerializeField] private FovAngles referenceFov = LauncherFov.Reference;

        [Header("이벤트")]
        [SerializeField] private UnityEvent opened = new UnityEvent();
        [SerializeField] private UnityEvent minimized = new UnityEvent();
        [Tooltip("열기 전 확인(OpenCheck)이 열기를 거절할 때(이유)")]
        [SerializeField] private UnityEvent<string> openRefused = new UnityEvent<string>();

        private const float ScreenViewportGap = 48f;

        private enum Phase { Minimized, Opening, Open, Minimizing, Recentering, Closed }

        private Phase _state = Phase.Minimized;
        private bool _world;
        private bool _pendingOpen;
        private bool _pendingClose;
        private bool _skipStartOpen;
        private bool _ready;
        private bool _placed;
        private bool _turning;
        private float _anchorYaw;
        private Vector3 _launcherAt;
        private Pose _from, _to;
        private float _fromScale, _toScale, _elapsed;
        private Vector2 _lastCanvasSize;
        // 데스크톱 버튼·패널의 자리(화면 오른쪽·아래 끝에서 떨어진 간격, 캔버스 단위). 둘 다 오른쪽 아래 기준일 때만 씁니다.
        private bool _screenGaps;
        private Vector2 _launcherGap, _launcherRestGap, _panelRestGap, _dragStartGap;
        private bool _launcherGapSet;
        private bool _draggingLauncher;
        private int _noClickFrame = -1;
        private LauncherDragHandle _dragHandle;
        private Canvas _rootCanvas;
        private CanvasScaler _rootScaler;
        private float _launcherYawNow, _launcherPitchNow;
        private bool _fovLogged;
        private bool _loggedRatio;
        private FovAngles _loggedLeftEye, _loggedRightEye, _loggedReference;
        private PanelState _reported = PanelState.Minimized;
        private bool _checkingOpen;
        private readonly UnreadBadge _unread = new UnreadBadge();
        private Sprite _lookSprite;
        private Image _launcherImage;
        private PlainLook _plainLook;
        private Vector2 _plainSize;
        private bool _plainLabel;
        private bool _cursorHeld;
        // 커서를 관리하는 데스크톱 패널이 여럿이어도 첫 패널이 열 때 저장하고 마지막 패널이 닫을 때 돌립니다.
        private static int _cursorHolders;
        private static bool _savedCursorVisible;
        private static CursorLockMode _savedCursorLock;

        public WebViewPanel Panel => panel;

        /// <summary>패널이 열려 있거나 열리는 중(불러오는 중 포함)이면 true입니다.</summary>
        public bool IsOpen => PublicState == PanelState.Open;

        /// <summary>패널 상태입니다. 열리는 중·불러오는 중은 Open, 줄어드는 중은 Minimized로 봅니다.</summary>
        public PanelState State => PublicState;

        /// <summary>패널이 열리거나 줄어들거나 불러와지는 중이면 true입니다.</summary>
        public bool IsMoving => _state == Phase.Opening || _state == Phase.Minimizing || _state == Phase.Recentering;

        /// <summary>XR(월드 캔버스) 배치면 true, 데스크톱(화면 캔버스)이면 false입니다. Awake 뒤에 맞는 값입니다.</summary>
        public bool IsWorld => _world;

        /// <summary>
        /// 열린 XR 패널이 멈춰 있고 시야 밖이면 true입니다. 불러오기 버튼(<see cref="PanelRecallButton"/>)이 뜨는 조건과 같은 기준으로,
        /// 패널 가운데가 시선에서 그 버튼의 Show Angle(버튼이 없으면 50°)보다 벗어났는지 지금 머리 자세로 봅니다.
        /// 접혔거나 움직이는 중, 머리 카메라가 없을 때, 데스크톱에서는 false입니다.
        /// 시스템 화면(권한 창 등)에서 돌아왔을 때 <see cref="Recenter"/>할지 정하는 데 씁니다.
        /// </summary>
        public bool IsPanelOutOfView
        {
            get
            {
                if (!_ready || !_world || _state != Phase.Open)
                    return false;
                var cam = HeadCamera();
                return cam != null && PanelOutOfView(cam.transform);
            }
        }

        /// <summary>XR 패널 캔버스(데스크톱은 패널 영역)입니다.</summary>
        public RectTransform PanelRoot => panelRoot;

        /// <summary><see cref="State"/>가 바뀔 때 새 상태로 부릅니다.</summary>
        public event Action<PanelState> StateChanged;

        /// <inheritdoc />
        /// <remarks>시작할 때 열기(startOpen)는 Awake에서 하므로, 그 첫 열기도 확인하려면 꺼진 인스턴스에 먼저 넣거나 같은 오브젝트의 Awake에서 넣습니다.</remarks>
        public PanelOpenCheck OpenCheck { get; set; }

        /// <inheritdoc />
        public event Action<string> OpenRefused;

        /// <summary><see cref="OpenRefused"/>와 같은 때 부르는 인스펙터 이벤트입니다.</summary>
        public UnityEvent<string> OpenRefusedEvent => openRefused;

        public UnityEvent Opened => opened;

        public UnityEvent Minimized => minimized;

        public string Label
        {
            get => labelText;
            set
            {
                labelText = value;
                if (label != null)
                    label.text = value;
            }
        }

        public bool StartOpen
        {
            get => startOpen;
            set => startOpen = value;
        }

        /// <summary>XR 머리 카메라입니다. 비우면 Camera.main을 씁니다.</summary>
        public Camera Head
        {
            get => head;
            set => head = value;
        }

        /// <summary>true면 앱이 뒤로 갈 때(일시 정지) 패널을 최소화합니다.</summary>
        public bool MinimizeOnPause
        {
            get => minimizeOnPause;
            set => minimizeOnPause = value;
        }

        /// <summary>true면 데스크톱 패널이 열린 동안 커서를 보이고 잠금을 풀었다가, 최소화·닫을 때 원래대로 돌립니다.</summary>
        public bool ManageDesktopCursor
        {
            get => manageDesktopCursor;
            set => manageDesktopCursor = value;
        }

        /// <summary>
        /// true면 데스크톱 런처 버튼을 끌어 옮길 수 있습니다. 기본은 false이고 버튼은 제자리에 고정되어 클릭만 받습니다.
        /// 버튼을 옮길 수 있어야 하는 앱만 켭니다. 꺼져 있으면 버튼의 끌기 부품(<see cref="LauncherDragHandle"/>)도 꺼져
        /// 끌기 알림이 부모(스크롤 영역 등)로 갑니다. 끄는 도중에 끄면 그 끌기는 거기서 끝납니다.
        /// </summary>
        public bool ScreenLauncherDraggable
        {
            get => screenLauncherDraggable;
            set
            {
                screenLauncherDraggable = value;
                if (_dragHandle != null)
                    _dragHandle.enabled = value;
            }
        }

        /// <summary>
        /// 데스크톱 런처 버튼이 화면 오른쪽·아래 끝에서 떨어진 간격(캔버스 단위)입니다. 버튼을 끌어 옮기면 바뀌고, 넣어서 자리를 정할 수도 있습니다.
        /// 그림 여백(<see cref="ScreenLauncherImageInset"/>)을 넣었으면 그림 사각형이 아니라 보이는 버튼의 간격입니다.
        /// 넣은 값은 그대로 기억하고, 놓을 때마다 버튼이 화면 안에 남게 가둡니다(창을 다시 키우면 둔 자리로 돌아감). 수가 아닌 값은 0으로 놓습니다.
        /// 패널은 이 자리에서 화면 여백 안에 열립니다(화면이 패널과 여백보다 좁은 축은 기본 자리).
        /// 실행 중에만 기억합니다. 버튼과 패널이 오른쪽 아래 기준(패키지 프리팹·<see cref="CreateScreen"/>과 같은 기준점)일 때만 쓰이고, 읽는 값은 Awake 뒤에 맞습니다.
        /// </summary>
        public Vector2 ScreenLauncherGap
        {
            get => _launcherGap;
            set
            {
                _launcherGap = value;
                _launcherGapSet = true;
                if (_ready && !_world)
                    LayoutScreen();
            }
        }

        /// <summary>XR 런처를 두는 방식입니다.</summary>
        public LauncherFollow Follow
        {
            get => launcherFollow;
            set => launcherFollow = value;
        }

        /// <summary>true면 패널 여는 좌우 각도를 런처 그림의 보이는 바깥 끝에 맞춰 계산합니다(false면 panelYaw).</summary>
        public bool AlignPanelToLauncher
        {
            get => alignPanelToLauncher;
            set => alignPanelToLauncher = value;
        }

        /// <summary>열린 XR 패널이 머리에서 이만큼(m)보다 멀어지면 저절로 최소화합니다(기본 3m). 0 이하면 끕니다.</summary>
        public float PanelLeaveDistance
        {
            get => panelLeaveDistance;
            set => panelLeaveDistance = value;
        }

        /// <summary>XR 런처 그림입니다. 비우면 글자 버튼입니다. 켜진 뒤에 바꿔도 바로 적용됩니다.</summary>
        public Sprite LauncherImage
        {
            get => launcherImage;
            set
            {
                launcherImage = value;
                RefreshLauncherLook();
            }
        }

        /// <summary>XR 런처 그림에서 보이는 부분의 폭 비율(0.05~1)입니다.</summary>
        public float LauncherVisibleRatio
        {
            get => launcherVisibleRatio;
            set => launcherVisibleRatio = Mathf.Clamp(value, 0.05f, 1f);
        }

        /// <summary>데스크톱 런처 그림입니다. 비우면 글자 버튼입니다. 켜진 뒤에 바꿔도 바로 적용됩니다.</summary>
        public Sprite ScreenLauncherImage
        {
            get => screenLauncherImage;
            set
            {
                screenLauncherImage = value;
                RefreshLauncherLook();
            }
        }

        /// <summary>데스크톱 런처 그림을 쓸 때의 버튼 크기(캔버스 단위)입니다. 켜진 뒤에 바꿔도 바로 적용됩니다.</summary>
        public Vector2 ScreenLauncherSize
        {
            get => screenLauncherSize;
            set
            {
                screenLauncherSize = value;
                RefreshLauncherLook();
            }
        }

        /// <summary>
        /// 데스크톱 런처 그림의 가장자리에서 보이는 버튼까지의 투명 여백(캔버스 단위)입니다. 그림자나 빛 번짐이 버튼 둘레에 든 그림에 씁니다. 기본은 0입니다.
        /// 넣으면 버튼 자리(<see cref="ScreenLauncherGap"/>)와 화면 안 가둠을 보이는 부분으로 잡아 여백은 화면 밖으로 나갈 수 있고, 여백은 클릭과 끌기를 받지 않습니다.
        /// 누르는 영역은 여백을 뺀 사각형입니다(둥근 버튼이면 원을 둘러싼 사각형). 장면에서 이미지에 넣어 둔 raycastPadding이 있으면 거기에 더합니다.
        /// 그림이 버튼 사각형을 꽉 채울 때(그림과 <see cref="ScreenLauncherSize"/>의 가로세로 비율이 같을 때)를 기준으로 하므로 비율을 맞춰 씁니다.
        /// 축마다 <see cref="ScreenLauncherSize"/>의 절반까지만 쓰입니다. 그림을 쓸 때만 쓰이고, 켜진 뒤에 바꿔도 바로 적용됩니다.
        /// </summary>
        public float ScreenLauncherImageInset
        {
            get => screenLauncherImageInset;
            set
            {
                screenLauncherImageInset = value;
                RefreshLauncherLook();
            }
        }

        /// <summary>접힌 동안 새 내용이 오면 XR 런처에 보일 그림입니다. 비우거나 평소 그림(<see cref="LauncherImage"/>)이 없으면 쓰지 않습니다.</summary>
        public Sprite LauncherBadgeImage
        {
            get => launcherBadgeImage;
            set => launcherBadgeImage = value;
        }

        /// <summary>접힌 동안 새 내용이 오면 데스크톱 런처에 보일 그림입니다. 비우거나 평소 그림(<see cref="ScreenLauncherImage"/>)이 없으면 쓰지 않습니다.</summary>
        public Sprite ScreenLauncherBadgeImage
        {
            get => screenLauncherBadgeImage;
            set => screenLauncherBadgeImage = value;
        }

        /// <inheritdoc />
        public bool HasUnread => _unread.HasUnread;

        /// <inheritdoc />
        public void MarkUnread() => _unread.Arrive();

        // 불러오기 버튼이 안 읽음 그림을 고를 때 읽습니다.
        internal BadgeSpot UnreadSpot => _unread.Spot;

        // 붙어 있는 불러오기 버튼입니다. 시야 안 판정에 그 버튼의 각도를 같이 씁니다(없으면 기본 50°).
        internal PanelRecallButton Recall { get; set; }

        // 불러오기 버튼이 런처의 보이는 끝에 맞출 때 쓰는 지금 값입니다.
        internal float LauncherYawNow => _launcherYawNow;
        internal float LauncherDistance => launcherDistance;
        internal float LauncherWidth => launcherWidth;
        // 그림이 없으면(글자 버튼) 버튼 폭 전체가 보입니다.
        internal float LauncherVisibleRatioNow => launcherImage != null ? launcherVisibleRatio : 1f;

        /// <summary>지금 쓰는 머리 카메라입니다(<see cref="Head"/>, 없으면 Camera.main).</summary>
        public Camera HeadCamera() => head != null ? head : Camera.main;

        /// <summary>열려 있으면 최소화하고, 아니면 엽니다.</summary>
        public void Toggle()
        {
            if (IsOpen)
                Minimize();
            else
                Open();
        }

        /// <summary>패널을 엽니다. XR에서 머리 카메라가 아직 없으면 생기는 대로 엽니다.</summary>
        public void Open()
        {
            if (IsOpen || _checkingOpen)
                return;
            // Awake 전이나 XR 머리 카메라가 아직 없으면 미뤄 두고, 실제로 열 수 있을 때 확인·다시 불러오기를 한 번만 합니다.
            if (!_ready)
            {
                _pendingOpen = true;
                _pendingClose = false;
                return;
            }
            var cam = _world ? HeadCamera() : null;
            if (_world && cam == null)
            {
                _pendingOpen = true;
                return;
            }
            if (!CanOpen())
            {
                _pendingOpen = false;
                return;
            }
            if (_state == Phase.Closed)
            {
                // 닫힌 동안 온 것은 주소 유무(다시 불러오기가 LoadStarted를 내는지)와 상관없이 버립니다.
                ClearUnread();
                panel.Reload();
            }
            if (!_world)
            {
                SetPanelVisible(true, true);
                launcherRoot.gameObject.SetActive(false);
                SetState(Phase.Open);
                FreeCursor();
                opened.Invoke();
                NotifyState();
                return;
            }
            var t = cam.transform;
            var fromLauncher = _state == Phase.Minimized || _state == Phase.Closed;
            if (fromLauncher)
                PlaceLauncher(cam, 0f);
            // 패널은 런처 기준 방향의 오른쪽 앞, 늘 눈높이에 엽니다(시선 위아래는 따르지 않음).
            // 런처를 보느라 돌린 고개를 기준으로 삼으면 여닫을 때마다 패널과 런처가 오른쪽으로 밀립니다.
            var yaw = _placed ? _anchorYaw : LauncherLayout.Yaw(t.forward);
            var target = LauncherLayout.PanelPose(t.position, yaw, 0f, PanelYawNow(cam), panelPitch, panelDistance);
            if (fromLauncher)
            {
                _from = new Pose(launcherRoot.position, launcherRoot.rotation);
                _fromScale = PanelScale * launcherWidth / panelWidth;
            }
            else
            {
                _from = new Pose(panelRoot.position, panelRoot.rotation);
                _fromScale = panelRoot.localScale.x;
            }
            _to = target;
            _toScale = PanelScale;
            StartMove(Phase.Opening);
            launcherRoot.gameObject.SetActive(false);
            SetPanelVisible(true, false);
            opened.Invoke();
            NotifyState();
        }

        /// <summary>패널을 런처로 최소화합니다(웹뷰는 그대로 둠).</summary>
        public void Minimize()
        {
            _pendingOpen = false;
            if (!_ready)
            {
                _pendingClose = false;
                _skipStartOpen = true;
                return;
            }
            if (_state == Phase.Minimized || _state == Phase.Minimizing || _state == Phase.Closed)
                return;
            if (!_world)
            {
                SetPanelVisible(false, false);
                launcherRoot.gameObject.SetActive(true);
                SetState(Phase.Minimized);
                RestoreCursor();
                minimized.Invoke();
                NotifyState();
                return;
            }
            var cam = HeadCamera();
            if (cam == null)
            {
                // 머리 카메라가 없으면(장면 전환 등) 움직임 없이 바로 접습니다. 이때도 최소화 알림은 나갑니다.
                SettleMinimized();
                minimized.Invoke();
                NotifyState();
                return;
            }
            // 런처는 원래 자리로 돌아갑니다. 패널이 열린 동안 고개를 크게 돌려 그 자리가 따라와야 할 만큼 벗어났을 때만
            // 지금 시선 기준으로 다시 놓습니다. 패널을 보느라 조금 돌린 고개까지 따르면 여닫을 때마다 런처가 밀립니다.
            UpdateLauncherAngles(cam);
            if (LauncherLayout.ShouldFollow(_launcherYawNow, followAwayAngle, followPastAngle, _anchorYaw, LauncherLayout.Yaw(cam.transform.forward)))
                _placed = false;
            _turning = false;
            PlaceLauncher(cam, 0f);
            _from = new Pose(panelRoot.position, panelRoot.rotation);
            _fromScale = panelRoot.localScale.x;
            _to = new Pose(_launcherAt, launcherRoot.rotation);
            _toScale = PanelScale * launcherWidth / panelWidth;
            SetPanelVisible(true, false);
            StartMove(Phase.Minimizing);
            minimized.Invoke();
            NotifyState();
        }

        /// <summary>
        /// 열린 XR 패널을 지금 시선 앞(좌우 방향만 따라 오른쪽 26°, 눈높이)으로 0.4초 동안 머리 둘레를 돌아 옮깁니다.
        /// 런처 기준 방향도 지금 좌우 방향으로 옮깁니다. 패널이 열려 있지 않거나 데스크톱이면 아무것도 하지 않습니다.
        /// </summary>
        public void Recenter()
        {
            if (!_ready || !_world || _state != Phase.Open)
                return;
            var cam = HeadCamera();
            if (cam == null)
                return;
            var t = cam.transform;
            var yaw = LauncherLayout.Yaw(t.forward);
            _anchorYaw = yaw;
            _turning = false;
            _from = new Pose(panelRoot.position, panelRoot.rotation);
            _fromScale = _toScale = PanelScale;
            _to = LauncherLayout.PanelPose(t.position, yaw, 0f, PanelYawNow(cam), panelPitch, panelDistance);
            SetPanelVisible(true, false);
            StartMove(Phase.Recentering);
            NotifyState();
        }

        /// <summary>
        /// 웹 세션을 끝냅니다. 패널을 숨기고 웹 페이지를 빈 페이지로 바꾸며, 런처 버튼은 남습니다.
        /// 다시 <see cref="Open"/>하면 설정한 주소를 새로 불러옵니다. 세션을 유지한 채 숨기려면 <see cref="Minimize"/>를 씁니다.
        /// </summary>
        public void Close()
        {
            _pendingOpen = false;
            if (!_ready)
            {
                _pendingClose = true;
                return;
            }
            if (_state == Phase.Closed)
                return;
            var wasOpen = IsOpen;
            SetPanelVisible(false, false);
            if (_world)
                panelRoot.localScale = Vector3.one * PanelScale;
            panel.Unload();
            SetState(Phase.Closed);
            _unread.Clear();
            ApplyBadges();
            RestoreCursor();
            ShowLauncherIfReady();
            if (wasOpen)
                minimized.Invoke();
            NotifyState();
        }

        private void Awake()
        {
            var canvas = panelRoot != null ? panelRoot.GetComponentInParent<Canvas>() : null;
            _world = canvas != null && canvas.renderMode == RenderMode.WorldSpace;
            // 꺼져 있는 동안에도(값을 바꿀 때) 화면 크기를 구할 수 있게 켜질 때 잡아 둡니다.
            _rootCanvas = canvas != null ? canvas.rootCanvas : null;
            _rootScaler = _rootCanvas != null ? _rootCanvas.GetComponent<CanvasScaler>() : null;
            if (panel == null || panelRoot == null || panelGroup == null || launcherRoot == null || launcherButton == null)
            {
                Debug.LogError("[UnityUtils] WebViewLauncher 구성이 비어 있습니다. 패키지 프리팹이나 CreateWorld·CreateScreen으로 만드세요.", this);
                enabled = false;
                return;
            }
            panel.CloseHandler = Minimize;
            panel.LoadStarted += ClearUnread;
            launcherButton.onClick.AddListener(OnLauncherClicked);
            if (label != null)
                label.text = labelText;
            ApplyLauncherLook();

            if (_world)
            {
                panelRoot.localScale = Vector3.one * PanelScale;
                var launcherCanvas = launcherRoot.GetComponent<Canvas>();
                if (launcherCanvas != null)
                    WebViewPanel.PrepareWorldCanvas(launcherCanvas);
                launcherRoot.gameObject.SetActive(false); // 머리 위치를 알 때 보입니다.
            }
            else
            {
                PrepareScreenGaps();
                LayoutScreen();
            }
            SetPanelVisible(false, false);
            _ready = true;
            if (_pendingClose)
            {
                _pendingClose = false;
                Close();
            }
            else if ((startOpen && !_skipStartOpen) || _pendingOpen)
            {
                _pendingOpen = false;
                Open();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && minimizeOnPause && _ready)
                Minimize();
        }

        private void OnDestroy()
        {
            RestoreCursor();
            if (panel != null && panel.CloseHandler == (Action)Minimize)
                panel.CloseHandler = null;
            if (panel != null)
                panel.LoadStarted -= ClearUnread;
        }

        // 안 읽음 자리는 프레임 끝 상태로 정합니다. 같은 프레임에 새 내용 뒤 최소화가 오면 접힌 상태로 봅니다.
        private void LateUpdate()
        {
            if (!_ready)
                return;
            _unread.Update(PublicState, IsSeeingPanel());
            ApplyBadges();
        }

        // 패널을 실제로 보고 있으면 true입니다. XR은 열림 + 움직이지 않음 + 패널 가운데가 시선에서 불러오기 버튼 각도 안, 데스크톱은 열림입니다.
        private bool IsSeeingPanel()
        {
            if (_state != Phase.Open)
                return false;
            if (!_world)
                return true;
            var cam = HeadCamera();
            if (cam == null)
                return false;
            return !PanelOutOfView(cam.transform);
        }

        private bool PanelOutOfView(Transform head)
        {
            var angle = Recall != null ? Recall.ShowAngle : PanelRecallButton.DefaultShowAngle;
            return LauncherLayout.IsOutOfView(head.position, head.forward, panelRoot.position, angle);
        }

        private void ClearUnread()
        {
            _unread.Clear();
            ApplyBadges();
        }

        // 꺼질 때 아직 판정하지 않은 도착을 지금 상태로 판정합니다. 꺼진 동안 상태가 바뀌어 켤 때 다르게 판정되지 않게 합니다.
        private void OnDisable()
        {
            if (_ready && panelRoot != null)
            {
                _unread.Update(PublicState, IsSeeingPanel());
                ApplyBadges();
            }
        }

        // 런처와 불러오기 버튼의 그림을 같은 프레임에 맞춥니다. 런처는 안 읽음이면 안 읽음 그림, 아니면 평소 그림이고, 평소 그림이 없는 글자 버튼은 그대로 둡니다.
        private void ApplyBadges()
        {
            if (Recall != null)
                Recall.ApplyBadge();
            if (_lookSprite == null || _launcherImage == null)
                return;
            var badge = _world ? launcherBadgeImage : screenLauncherBadgeImage;
            var sprite = _unread.Spot == BadgeSpot.Launcher && badge != null ? badge : _lookSprite;
            if (_launcherImage.sprite != sprite)
                _launcherImage.sprite = sprite;
        }

#if UNITY_EDITOR
        // 개발용: 웹이 아직 신호를 보내지 않을 때 편집기 Play에서 안 읽음 표시를 손으로 확인합니다. 플레이어 빌드에는 들어가지 않습니다.
        [ContextMenu("안 읽음 흉내(개발용)")]
        private void SimulateUnread()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UnityUtils] 안 읽음 흉내: Play 중에만 씁니다.", this);
                return;
            }
            if (panel == null || !panel.IsPageReady)
            {
                Debug.LogWarning("[UnityUtils] 안 읽음 흉내: 페이지가 준비되지 않아(세션 전이거나 다시 불러오는 중) 거절했습니다.", this);
                return;
            }
            MarkUnread();
        }
#endif

        private void Update()
        {
            if (!_world)
            {
                var size = CanvasSize();
                if (!Mathf.Approximately(size.x, _lastCanvasSize.x) || !Mathf.Approximately(size.y, _lastCanvasSize.y))
                    LayoutScreen();
                // 실행 중 인스펙터에서 끌기 옵션을 바꿔도 끌기 부품이 따라가게 합니다.
                if (_dragHandle != null && _dragHandle.enabled != screenLauncherDraggable)
                    _dragHandle.enabled = screenLauncherDraggable;
                return;
            }
            var cam = HeadCamera();
            if (cam == null)
                return;
            // 머리 카메라가 늦게 생기거나 바뀌어도 레이 입력이 그 카메라를 쓰게 합니다.
            UseCamera(panelRoot, cam);
            UseCamera(launcherRoot, cam);
            if (_pendingOpen)
            {
                _pendingOpen = false;
                Open();
            }
            // 걸어서 떠나면 열린 패널이 그 자리에 남고 불러오기 버튼만 보이므로, 멀어지면 최소화해 런처로 돌립니다(다른 엔진 구현과 같은 규칙).
            // 열리는·불러오는 중에는 보지 않고, 최소화한 뒤에는 열림이 아니라 한 번만 일어납니다.
            var leave = Vector3.Distance(cam.transform.position, panelRoot.position);
            if (PanelLeave.ShouldMinimize(_state == Phase.Open, leave, panelLeaveDistance))
            {
                Debug.Log($"[UnityUtils] 열린 패널이 머리에서 {leave:0.##}m 떨어져(기준 {panelLeaveDistance}m) 최소화합니다.", this);
                Minimize();
            }
            PlaceLauncher(cam, Time.unscaledDeltaTime);
            if ((_state == Phase.Minimized || _state == Phase.Closed) && !launcherRoot.gameObject.activeSelf)
                launcherRoot.gameObject.SetActive(true);
            if (IsMoving)
                Animate(Time.unscaledDeltaTime);
        }

        // 기준 방향(수평)은 패널이 닫혀 있을 때만 시선을 늦게 따라갑니다. 런처 위치는 기준 방향에서 정해집니다.
        private void PlaceLauncher(Camera cam, float deltaTime)
        {
            UpdateLauncherAngles(cam);
            var headTransform = cam.transform;
            var headYaw = LauncherLayout.Yaw(headTransform.forward);
            if (launcherFollow == LauncherFollow.ViewLocked)
            {
                // 시야 고정: 머리 회전(고개 기울임 포함) 기준 같은 자리에 바로 둡니다. 패널은 머리의 수평 방향 기준으로 엽니다.
                _anchorYaw = headYaw;
                _turning = false;
                _placed = true;
                var head = headTransform.position;
                _launcherAt = head + headTransform.rotation * LauncherLayout.Direction(0f, 0f, _launcherYawNow, _launcherPitchNow) * launcherDistance;
                launcherRoot.SetPositionAndRotation(_launcherAt, LauncherLayout.FaceHead(_launcherAt, head, headTransform.up));
                launcherRoot.localScale = Vector3.one * (launcherWidth / Mathf.Max(1f, launcherRoot.rect.width));
                return;
            }
            if (!_placed)
                _anchorYaw = headYaw;
            if ((_state == Phase.Minimized || _state == Phase.Closed) && _placed)
            {
                if (LauncherLayout.ShouldFollow(_launcherYawNow, followAwayAngle, followPastAngle, _anchorYaw, headYaw))
                    _turning = true;
                if (_turning)
                {
                    _anchorYaw += Mathf.DeltaAngle(_anchorYaw, headYaw) * Mathf.Min(1f, deltaTime * turnSpeed);
                    _turning = Mathf.Abs(Mathf.DeltaAngle(_anchorYaw, headYaw)) > settleAngle;
                }
            }
            var headPosition = headTransform.position;
            var target = headPosition + LauncherLayout.Direction(_anchorYaw, 0f, _launcherYawNow, _launcherPitchNow) * launcherDistance;
            _launcherAt = !_placed || Vector3.Distance(_launcherAt, target) > snapDistance
                ? target
                : Vector3.Lerp(_launcherAt, target, Mathf.Clamp01(deltaTime * followSpeed));
            _placed = true;
            launcherRoot.SetPositionAndRotation(_launcherAt, LauncherLayout.FaceHead(_launcherAt, headPosition));
            launcherRoot.localScale = Vector3.one * (launcherWidth / Mathf.Max(1f, launcherRoot.rect.width));
        }

        // 런처 각도를 지금 기기 화각에 맞춥니다(탄젠트 비율, 언리얼 구현과 같은 규칙). 화각을 못 읽으면 설정 각도 그대로입니다.
        private void UpdateLauncherAngles(Camera cam)
        {
            // 화각 비율을 꺼도 로그로 비교할 수 있게 눈별 화각은 읽습니다.
            FovAngles leftEye = default, rightEye = default;
            if (cam.stereoEnabled)
            {
                var l = cam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left);
                var r = cam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right);
                leftEye = LauncherFov.FromProjection(l.m00, l.m02, l.m11, l.m12, l.m32, l.m33);
                rightEye = LauncherFov.FromProjection(r.m00, r.m02, r.m11, r.m12, r.m32, r.m33);
            }
            var current = LauncherFov.Combine(leftEye, rightEye);
            var used = useFovRatio ? current : default;
            _launcherYawNow = LauncherFov.ScaleYaw(launcherYaw, referenceFov, used);
            _launcherPitchNow = LauncherFov.ScalePitch(launcherPitch, referenceFov, used);
            if (_fovLogged && _loggedRatio == useFovRatio && !FovChanged(_loggedReference, referenceFov) &&
                !FovChanged(_loggedLeftEye, leftEye) && !FovChanged(_loggedRightEye, rightEye))
                return;
            _fovLogged = true;
            _loggedRatio = useFovRatio;
            _loggedReference = referenceFov;
            _loggedLeftEye = leftEye;
            _loggedRightEye = rightEye;
            // 기기에서 실측해 기준 화각을 고칠 수 있게 남기는 확인용 로그입니다(시작할 때와 화각이 바뀔 때만).
            Debug.Log(
                $"[UnityUtils] 런처 화각: 기기 {SystemInfo.deviceModel}, 화각 비율 {(useFovRatio ? "켜짐" : "꺼짐")}, " +
                $"왼쪽 눈 {leftEye}, 오른쪽 눈 {rightEye}, 가운데 시점 {(current.IsValid ? current.ToString() : "없음(설정 각도 그대로)")}, " +
                $"기준 {referenceFov}, 런처 yaw {_launcherYawNow:0.##}° pitch {_launcherPitchNow:0.##}°(설정 {launcherYaw}°, {launcherPitch}°)",
                this);
        }

        // 데스크톱 패널이 열릴 때 커서를 풀어 주고, 닫힐 때 앱이 쓰던 상태로 돌립니다(1인칭처럼 커서를 잠그는 콘텐츠용).
        // 도메인 다시 불러오기를 끈 편집기에서도 Play마다 새로 셉니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCursorHolders() => _cursorHolders = 0;

        private void FreeCursor()
        {
            if (!manageDesktopCursor || _world || _cursorHeld)
                return;
            _cursorHeld = true;
            if (_cursorHolders++ == 0)
            {
                _savedCursorVisible = Cursor.visible;
                _savedCursorLock = Cursor.lockState;
            }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void RestoreCursor()
        {
            if (!_cursorHeld)
                return;
            _cursorHeld = false;
            if (--_cursorHolders > 0)
                return;
            _cursorHolders = 0;
            Cursor.visible = _savedCursorVisible;
            Cursor.lockState = _savedCursorLock;
        }

        // 패널 여는 좌우 각도입니다. 끝 맞춤이면 지금(화각 비율을 적용한) 런처 각도에서 계산합니다.
        private float PanelYawNow(Camera cam)
        {
            if (!alignPanelToLauncher)
                return panelYaw;
            UpdateLauncherAngles(cam);
            return LauncherAngles.AlignToLauncherEdge(_launcherYawNow, launcherWidth, LauncherVisibleRatioNow, launcherDistance, panelWidth, panelDistance);
        }

        // 켜진 뒤에 그림 속성이 바뀌면 다시 적용합니다. 켜지기 전이면 Awake가 적용합니다.
        private void RefreshLauncherLook()
        {
            if (!_ready)
                return;
            ApplyLauncherLook();
            ApplyBadges();
            // 그림에 따라 데스크톱 버튼 크기가 바뀌므로 화면 안 가둠을 다시 봅니다.
            if (!_world)
                LayoutScreen();
        }

        // 런처 그림과 데스크톱 버튼 크기를 적용합니다. 그림이 있으면 글자를 숨기고 둥근 모서리 대신 그림을 씁니다.
        // 그림을 비우면 그림을 쓰기 전의 글자 버튼으로 되돌립니다.
        private void ApplyLauncherLook()
        {
            var sprite = _world ? launcherImage : screenLauncherImage;
            if (sprite == null)
            {
                if (_plainLook == null)
                    return;
                _plainLook.Restore();
                _plainLook = null;
                _lookSprite = null;
                launcherRoot.sizeDelta = _plainSize;
                if (label != null)
                    label.enabled = _plainLabel;
                return;
            }
            _launcherImage = launcherButton.GetComponent<Image>();
            if (_plainLook == null)
            {
                _plainLook = new PlainLook(_launcherImage);
                _plainSize = launcherRoot.sizeDelta;
                _plainLabel = label != null && label.enabled;
            }
            // 버튼 크기는 그림을 쓸 때만 바꿉니다(글자 버튼의 크기를 장면에서 바꿔 쓰던 경우를 덮지 않음).
            if (!_world)
                launcherRoot.sizeDelta = screenLauncherSize;
            _lookSprite = _launcherImage != null ? sprite : null;
            UseSprite(_launcherImage, sprite);
            if (!_world && _launcherImage != null)
            {
                // 그림 둘레의 투명 여백은 누르는 영역에서 뺍니다(왼쪽, 아래, 오른쪽, 위). 장면에서 넣어 둔 값에 더하므로 여백이 0이면 그 값 그대로입니다.
                var inset = ScreenInset();
                _launcherImage.raycastPadding = _plainLook.RaycastPadding + new Vector4(inset.x, inset.y, inset.x, inset.y);
            }
            if (label != null)
                label.enabled = false;
            if (_world)
                launcherRoot.sizeDelta = new Vector2(launcherRoot.sizeDelta.x, launcherRoot.sizeDelta.x * sprite.rect.height / Mathf.Max(1f, sprite.rect.width));
        }

        // 그림을 쓰기 전 글자 버튼의 모양입니다. 그림을 비울 때 되돌리는 데 씁니다.
        internal sealed class PlainLook
        {
            private readonly Image _image;
            private readonly RoundedCorners _rounded;
            private readonly bool _roundedOn;
            private readonly Sprite _sprite;
            private readonly Image.Type _type;
            private readonly bool _preserveAspect;
            private readonly float _pixelsPerUnit;
            private readonly Color _color;
            private readonly Vector4 _raycastPadding;

            public Vector4 RaycastPadding => _raycastPadding;

            public PlainLook(Image image)
            {
                _image = image;
                if (image == null)
                    return;
                _rounded = image.GetComponent<RoundedCorners>();
                _roundedOn = _rounded != null && _rounded.enabled;
                _sprite = image.sprite;
                _type = image.type;
                _preserveAspect = image.preserveAspect;
                _pixelsPerUnit = image.pixelsPerUnitMultiplier;
                _color = image.color;
                _raycastPadding = image.raycastPadding;
            }

            public void Restore()
            {
                if (_image == null)
                    return;
                _image.sprite = _sprite;
                _image.type = _type;
                _image.preserveAspect = _preserveAspect;
                _image.pixelsPerUnitMultiplier = _pixelsPerUnit;
                _image.color = _color;
                _image.raycastPadding = _raycastPadding;
                if (_rounded != null)
                    _rounded.enabled = _roundedOn;
            }
        }

        // 버튼 이미지를 주어진 그림으로 바꿉니다(색은 흰색, 비율 유지).
        internal static void UseSprite(Image image, Sprite sprite)
        {
            if (image == null || sprite == null)
                return;
            var rounded = image.GetComponent<RoundedCorners>();
            if (rounded != null)
                rounded.enabled = false;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = Color.white;
        }

        private static bool FovChanged(FovAngles a, FovAngles b) =>
            a.IsValid != b.IsValid ||
            Mathf.Abs(a.Left - b.Left) > 0.5f || Mathf.Abs(a.Right - b.Right) > 0.5f ||
            Mathf.Abs(a.Up - b.Up) > 0.5f || Mathf.Abs(a.Down - b.Down) > 0.5f;

        // 열기 전 확인을 부릅니다. 거절하거나 확인이 예외를 던지면 열지 않고 이유를 알립니다.
        // 확인과 거절 알림 중에는 다시 열기를 받지 않습니다(구독자가 Toggle을 불러도 같은 거절이 되풀이되지 않게).
        private bool CanOpen()
        {
            var check = OpenCheck;
            if (check == null)
                return true;
            _checkingOpen = true;
            try
            {
                string reason;
                bool ok;
                try
                {
                    ok = check(out reason);
                }
                catch (Exception e)
                {
                    // 예외 문구에 실행값 같은 값이 들어 있을 수 있어 형식 이름만 남깁니다.
                    Debug.LogError("[UnityUtils] 열기 전 확인(OpenCheck)이 예외(" + e.GetType().Name + ")를 던져 열지 않았습니다.", this);
                    ok = false;
                    reason = null;
                }
                if (ok)
                    return true;
                reason ??= string.Empty;
                OpenRefused?.Invoke(reason);
                openRefused.Invoke(reason);
                return false;
            }
            finally
            {
                _checkingOpen = false;
            }
        }

        private void StartMove(Phase state)
        {
            SetState(state);
            _elapsed = 0f;
            Animate(0f);
        }

        private void Animate(float deltaTime)
        {
            _elapsed += deltaTime;
            var t = moveSeconds > 0f ? Mathf.Clamp01(_elapsed / moveSeconds) : 1f;
            var a = Mathf.SmoothStep(0f, 1f, t);
            var cam = HeadCamera();
            var position = _state == Phase.Recentering && cam != null
                ? LauncherLayout.ArcLerp(cam.transform.position, _from.position, _to.position, a)
                : Vector3.Lerp(_from.position, _to.position, a);
            panelRoot.SetPositionAndRotation(position, Quaternion.Slerp(_from.rotation, _to.rotation, a));
            panelRoot.localScale = Vector3.one * Mathf.Lerp(_fromScale, _toScale, a);
            if (t < 1f)
                return;
            if (_state == Phase.Opening || _state == Phase.Recentering)
            {
                SetState(Phase.Open);
                SetPanelVisible(true, true);
                NotifyState();
            }
            else
            {
                FinishMinimize();
            }
        }

        private void FinishMinimize()
        {
            SettleMinimized();
            NotifyState();
        }

        private void SettleMinimized()
        {
            SetState(Phase.Minimized);
            SetPanelVisible(false, false);
            panelRoot.localScale = Vector3.one * PanelScale;
            ShowLauncherIfReady();
        }

        private void ShowLauncherIfReady()
        {
            if (!_world || HeadCamera() != null)
                launcherRoot.gameObject.SetActive(true);
        }

        private PanelState PublicState
        {
            get
            {
                switch (_state)
                {
                    case Phase.Opening:
                    case Phase.Open:
                    case Phase.Recentering:
                        return PanelState.Open;
                    case Phase.Closed:
                        return PanelState.Closed;
                    default:
                        return PanelState.Minimized;
                }
            }
        }

        private void SetState(Phase state) => _state = state;

        // 상태 이벤트는 공개 메서드가 할 일을 모두 마친 뒤 마지막에 냅니다. 구독자가 그 안에서 다른 메서드를 불러도 상태가 어긋나지 않게 하려는 것입니다.
        private void NotifyState()
        {
            var now = PublicState;
            if (now == _reported)
                return;
            _reported = now;
            StateChanged?.Invoke(now);
        }

        private void SetPanelVisible(bool visible, bool interactive)
        {
            panelGroup.alpha = visible ? 1f : 0f;
            panelGroup.interactable = interactive;
            panelGroup.blocksRaycasts = interactive;
        }

        private float PanelScale => panelWidth / WorldPanelSize.x;

        private static void UseCamera(Component target, Camera cam)
        {
            var canvas = target.GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera != cam)
                canvas.worldCamera = cam;
        }

        // 데스크톱 패널은 오른쪽 아래(여백 28)에 놓고, 화면이 낮으면 높이를 min(680, 화면 높이 - 48)로 줄입니다.
        // 버튼은 둔 자리에서 화면 안으로 가두고, 패널은 버튼이 옮겨진 만큼 따라가되 여백(가까운 쪽은 원래 여백, 위쪽은 48 - 아래 여백) 안에 둡니다.
        private void LayoutScreen()
        {
            _lastCanvasSize = CanvasSize();
            var height = Mathf.Min(ScreenPanelSize.y, _lastCanvasSize.y - ScreenViewportGap);
            panelRoot.sizeDelta = new Vector2(ScreenPanelSize.x, Mathf.Max(120f, height));
            if (!_screenGaps)
                return;
            // 간격과 화면 안 가둠은 보이는 버튼으로 계산하고, 그림 사각형은 여백만큼 바깥으로 둡니다.
            var inset = ScreenInset();
            var button = VisibleButtonSize();
            var gap = new Vector2(
                ScreenLauncherLayout.ClampButtonGap(_launcherGap.x, _lastCanvasSize.x, button.x),
                ScreenLauncherLayout.ClampButtonGap(_launcherGap.y, _lastCanvasSize.y, button.y));
            SetGap(launcherRoot, gap - inset);
            var panelSize = panelRoot.sizeDelta;
            SetGap(panelRoot, new Vector2(
                ScreenLauncherLayout.PanelGap(_panelRestGap.x + gap.x - _launcherRestGap.x, _lastCanvasSize.x, panelSize.x, _panelRestGap.x, _panelRestGap.x),
                ScreenLauncherLayout.PanelGap(_panelRestGap.y + gap.y - _launcherRestGap.y, _lastCanvasSize.y, panelSize.y, _panelRestGap.y, ScreenViewportGap - _panelRestGap.y)));
        }

        // 버튼과 패널이 오른쪽 아래 기준이면 장면에 놓인 자리를 기본 간격으로 삼고, 버튼에 끌기 부품을 붙입니다.
        // 기준점을 바꿔 쓴 장면은 예전처럼 자리를 건드리지 않습니다(끌기 없음).
        private void PrepareScreenGaps()
        {
            _screenGaps = IsBottomRight(launcherRoot) && IsBottomRight(panelRoot);
            if (!_screenGaps)
                return;
            _launcherRestGap = GapOf(launcherRoot);
            _panelRestGap = GapOf(panelRoot);
            if (!_launcherGapSet)
                _launcherGap = _launcherRestGap;
            _dragHandle = launcherButton.GetComponent<LauncherDragHandle>();
            if (_dragHandle == null)
                _dragHandle = launcherButton.gameObject.AddComponent<LauncherDragHandle>();
            _dragHandle.enabled = screenLauncherDraggable;
        }

        // 그림을 쓰는 데스크톱 버튼의 축별 투명 여백입니다. 글자 버튼이나 XR 런처면 0입니다.
        private Vector2 ScreenInset()
        {
            if (_world || _lookSprite == null)
                return Vector2.zero;
            var size = launcherRoot.sizeDelta;
            return new Vector2(
                ScreenLauncherLayout.ClampInset(screenLauncherImageInset, size.x),
                ScreenLauncherLayout.ClampInset(screenLauncherImageInset, size.y));
        }

        // 간격과 화면 안 가둠에 쓰는, 보이는 버튼의 크기입니다(여백이 없으면 사각형 그대로).
        private Vector2 VisibleButtonSize()
        {
            var size = launcherRoot.sizeDelta;
            if (_world || _lookSprite == null)
                return size;
            return new Vector2(
                ScreenLauncherLayout.VisibleSize(size.x, screenLauncherImageInset),
                ScreenLauncherLayout.VisibleSize(size.y, screenLauncherImageInset));
        }

        private static bool IsBottomRight(RectTransform rect)
        {
            var corner = new Vector2(1f, 0f);
            return rect.anchorMin == corner && rect.anchorMax == corner && rect.pivot == corner;
        }

        private static Vector2 GapOf(RectTransform rect) => new Vector2(-rect.anchoredPosition.x, rect.anchoredPosition.y);

        private static void SetGap(RectTransform rect, Vector2 gap) => rect.anchoredPosition = new Vector2(-gap.x, gap.y);

        // 끈 뒤에 떼는 것은 클릭이 아닙니다. 입력 모듈은 뗄 때 뗌, 클릭, 끌기 끝 순서로 같은 프레임에 보내므로,
        // 끌기 부품이 뗌에서 남긴 프레임 표시로 가립니다. 끄는 중 상태로 가리지 않아, 끌기 끝 알림이 오지 않은 경우에도 다음 클릭이 막히지 않습니다.
        private void OnLauncherClicked()
        {
            if (Time.frameCount != _noClickFrame)
                Open();
        }

        // 이번 프레임의 버튼 클릭을 무시합니다. 끈 포인터를 뗄 때 끌기 부품이 부릅니다.
        internal void SuppressLauncherClick() => _noClickFrame = Time.frameCount;

        // 아래 셋은 버튼의 끌기 부품(LauncherDragHandle)이 부릅니다. 누를 때 놓여 있던(가둔) 자리에서 시작합니다.
        internal bool BeginLauncherDrag()
        {
            if (!_ready || _world || !_screenGaps || !screenLauncherDraggable)
                return false;
            _draggingLauncher = true;
            _dragStartGap = GapOf(launcherRoot) + ScreenInset();
            return true;
        }

        // pointerMove는 누른 자리에서 포인터가 움직인 화면 픽셀입니다. 가둔 값을 기억합니다.
        internal void DragLauncher(Vector2 pointerMove)
        {
            if (!_draggingLauncher)
                return;
            var scale = CanvasScale();
            var canvas = CanvasSize();
            var button = VisibleButtonSize();
            _launcherGap = new Vector2(
                ScreenLauncherLayout.ClampButtonGap(ScreenLauncherLayout.DraggedGap(_dragStartGap.x, pointerMove.x, scale, true), canvas.x, button.x),
                ScreenLauncherLayout.ClampButtonGap(ScreenLauncherLayout.DraggedGap(_dragStartGap.y, pointerMove.y, scale, false), canvas.y, button.y));
            _launcherGapSet = true;
            LayoutScreen();
        }

        internal void EndLauncherDrag() => _draggingLauncher = false;

        private Vector2 CanvasSize()
        {
            var scale = Mathf.Max(0.01f, CanvasScale());
            return DisplaySize() / scale;
        }

        // 캔버스가 그려지는 화면의 픽셀 크기입니다(CanvasScaler와 같은 기준. 두 번째 화면에 띄운 캔버스는 그 화면 크기).
        private Vector2 DisplaySize()
        {
            var index = _rootCanvas.targetDisplay;
            if (index > 0 && index < Display.displays.Length)
                return new Vector2(Display.displays[index].renderingWidth, Display.displays[index].renderingHeight);
            var size = _rootCanvas.renderingDisplaySize;
            return size.x > 0f && size.y > 0f ? size : new Vector2(Screen.width, Screen.height);
        }

        // 화면 크기에 맞춰 늘어나는 캔버스는 CanvasScaler가 아직 계산하지 않았을 수 있어(Awake) 화면 크기에서 직접 구합니다.
        // 고정 픽셀은 설정한 배율, 물리 크기(DPI에 따라 정해짐)나 CanvasScaler가 없으면 캔버스의 실제 배율입니다.
        private float CanvasScale()
        {
            // CanvasScaler가 없거나 꺼져 있으면 캔버스에 남아 있는 실제 배율입니다.
            if (_rootScaler == null || !_rootScaler.enabled)
                return _rootCanvas.scaleFactor;
            switch (_rootScaler.uiScaleMode)
            {
                case CanvasScaler.ScaleMode.ScaleWithScreenSize:
                    var reference = _rootScaler.referenceResolution;
                    var display = DisplaySize();
                    var match = _rootScaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? ScreenMatch.Expand
                        : _rootScaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? ScreenMatch.Shrink
                        : ScreenMatch.WidthOrHeight;
                    return ScreenLauncherLayout.CanvasScale(display.x, display.y, reference.x, reference.y, match, _rootScaler.matchWidthOrHeight);
                case CanvasScaler.ScaleMode.ConstantPixelSize:
                    return _rootScaler.scaleFactor;
                default:
                    return _rootCanvas.scaleFactor;
            }
        }

        // ── 코드로 만들기 ─────────────────────────────────

        private static readonly Color FrameColor = new Color(0.13f, 0.14f, 0.17f, 1f);
        internal static readonly Color ButtonColor = new Color(0.16f, 0.18f, 0.24f, 0.96f);

        /// <summary>
        /// XR용 런처와 패널을 만듭니다. 패널 캔버스·런처 캔버스는 실행 중에 월드 좌표로 옮겨지므로 부모 위치는 상관없습니다.
        /// 주소 등 패널 설정은 Start 전에 <see cref="Panel"/>로 바꿉니다.
        /// </summary>
        public static WebViewLauncher CreateWorld(string name = "WebView Launcher (World)", Transform parent = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.SetActive(false);

            var panelCanvas = NewCanvas("Panel", root.transform, RenderMode.WorldSpace, WorldPanelSize);
            var group = panelCanvas.gameObject.AddComponent<CanvasGroup>();
            var frame = NewImage("Frame", panelCanvas.transform, FrameColor, 24f);
            Stretch(frame.rectTransform, 0f);
            var web = NewImage("Web", frame.transform, Color.white, 24f - WorldBorder);
            Stretch(web.rectTransform, WorldBorder);
            web.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var panelRect = Stretch(new GameObject("WebViewPanel", typeof(RectTransform)).GetComponent<RectTransform>(), 0f, web.transform);
            var webPanel = panelRect.gameObject.AddComponent<WebViewPanel>();
            PanelCloseButton.Create(panelCanvas.transform);

            var launcherCanvas = NewCanvas("Launcher", root.transform, RenderMode.WorldSpace, new Vector2(280f, 100f));
            var (button, text) = NewLauncherButton(launcherCanvas.transform, 44);
            Stretch((RectTransform)button.transform, 0f);

            var launcher = root.AddComponent<WebViewLauncher>();
            launcher.Wire(webPanel, (RectTransform)panelCanvas.transform, group, (RectTransform)launcherCanvas.transform, button, text);
            PanelRecallButton.Create(root.transform);
            WebKeyboard.Create(root.transform);
            root.SetActive(true);
            return launcher;
        }

        /// <summary>데스크톱용 런처와 패널을 화면 오버레이 캔버스(1920×1080 기준으로 늘어남)에 만듭니다.</summary>
        public static WebViewLauncher CreateScreen(string name = "WebView Launcher (Screen)", Transform parent = null)
        {
            var canvas = NewCanvas(name, parent, RenderMode.ScreenSpaceOverlay, Vector2.zero);
            var root = canvas.gameObject;
            root.SetActive(false);
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var area = BottomRight(new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>(), root.transform, ScreenPanelSize);
            var group = area.gameObject.AddComponent<CanvasGroup>();
            var web = NewImage("Web", area, Color.white, 24f);
            Stretch(web.rectTransform, 0f);
            web.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var panelRect = Stretch(new GameObject("WebViewPanel", typeof(RectTransform)).GetComponent<RectTransform>(), 0f, web.transform);
            var webPanel = panelRect.gameObject.AddComponent<WebViewPanel>();

            var (button, text) = NewLauncherButton(root.transform, 26);
            BottomRight((RectTransform)button.transform, root.transform, new Vector2(180f, 64f));

            var launcher = root.AddComponent<WebViewLauncher>();
            launcher.Wire(webPanel, area, group, (RectTransform)button.transform, button, text);
            root.AddComponent<LauncherHotkey>();
            root.SetActive(true);
            return launcher;
        }

        private void Wire(WebViewPanel webPanel, RectTransform panelArea, CanvasGroup group, RectTransform launcherArea, Button launcher, Text text)
        {
            panel = webPanel;
            panelRoot = panelArea;
            panelGroup = group;
            launcherRoot = launcherArea;
            launcherButton = launcher;
            label = text;
        }

        internal static Canvas NewCanvas(string name, Transform parent, RenderMode mode, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = mode;
            if (mode == RenderMode.WorldSpace)
                ((RectTransform)go.transform).sizeDelta = size;
            return canvas;
        }

        internal static Image NewImage(string name, Transform parent, Color color, float radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RoundedCorners));
            go.transform.SetParent(parent, false);
            go.GetComponent<RoundedCorners>().Radius = radius;
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        internal static RectTransform Stretch(RectTransform rect, float inset, Transform parent = null)
        {
            if (parent != null)
                rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        private static RectTransform BottomRight(RectTransform rect, Transform parent, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-ScreenMargin, ScreenMargin);
            rect.sizeDelta = size;
            return rect;
        }

        private static (Button, Text) NewLauncherButton(Transform parent, int fontSize)
        {
            var image = NewImage("Launcher Button", parent, ButtonColor, 50f);
            var text = NewText(image.rectTransform, DefaultLabel, fontSize);
            return (image.gameObject.AddComponent<Button>(), text);
        }

        internal static Text NewText(RectTransform parent, string value, int fontSize)
        {
            var rect = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            Stretch(rect, 0f, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }
    }

    /// <summary>XR 런처를 두는 방식입니다.</summary>
    public enum LauncherFollow
    {
        /// <summary>고개를 크게 돌릴 때만 수평으로 늦게 따라옵니다(기본).</summary>
        Lazy,

        /// <summary>매 프레임 머리 방향 기준 같은 자리에 둡니다. 고개를 기울여도 화면 기준 수평입니다.</summary>
        ViewLocked
    }
}
