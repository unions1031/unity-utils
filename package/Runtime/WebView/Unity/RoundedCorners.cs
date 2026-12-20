// UI Image를 모서리가 둥근 사각형으로 그리는 컴포넌트(스프라이트를 실행 중에 만들어 9분할로 늘림)
using UnityEngine;
using UnityEngine.UI;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 같은 오브젝트의 <see cref="Image"/>를 반지름 <see cref="Radius"/>(캔버스 단위)의 둥근 사각형으로 만듭니다.
    /// <see cref="Mask"/>와 함께 쓰면 자식(웹뷰 화면)의 모서리도 둥글게 잘립니다. 잘린 모서리 바깥도 입력은 받습니다.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class RoundedCorners : MonoBehaviour
    {
        // 스프라이트 원본 반지름(픽셀). Image.pixelsPerUnitMultiplier로 원하는 반지름에 맞춥니다.
        private const int SourceRadius = 32;
        private static Sprite _sprite;

        [Tooltip("모서리 반지름(캔버스 단위)")]
        [SerializeField] private float radius = 24f;

        public float Radius
        {
            get => radius;
            set
            {
                radius = value;
                Apply();
            }
        }

        private void OnEnable() => Apply();

        private void Apply()
        {
            // 실행 중에만 바꿉니다. 편집 중에 바꾸면 저장할 수 없는 스프라이트 참조가 장면·프리팹에 남습니다.
            if (!Application.isPlaying)
                return;
            var image = GetComponent<Image>();
            if (image == null)
                return;
            image.sprite = Sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = SourceRadius / Mathf.Max(0.5f, radius);
        }

        // 가장자리 1픽셀을 부드럽게 한 흰색 둥근 사각형. 모든 RoundedCorners가 같이 씁니다.
        private static Sprite Sprite
        {
            get
            {
                if (_sprite != null)
                    return _sprite;
                const int size = SourceRadius * 2 + 2;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "UnityUtils Rounded Rect",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - SourceRadius));
                        var dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - SourceRadius));
                        var alpha = Mathf.Clamp01(SourceRadius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(SourceRadius, SourceRadius, SourceRadius, SourceRadius));
                _sprite.name = texture.name;
                _sprite.hideFlags = HideFlags.HideAndDontSave;
                return _sprite;
            }
        }
    }
}
