// 샘플: 프로젝트 입력 설정(Input System / 기존 Input Manager)에 맞는 UI 입력 모듈을 EventSystem에 붙임
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_UTILS_SAMPLE_INPUTSYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace UnityUtilsSamples.WebViewBridge
{
    [RequireComponent(typeof(EventSystem))]
    public sealed class SampleInputModule : MonoBehaviour
    {
        private void Awake()
        {
            if (GetComponent<BaseInputModule>() != null)
                return;
#if UNITY_UTILS_SAMPLE_INPUTSYSTEM && ENABLE_INPUT_SYSTEM
            gameObject.AddComponent<InputSystemUIInputModule>();
#else
            gameObject.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
