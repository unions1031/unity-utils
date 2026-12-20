// 샘플: 상위 계층을 흉내 낸 음성 시험 화면. IVoiceProvider만 보고 누르고 말하기·문장 읽기를 합니다.
using UnityEngine;
using UnityEngine.UI;
using UnityUtils.Voice;

namespace UnityUtilsSamples.Voice
{
    /// <summary>
    /// 음성 제공자를 인스펙터로 받아(IVoiceProvider를 구현한 컴포넌트) 화면을 코드로 만들고 버튼에 연결합니다.
    /// OnDeviceVoice 대신 다른 제공자를 넣어도 같은 화면이 동작합니다.
    /// </summary>
    public sealed class VoiceDemo : MonoBehaviour
    {
        [Tooltip("IVoiceProvider를 구현한 컴포넌트(기본: OnDeviceVoice)")]
        [SerializeField] private MonoBehaviour provider;

        [Tooltip("화면을 채울 UI 영역")]
        [SerializeField] private RectTransform panel;

        [SerializeField] private string sampleSentence = "안녕하세요. 기기 안에서 음성을 합성하고 있습니다.";

        private IVoiceProvider _voice;
        private Text _status;
        private Text _partial;
        private Text _final;
        private InputField _input;
        private Font _font;

        public Text FinalText => _final;

        private void Awake()
        {
            _voice = provider as IVoiceProvider;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            if (_voice == null)
            {
                _status.text = "음성 제공자가 없습니다(provider에 OnDeviceVoice를 넣으세요).";
                return;
            }

            _voice.Initialized += () => _status.text = "준비됨. 버튼을 누르는 동안 말하세요.";
            _voice.PartialTranscript += text => _partial.text = text;
            _voice.FinalTranscript += text =>
            {
                _partial.text = "";
                _final.text = string.IsNullOrEmpty(text) ? "(들린 말 없음)" : text;
                _status.text = "준비됨";
            };
            _voice.Error += ShowError;
            _voice.PlaybackFinished += () => _status.text = "읽기 끝";
            _status.text = "모델을 불러오는 중…";
        }

        private void ShowError(VoiceError error)
        {
            switch (error.Code)
            {
                case VoiceErrorCode.ModelMissing:
                case VoiceErrorCode.ModelCorrupt:
                    _status.text = "모델 팩을 확인하세요(UnityUtils/Voice/팩 설치). " + error.Message;
                    break;
                case VoiceErrorCode.RuntimeMissing:
                    _status.text = "음성 런타임 팩을 설치하세요(UnityUtils/Voice/팩 설치). " + error.Message;
                    break;
                case VoiceErrorCode.MicrophonePermissionDenied:
                    _status.text = "마이크 권한을 허용한 뒤 다시 누르세요.";
                    break;
                case VoiceErrorCode.MicrophoneNotFound:
                    _status.text = "마이크 장치가 없습니다.";
                    break;
                default:
                    _status.text = error.ToString();
                    break;
            }
        }

        private void OnPress()
        {
            if (_voice == null)
                return;
            _partial.text = "";
            _final.text = "";
            _status.text = "듣는 중…";
            _voice.BeginListening();
        }

        private void OnRelease() => _voice?.EndListening();

        private void OnSpeak()
        {
            if (_voice == null)
                return;
            _status.text = "읽는 중…";
            _voice.Speak(_input.text);
        }

        private void OnCancel()
        {
            _voice?.Cancel();
            _status.text = "멈춤";
        }

        // ── 화면 ─────────────────────────────────────────

        private void BuildUi()
        {
            // Unity 오브젝트는 ??로 없음을 판단하면 안 됩니다(편집기의 가짜 null).
            var background = panel.gameObject.GetComponent<Image>();
            if (background == null)
                background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.1f, 0.11f, 0.14f, 0.96f);
            var layout = panel.gameObject.GetComponent<VerticalLayoutGroup>();
            if (layout == null)
                layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 28, 28);
            layout.spacing = 14;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Label("기기 안 음성 시험", 34, FontStyle.Bold, Color.white);
            _status = Label("", 22, FontStyle.Normal, new Color(0.7f, 0.85f, 1f));

            var hold = NewButton("누르고 말하기", 84, new Color(0.18f, 0.45f, 0.85f));
            var holdButton = hold.gameObject.AddComponent<HoldButton>();
            holdButton.pressed.AddListener(OnPress);
            holdButton.released.AddListener(OnRelease);

            _partial = Label("", 24, FontStyle.Italic, new Color(0.75f, 0.75f, 0.75f));
            _final = Label("", 28, FontStyle.Bold, Color.white);

            _input = NewInput(sampleSentence);
            var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(panel, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 12;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
            NewButton("읽기", 64, new Color(0.2f, 0.55f, 0.35f), row).onClick.AddListener(OnSpeak);
            NewButton("멈춤", 64, new Color(0.5f, 0.25f, 0.25f), row).onClick.AddListener(OnCancel);

            // 모델 라이선스(OpenRAIL-M)가 요구하는 AI 생성 음성 표시
            Label("읽기 소리는 AI가 합성한 음성입니다(Supertonic 3, OpenRAIL-M).", 18, FontStyle.Normal, new Color(0.6f, 0.6f, 0.6f));
        }

        private Text Label(string text, int size, FontStyle style, Color color)
        {
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(panel, false);
            label.font = _font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.gameObject.AddComponent<LayoutElement>().minHeight = size + 10;
            return label;
        }

        private Button NewButton(string text, float height, Color color, RectTransform parent = null)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent != null ? parent : panel, false);
            go.GetComponent<Image>().color = color;
            go.AddComponent<LayoutElement>().preferredHeight = height;
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var rect = (RectTransform)label.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            label.font = _font;
            label.fontSize = 28;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.text = text;
            return go.GetComponent<Button>();
        }

        private InputField NewInput(string text)
        {
            var go = new GameObject("Sentence", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(panel, false);
            go.GetComponent<Image>().color = new Color(0.95f, 0.95f, 0.95f);
            go.AddComponent<LayoutElement>().preferredHeight = 96;
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var rect = (RectTransform)label.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14, 8);
            rect.offsetMax = new Vector2(-14, -8);
            label.font = _font;
            label.fontSize = 24;
            label.color = Color.black;
            label.supportRichText = false;
            var input = go.GetComponent<InputField>();
            input.textComponent = label;
            input.lineType = InputField.LineType.MultiLineNewline;
            input.text = text;
            return input;
        }
    }
}
