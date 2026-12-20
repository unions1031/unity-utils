// XR 웹뷰 패널 아래에 뜨는 가상 키보드(한/영 두벌식, 웹 입력칸에 포커스가 가면 뜨고, 다른 곳을 누르면 사라짐)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityUtils.Bridge;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 웹 페이지의 입력칸에 포커스가 가면 XR 패널 아래 앞쪽에 뜨는 가상 키보드입니다. 친 글자는 입력칸에 바로 써 넣습니다.
    /// 웹 페이지의 다른 곳을 눌러 입력칸 포커스가 빠지거나, 키보드·웹 화면 밖을 누르면 사라집니다.
    /// <see cref="WebViewLauncher.CreateWorld"/>가 만들어 두며, 필요 없으면 지우면 됩니다. 입력칸 값은 Unity로 받지 않습니다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    public sealed class WebKeyboard : MonoBehaviour
    {
        /// <summary>키보드 캔버스 크기(캔버스 단위). 폭 <c>width</c>로 줄여 씁니다.</summary>
        public static readonly Vector2 CanvasSize = new Vector2(1000f, 380f);

        private static readonly Color ShiftOnColor = new Color(0.30f, 0.45f, 0.85f, 0.96f);
        private const float Pad = 14f;
        private const float KeyGap = 10f;
        private const string KoreanRow1 = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ";
        private const string KoreanShiftRow1 = "ㅃㅉㄸㄲㅆㅛㅕㅑㅒㅖ";
        private const string KoreanRow2 = "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ";
        private const string KoreanRow3 = "ㅋㅌㅊㅍㅠㅜㅡ";
        private const string EnglishRow1 = "qwertyuiop";
        private const string EnglishRow2 = "asdfghjkl";
        private const string EnglishRow3 = "zxcvbnm";
        private const string SymbolRow1 = "1234567890";
        private const string SymbolRow2 = "-/:;()@\"'";
        private const string SymbolRow3 = ".,?!#&*";

        [Tooltip("비우면 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;
        [Tooltip("키보드 폭(m)")]
        [SerializeField] private float width = 0.5f;
        [Tooltip("패널 아래 끝과 키보드 위 끝 사이(m)")]
        [SerializeField] private float gap = 0.03f;
        [Tooltip("패널보다 사용자 쪽으로 당기는 거리(m)")]
        [SerializeField] private float forward = 0.06f;
        [Tooltip("키보드 아래쪽이 사용자 쪽으로 오게 눕히는 각도(도)")]
        [SerializeField] private float tilt = 25f;
        [Tooltip("처음에 한글로 시작합니다.")]
        [SerializeField] private bool startKorean = true;

        private readonly HangulComposer _composer = new HangulComposer();
        private readonly List<(Text label, int row, int index)> _charKeys = new List<(Text, int, int)>();
        private Canvas _canvas;
        private CanvasGroup _group;
        private Text _modeLabel, _langLabel;
        private Image _shiftKey;
        private IDisposable _registration;
        private WebViewPanel _panel;
        private bool _focused;
        private bool _korean;
        private bool _shift;
        private bool _symbols;
        private bool _shown = true;
        private int _seq;

        /// <summary>키보드를 만들 때 알립니다(XR 입력 어셈블리가 바깥 누름을 알려 주는 데 씀).</summary>
        public static event Action<WebKeyboard> Created;

        /// <summary>키보드가 보이면 true입니다.</summary>
        public bool IsShown => _shown;

        /// <summary>웹 입력칸에 포커스가 있다고 알려 왔으면 true입니다(패널이 닫혀 있으면 키보드는 숨음).</summary>
        public bool IsFocused => _focused;

        /// <summary>한글 자판이면 true입니다.</summary>
        public bool IsKorean => _korean;

        private void Awake()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>(true);
            _canvas = GetComponent<Canvas>();
            _group = GetComponent<CanvasGroup>();
            _korean = startKorean;
            WebViewPanel.PrepareWorldCanvas(_canvas);
            BuildKeys();
            Show(false);
            _panel = launcher != null ? launcher.Panel : null;
            if (_panel != null)
                _panel.PageLoaded.AddListener(OnPageLoaded);
            Created?.Invoke(this);
        }

        // 패널의 허용 출처는 Bridge를 처음 쓸 때 정해지므로, 코드로 만든 뒤 주소를 바꿀 수 있게 Start에서 등록합니다.
        private void Start()
        {
            if (_panel != null)
                _registration = _panel.Bridge.Register(KeyboardScripts.FocusCommand, OnFocus);
        }

        private void OnDestroy()
        {
            _registration?.Dispose();
            if (_panel != null)
                _panel.PageLoaded.RemoveListener(OnPageLoaded);
        }

        private void OnPageLoaded(string url)
        {
            _focused = false;
            _composer.Reset();
            _seq = 0; // 새 페이지의 대기열은 1번부터 받습니다.
            _panel.View?.ExecuteScript(KeyboardScripts.Install);
        }

        private object OnFocus(BridgeCall call)
        {
            FocusPayload focus;
            try
            {
                focus = call.PayloadAs<FocusPayload>();
            }
            catch (Exception)
            {
                throw new BridgeException("bad_request", "잘못된 요청입니다.");
            }
            _composer.Reset();
            _focused = focus != null && focus.open;
            if (_focused && focus.kind == "password" && _korean)
                SetKorean(false);
            return null;
        }

        internal sealed class FocusPayload
        {
            public bool open;
            public string kind;
        }

        private void LateUpdate()
        {
            var cam = launcher != null && launcher.IsWorld ? launcher.HeadCamera() : null;
            if (cam == null || !_focused || launcher.State != PanelState.Open || launcher.IsMoving)
            {
                Show(false);
                return;
            }
            if (_canvas.worldCamera != cam)
                _canvas.worldCamera = cam;
            var panelRoot = launcher.PanelRoot;
            var r = panelRoot.rect;
            var bottom = panelRoot.TransformPoint(new Vector3(r.center.x, r.yMin, 0f));
            var rotation = panelRoot.rotation * Quaternion.Euler(tilt, 0f, 0f);
            var rect = (RectTransform)transform;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.SetPositionAndRotation(bottom - panelRoot.up * gap - panelRoot.forward * forward, rotation);
            rect.localScale = Vector3.one * (width / CanvasSize.x);
            Show(true);
        }

        /// <summary>
        /// 포인터를 누른 대상을 알려 줍니다(XR 입력 어셈블리가 부름). 키보드나 웹 화면 밖이면 키보드를 닫고 입력칸 포커스를 뺍니다.
        /// 웹 화면 안을 누른 경우는 웹 페이지가 포커스 변화로 알려 줍니다.
        /// </summary>
        public void NotifyPointerDown(GameObject target)
        {
            if (!_shown)
                return;
            if (target != null && (target.transform.IsChildOf(transform) || (_panel != null && target.transform.IsChildOf(_panel.transform))))
                return;
            Dismiss();
        }

        /// <summary>키보드를 닫고 웹 입력칸의 포커스를 뺍니다.</summary>
        public void Dismiss()
        {
            _composer.Commit();
            _focused = false;
            Show(false);
            Run(KeyboardScripts.Blur(++_seq));
        }

        // ── 키 ─────────────────────────────────

        private void PressChar(int row, int index)
        {
            var c = CharAt(row, index);
            if (c == '\0')
                return;
            Send(_korean && !_symbols ? _composer.Input(c) : _composer.InputText(c.ToString()));
            if (_shift)
                SetShift(false);
        }

        private void PressBackspace() => Send(_composer.Backspace());

        private void PressSpace() => Send(_composer.InputText(" "));

        private void PressEnter()
        {
            _composer.Commit();
            Run(KeyboardScripts.Enter(++_seq));
        }

        private void PressShift()
        {
            if (!_symbols)
                SetShift(!_shift);
        }

        private void PressMode()
        {
            _composer.Commit();
            _symbols = !_symbols;
            _shift = false;
            Relabel();
        }

        private void PressLanguage()
        {
            _composer.Commit();
            SetKorean(!_korean);
        }

        private void Send(TextEdit edit)
        {
            if (!edit.IsEmpty)
                Run(KeyboardScripts.Edit(++_seq, edit.DeleteBefore, edit.Insert));
        }

        private void Run(string script)
        {
            if (_panel != null && _panel.IsPageReady)
                _panel.View?.ExecuteScript(script);
        }

        private void SetShift(bool shift)
        {
            _shift = shift;
            Relabel();
        }

        private void SetKorean(bool korean)
        {
            _korean = korean;
            _symbols = false;
            _shift = false;
            Relabel();
        }

        private char CharAt(int row, int index)
        {
            var line = RowText(row);
            return index < line.Length ? line[index] : '\0';
        }

        private string RowText(int row)
        {
            if (_symbols)
                return row == 0 ? SymbolRow1 : row == 1 ? SymbolRow2 : SymbolRow3;
            if (_korean)
                return row == 0 ? (_shift ? KoreanShiftRow1 : KoreanRow1) : row == 1 ? KoreanRow2 : KoreanRow3;
            var english = row == 0 ? EnglishRow1 : row == 1 ? EnglishRow2 : EnglishRow3;
            return _shift ? english.ToUpperInvariant() : english;
        }

        private void Relabel()
        {
            foreach (var (label, row, index) in _charKeys)
                label.text = CharAt(row, index).ToString();
            if (_shiftKey != null)
            {
                _shiftKey.color = _shift ? ShiftOnColor : WebViewLauncher.ButtonColor;
                _shiftKey.GetComponentInChildren<Text>().text = _symbols ? "" : "↑";
            }
            if (_modeLabel != null)
                _modeLabel.text = _symbols ? (_korean ? "가" : "ABC") : "123";
            if (_langLabel != null)
                _langLabel.text = _korean ? "한/영" : "영/한";
        }

        private void BuildKeys()
        {
            var back = WebViewLauncher.NewImage("Background", transform, new Color(0.10f, 0.11f, 0.14f, 0.97f), 24f);
            WebViewLauncher.Stretch(back.rectTransform, 0f);
            var rowHeight = (CanvasSize.y - Pad * 2f - KeyGap * 3f) / 4f;
            var unit = (CanvasSize.x - Pad * 2f - KeyGap * 9f) / 10f;

            float Y(int row) => -Pad - row * (rowHeight + KeyGap);
            float X(float units) => Pad + units * (unit + KeyGap);

            for (var i = 0; i < 10; i++)
                AddCharKey(0, i, X(i), Y(0), unit, rowHeight);
            for (var i = 0; i < 9; i++)
                AddCharKey(1, i, X(i + 0.5f), Y(1), unit, rowHeight);
            _shiftKey = (Image)AddKey("Shift", X(0), Y(2), unit * 1.5f + KeyGap * 0.5f, rowHeight, PressShift).button.targetGraphic;
            for (var i = 0; i < 7; i++)
                AddCharKey(2, i, X(i + 1.5f), Y(2), unit, rowHeight);
            AddKey("Backspace", X(8.5f), Y(2), unit * 1.5f + KeyGap * 0.5f, rowHeight, PressBackspace).label.text = "←";
            var wide = unit * 1.5f + KeyGap * 0.5f;
            _modeLabel = AddKey("Mode", X(0), Y(3), wide, rowHeight, PressMode).label;
            _langLabel = AddKey("Language", X(1.5f), Y(3), wide, rowHeight, PressLanguage).label;
            AddKey("Space", X(3f), Y(3), unit * 4f + KeyGap * 3f, rowHeight, PressSpace).label.text = "";
            AddKey("Enter", X(7f), Y(3), wide, rowHeight, PressEnter).label.text = "Enter";
            AddKey("Hide", X(8.5f), Y(3), wide, rowHeight, Dismiss).label.text = "▼";
            Relabel();
        }

        private void AddCharKey(int row, int index, float x, float y, float w, float h)
        {
            var (_, label) = AddKey("Key " + row + "-" + index, x, y, w, h, () => PressChar(row, index));
            _charKeys.Add((label, row, index));
        }

        private (Button button, Text label) AddKey(string name, float x, float y, float w, float h, Action onClick)
        {
            var image = WebViewLauncher.NewImage(name, transform, WebViewLauncher.ButtonColor, 12f);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            var button = image.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => onClick());
            var label = WebViewLauncher.NewText(rect, "", 40);
            return (button, label);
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

        /// <summary>parent 아래에 키보드 캔버스를 만듭니다. 실행 중에 패널 아래로 옮겨지므로 부모 위치는 상관없습니다.</summary>
        public static WebKeyboard Create(Transform parent)
        {
            var canvas = WebViewLauncher.NewCanvas("Keyboard", parent, RenderMode.WorldSpace, CanvasSize);
            canvas.gameObject.AddComponent<CanvasGroup>();
            return canvas.gameObject.AddComponent<WebKeyboard>();
        }
    }
}
