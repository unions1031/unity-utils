// 샘플: 프로젝트에서 XR 자동 시작을 꺼 두었어도 XR 장면에서는 XR을 켬(이미 켜져 있으면 아무것도 안 함)
using System.Collections;
using UnityEngine;
#if UNITY_UTILS_SAMPLE_XR
using UnityEngine.XR.Management;
#endif

namespace UnityUtilsSamples.WebViewBridge
{
    public sealed class XrAutoStart : MonoBehaviour
    {
#if UNITY_UTILS_SAMPLE_XR
        private bool _startedHere;

        private IEnumerator Start()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (manager == null || manager.activeLoader != null)
                yield break;
            yield return manager.InitializeLoader();
            if (manager.activeLoader == null)
            {
                Debug.LogWarning("[UnityUtils 샘플] XR을 시작하지 못했습니다. 헤드셋 연결과 OpenXR 설정을 확인하세요.");
                yield break;
            }
            manager.StartSubsystems();
            _startedHere = true;
        }

        private void OnDestroy()
        {
            if (!_startedHere)
                return;
            var manager = XRGeneralSettings.Instance.Manager;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
#endif
    }
}
