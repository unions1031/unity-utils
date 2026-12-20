// 샘플: 기본 머티리얼에 색만 입힘(Built-in·URP 어느 쪽이든 그대로 보이게 머티리얼 에셋을 두지 않음)
using UnityEngine;

namespace UnityUtilsSamples.WebViewBridge
{
    [RequireComponent(typeof(Renderer))]
    public sealed class TintRenderer : MonoBehaviour
    {
        [SerializeField] private Color color = new Color(0.17f, 0.19f, 0.23f);

        private void Awake() => GetComponent<Renderer>().material.color = color;
    }
}
