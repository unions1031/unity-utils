// PC VR 장면에서만 XR을 켜는 컴포넌트(데스크톱 장면·PlayMode 시험에는 XR을 켜지 않기 위해 자동 시작을 끔)
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Management;

namespace UnityUtils.DeviceTests
{
    public sealed class XrStarter : MonoBehaviour
    {
        private bool _started;

        private IEnumerator Start()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (manager == null)
            {
                Debug.LogError("[DeviceTest] XR 설정이 없습니다. 메뉴 UnityUtils/기기 시험/장면 만들기를 먼저 실행하세요.");
                yield break;
            }
            if (manager.isInitializationComplete)
                yield break; // Quest처럼 자동 시작된 경우
            yield return manager.InitializeLoader();
            if (manager.activeLoader == null)
            {
                Debug.LogError("[DeviceTest] XR을 시작하지 못했습니다. 헤드셋 연결과 OpenXR 런타임(Quest Link 등)을 확인하세요.");
                yield break;
            }
            manager.StartSubsystems();
            _started = true;
            Debug.Log("[DeviceTest] XR 시작: " + manager.activeLoader.name);
        }

        private void OnDestroy()
        {
            if (!_started)
                return;
            var manager = XRGeneralSettings.Instance.Manager;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }
}
