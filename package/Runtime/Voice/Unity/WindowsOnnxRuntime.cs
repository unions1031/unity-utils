// Windows에서 sherpa-onnx보다 먼저 함께 배포한 onnxruntime.dll을 전체 경로로 올립니다(System32의 다른 버전 방지, 실기 미확인).
using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace UnityUtils.Voice
{
    // Windows 11에는 System32\onnxruntime.dll(다른 버전)이 있을 수 있습니다. 같은 이름 모듈이 먼저 올라가 있으면
    // sherpa-onnx-c-api.dll이 그것을 쓰므로, 첫 P/Invoke 전에 플러그인 폴더의 onnxruntime.dll을 전체 경로로 올립니다.
    // 실제 Windows PC에서 확인하지 않았습니다(이 저장소 작업 환경은 Mac). 불러온 뒤 버전은 SherpaVoice.Load가 확인합니다.
    internal static class WindowsOnnxRuntime
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const uint LoadWithAlteredSearchPath = 0x00000008;
        private static bool _loaded;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryExW(string fileName, IntPtr file, uint flags);
#endif

        // 메인 스레드에서 부릅니다(Application.dataPath).
        public static string BundledPath()
        {
#if UNITY_EDITOR_WIN
            return Path.Combine(Application.dataPath, "UnityUtilsVoice", "Plugins", "win-x64", "onnxruntime.dll");
#elif UNITY_STANDALONE_WIN
            return Path.Combine(Application.dataPath, "Plugins", "x86_64", "onnxruntime.dll");
#else
            return null;
#endif
        }

        public static void Preload(string path)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (_loaded || string.IsNullOrEmpty(path) || !File.Exists(path))
                return;
            // LOAD_WITH_ALTERED_SEARCH_PATH는 '\' 구분의 절대 경로를 요구합니다(dataPath는 '/' 구분).
            if (LoadLibraryExW(Path.GetFullPath(path), IntPtr.Zero, LoadWithAlteredSearchPath) == IntPtr.Zero)
                throw new VoiceException(VoiceErrorCode.RuntimeMissing, "onnxruntime.dll을 불러오지 못했습니다(오류 " + Marshal.GetLastWin32Error() + ").");
            _loaded = true;
#endif
        }
    }
}
