// 음성 모델 팩·네이티브 런타임 팩 zip을 확인해 프로젝트에 설치하고 플러그인 설정을 맞추는 에디터 메뉴입니다.
using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace UnityUtils.Voice.Editor
{
    /// <summary>
    /// 팩 zip을 임시 폴더에 풀어 manifest.json대로 전체 SHA-256을 확인한 뒤에만 설치합니다.
    /// 매니페스트는 zip 안에 있으므로 이 확인은 전송·저장 손상을 잡습니다. 받는 곳을 믿을 수 있는지는 zip SHA-256(Release 설명에 적은 값)을 넣어 확인합니다.
    /// 런타임 팩(voice-runtime-*)은 Assets/UnityUtilsVoice/Plugins/&lt;플랫폼&gt;, 모델 팩은 Assets/StreamingAssets/UnityUtilsVoice/&lt;이름&gt;에 둡니다.
    /// </summary>
    public static class VoicePackInstaller
    {
        public const string PluginRoot = "Assets/UnityUtilsVoice/Plugins";
        public const string ModelRoot = "Assets/StreamingAssets/" + OnDeviceVoice.StreamingFolder;
        private const string RuntimePrefix = "voice-runtime-";

        [MenuItem("UnityUtils/Voice/팩 설치(zip 파일)")]
        private static void InstallFromFileMenu()
        {
            var zip = EditorUtility.OpenFilePanel("음성 팩 zip", "", "zip");
            if (string.IsNullOrEmpty(zip))
                return;
            Report(() => Install(zip));
        }

        [MenuItem("UnityUtils/Voice/팩 받기(주소)")]
        private static void DownloadMenu() => VoicePackDownloadWindow.Open();

        /// <summary>zip 팩을 설치하고 설치한 폴더(Assets 기준 경로)를 돌려줍니다. 실패하면 VoiceException이 납니다.</summary>
        public static string Install(string zipPath, string expectedZipSha256 = null)
        {
            if (!string.IsNullOrWhiteSpace(expectedZipSha256)
                && !string.Equals(PackVerifier.Sha256Of(zipPath), expectedZipSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new VoiceException(VoiceErrorCode.ModelCorrupt, "zip SHA-256이 넣은 값과 다릅니다.");
            var name = ReadPackName(zipPath);
            string target;
            string platform = null;
            if (name.StartsWith(RuntimePrefix, StringComparison.Ordinal))
            {
                platform = name.Substring(RuntimePrefix.Length);
                if (platform != "osx-arm64" && platform != "win-x64" && platform != "android-arm64")
                    throw new VoiceException(VoiceErrorCode.ModelCorrupt, "알 수 없는 런타임 팩입니다: " + name);
                target = PluginRoot + "/" + platform;
            }
            else
            {
                target = ModelRoot + "/" + name;
            }

            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            var installed = PackInstaller.InstallZip(zipPath, Path.Combine(projectRoot, target));
            if (installed.Name != name)
                throw new VoiceException(VoiceErrorCode.ModelCorrupt, "팩 이름이 설치 중 달라졌습니다.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (platform != null)
            {
                ConfigurePlugins(target, platform);
                // 이미 올라간 네이티브 라이브러리는 편집기를 다시 시작해야 바뀝니다(Windows는 올라간 DLL 때문에 교체가 실패할 수 있음).
                Debug.Log("[UnityUtils.Voice] 런타임 팩을 바꿨다면 편집기를 다시 시작하세요.");
            }

            return target;
        }

        /// <summary>주소에서 zip을 받아 설치합니다(진행 막대 표시). 실패하면 예외가 납니다.</summary>
        public static string Download(string url, string expectedZipSha256 = null)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeFile)
                throw new ArgumentException("https 또는 file 주소가 필요합니다.", nameof(url));
            var temp = Path.Combine(Path.GetTempPath(), "UnityUtilsVoice-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                using (var request = new UnityWebRequest(uri, UnityWebRequest.kHttpVerbGET))
                {
                    request.downloadHandler = new DownloadHandlerFile(temp) { removeFileOnAbort = true };
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("음성 팩 받기", uri.Host, request.downloadProgress))
                        {
                            request.Abort();
                            throw new OperationCanceledException();
                        }

                        Thread.Sleep(50);
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                        throw new InvalidOperationException("받기 실패: " + request.error);
                }

                EditorUtility.DisplayProgressBar("음성 팩 받기", "확인 중", 1f);
                return Install(temp, expectedZipSha256);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        internal static void Report(Func<string> install)
        {
            try
            {
                var target = install();
                Debug.Log("[UnityUtils.Voice] 팩을 설치했습니다: " + target);
            }
            catch (Exception e)
            {
                // 파일 예외 메시지에는 전체 경로가 들어가므로 직접 만든 메시지만 그대로 보여 줍니다.
                var message = e is VoiceException || e is ArgumentException || e is InvalidOperationException ? e.Message : e.GetType().Name;
                Debug.LogError("[UnityUtils.Voice] 팩 설치 실패: " + message);
                EditorUtility.DisplayDialog("음성 팩", "설치하지 못했습니다.\n" + message, "확인");
            }
        }

        private static string ReadPackName(string zipPath)
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var entry = archive.GetEntry(PackManifest.FileName)
                ?? throw new VoiceException(VoiceErrorCode.ModelMissing, "zip에 manifest.json이 없습니다.");
            using var reader = new StreamReader(entry.Open());
            var name = PackManifest.Parse(reader.ReadToEnd()).Name;
            if (string.IsNullOrEmpty(name) || !PackManifest.IsSafeRelativePath(name) || name.Contains("/"))
                throw new VoiceException(VoiceErrorCode.ModelCorrupt, "팩 이름이 잘못됐습니다.");
            return name;
        }

        // 플랫폼별로 편집기·빌드에 들어갈 라이브러리를 정합니다. 라이선스·매니페스트 파일은 그대로 둡니다.
        private static void ConfigurePlugins(string folder, string platform)
        {
            foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is PluginImporter importer))
                    continue;

                importer.ClearSettings();
                importer.SetCompatibleWithAnyPlatform(false);
                switch (platform)
                {
                    case "osx-arm64":
                        importer.SetCompatibleWithEditor(true);
                        importer.SetEditorData("OS", "OSX");
                        importer.SetEditorData("CPU", "ARM64");
                        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
                        importer.SetPlatformData(BuildTarget.StandaloneOSX, "CPU", "ARM64");
                        break;
                    case "win-x64":
                        importer.SetCompatibleWithEditor(true);
                        importer.SetEditorData("OS", "Windows");
                        importer.SetEditorData("CPU", "x86_64");
                        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
                        importer.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");
                        break;
                    case "android-arm64":
                        importer.SetCompatibleWithEditor(false);
                        importer.SetCompatibleWithPlatform(BuildTarget.Android, true);
                        importer.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
                        break;
                }

                importer.SaveAndReimport();
            }
        }
    }

    /// <summary>팩 주소를 넣고 받는 작은 창입니다.</summary>
    internal sealed class VoicePackDownloadWindow : EditorWindow
    {
        private string _url = "";
        private string _sha256 = "";

        public static void Open()
        {
            var window = GetWindow<VoicePackDownloadWindow>(true, "음성 팩 받기");
            window.minSize = new Vector2(520, 160);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("팩 zip 주소(https)", EditorStyles.boldLabel);
            _url = EditorGUILayout.TextField(_url);
            EditorGUILayout.LabelField("zip SHA-256(배포처가 알린 값, 비우면 건너뜀)");
            _sha256 = EditorGUILayout.TextField(_sha256);
            EditorGUILayout.HelpBox("zip 안 manifest.json의 크기·SHA-256을 모두 확인하고 맞을 때만 설치합니다. 이 확인은 손상만 잡으므로, 받는 곳을 믿으려면 zip SHA-256을 넣으세요.", MessageType.None);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_url)))
            {
                if (GUILayout.Button("받아서 설치"))
                {
                    var url = _url.Trim();
                    var sha = _sha256;
                    VoicePackInstaller.Report(() => VoicePackInstaller.Download(url, sha));
                }
            }
        }
    }
}
