// dotnet 시험에서 UNITY_UTILS_VOICE_NATIVE 폴더의 sherpa-onnx 라이브러리를 쓰게 합니다(Unity에서는 플러그인 설정을 씀).
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace UnityUtils.Tests.Voice
{
    internal static class NativeTestLibrary
    {
#if !UNITY_5_3_OR_NEWER
        private static bool _installed;
#endif

        public static void Use()
        {
#if !UNITY_5_3_OR_NEWER
            if (_installed)
                return;
            _installed = true;
            var folder = Environment.GetEnvironmentVariable("UNITY_UTILS_VOICE_NATIVE");
            if (string.IsNullOrEmpty(folder))
                return;
            NativeLibrary.SetDllImportResolver(typeof(UnityUtils.Voice.Native.SherpaVoice).Assembly, (name, assembly, path) =>
            {
                if (name != "sherpa-onnx-c-api")
                    return IntPtr.Zero;
                foreach (var file in new[] { "libsherpa-onnx-c-api.dylib", "libsherpa-onnx-c-api.so", "sherpa-onnx-c-api.dll" })
                {
                    var full = Path.Combine(folder, file);
                    if (File.Exists(full))
                        return NativeLibrary.Load(full);
                }

                return IntPtr.Zero;
            });
#endif
        }
    }
}
