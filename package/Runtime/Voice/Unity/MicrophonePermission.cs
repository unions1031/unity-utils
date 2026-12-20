// 마이크 권한 확인과 요청(Android만 실제로 묻고, 다른 플랫폼은 허용으로 봄)입니다.
#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Android;
#endif

namespace UnityUtils.Voice
{
    /// <summary>마이크 권한입니다. Android는 RECORD_AUDIO 런타임 권한을 쓰고, 다른 플랫폼은 OS 설정에 맡깁니다.</summary>
    public static class MicrophonePermission
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static readonly PermissionRequestGate Gate = new PermissionRequestGate();
        private static readonly FrameClock Clock = new FrameClock();

        // 권한 창 판단 시각입니다. 같은 프레임에서는 처음 읽은 시각 하나라, 같은 알림을 받은 컴포넌트들이 같은 답을 얻습니다.
        private static double Now => Clock.Now(Time.frameCount, Time.realtimeSinceStartupAsDouble);
#endif

        /// <summary>권한이 있으면 참입니다. Android가 아니면 늘 참입니다. 권한이 확인되면 다시 묻지 않음 막힘도 풉니다.</summary>
        public static bool IsGranted
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                var granted = Permission.HasUserAuthorizedPermission(Permission.Microphone);
                // 설정에서 허용하고 돌아온 경우 Request를 다시 부르지 않아도 여기서 막힘이 풀립니다.
                if (granted)
                    Gate.Granted();
                return granted;
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// 거절 뒤 Android가 더는 묻지 않는 상태(다시 묻지 않음)라 <see cref="Request"/>가 창을 띄우지 않는 중이면 참입니다.
        /// 지금 권한이 있으면 늘 거짓입니다. 설정에서 허용하면 권한이 확인되는 순간(<see cref="IsGranted"/>·<see cref="IsBlocked"/>·<see cref="Request"/>)
        /// 풀리고, 앱을 다시 켜도 풀립니다. Android가 아니면 늘 거짓입니다.
        /// </summary>
        public static bool IsBlocked
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Gate.BlockedNow(IsGranted);
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// <see cref="Request"/>가 권한 창을 실제로 요청한 뒤 <see cref="PermissionRequestGate.DialogSeconds"/>(2초)가 지나지 않았으면 참입니다.
        /// 권한 창이 뜨면 앱이 일시 정지되거나 초점을 잃으므로, 상위 계층이 그 일시정지에서 패널을 접지 않는 등의 판단에 씁니다.
        /// 결과가 먼저 와도 요청 직후면 참입니다. 막혀서(<see cref="IsBlocked"/>) 요청하지 않았으면 거짓입니다. Android가 아니면 늘 거짓입니다.
        /// 한 프레임 안에서는 그 프레임에 처음 읽은 시각 하나로 판단하므로, 같은 일시정지 알림(OnApplicationPause)을 받은 여러 컴포넌트가
        /// 2초 경계에서도 같은 답을 얻습니다(<see cref="OnDeviceVoice"/>도 이 값으로 권한 결과 기다리기를 이어 갈지 정함). 메인 스레드에서 읽습니다.
        /// </summary>
        public static bool RequestedRecently
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Gate.RequestedRecently(Now);
#else
                return false;
#endif
            }
        }

        // 마지막 요청 뒤로 거절 결과가 왔으면 참입니다(권한 결과를 기다리는 쪽이 봄). Android가 아니면 늘 거짓입니다.
        internal static bool DeniedSinceRequest
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Gate.DeniedSinceRequest;
#else
                return false;
#endif
            }
        }

        // 앱이 초점을 잃었을 때 부릅니다. 요청 뒤 초점을 잃었다 돌아와야 권한 창에서 돌아온 것으로 봅니다.
        internal static void NoteFocusLost()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Gate.FocusLost();
#endif
        }

        // 앱이 초점을 되찾았을 때 부릅니다. 권한 창에서 돌아온 뒤의 초점 잃음은 권한 창 때문으로 보지 않게 합니다.
        internal static void NoteFocusReturned()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Gate.FocusReturned();
#endif
        }

        // 지금의 초점 잃음이 권한 창 요청 직후(돌아오기 전)라 무시할 것이면 참입니다. Android가 아니면 늘 거짓입니다.
        internal static bool IgnoresFocusLoss
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Gate.IgnoresFocusLoss(Now);
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// 권한이 없으면 시스템 권한 창을 띄웁니다(Android). 결과는 다음 <see cref="IsGranted"/>로 봅니다.
        /// 거절 직후 Android가 다시 물을 수 없다고 하면(rationale 거짓) 그 뒤로는 요청을 보내지 않습니다(<see cref="IsBlocked"/>).
        /// 막힌 상태에서 요청할 때마다 권한 화면이 잠깐 떴다 닫히며 앱이 일시 정지되는 것을 막으려는 것입니다.
        /// </summary>
        public static void Request()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Gate.ShouldRequest(IsGranted))
            {
                if (Gate.IsBlocked)
                    Debug.Log("[UnityUtils] 마이크 권한: Android가 다시 묻지 않는 상태라 요청하지 않습니다(설정에서 허용해야 함).");
                return;
            }

            // 요청마다 번호를 담은 콜백을 만들어, 지난 요청(초기화 때 요청, 그만둔 기다리기)의 늦은 거절이 새 요청의 결과로 섞이지 않게 합니다.
            var request = Gate.Requested(Now);
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Gate.Granted();
            callbacks.PermissionDenied += _ => OnDenied(request);
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void OnDenied(int request)
        {
            // 처음 묻기 전에도 거짓이라, 거절 결과를 받은 직후에만 봅니다.
            // 이 콜백은 Android UI 스레드에서 올 수 있어, 조회가 실패하면(Activity 종료 직전 등) 앱을 멈추지 않고 다시 물을 수 있는 쪽으로 둡니다.
            bool mayAskAgain;
            try
            {
                mayAskAgain = Permission.ShouldShowRequestPermissionRationale(Permission.Microphone);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UnityUtils] 마이크 권한: 다시 물을 수 있는지 확인하지 못해(" + e.GetType().Name + ") 막지 않습니다.");
                mayAskAgain = true;
            }

            var wasBlocked = Gate.IsBlocked;
            Gate.Denied(request, mayAskAgain);
            if (!wasBlocked && Gate.IsBlocked)
                Debug.Log("[UnityUtils] 마이크 권한: 거절 뒤 Android가 다시 묻지 않습니다. 이후 요청을 보내지 않습니다.");
        }
#endif
    }
}
