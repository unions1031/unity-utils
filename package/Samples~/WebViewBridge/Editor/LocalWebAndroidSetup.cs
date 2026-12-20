// 샘플: Android 빌드에서 127.0.0.1·localhost 평문 http만 허용하는 네트워크 보안 설정을 넣음(LocalWebSite용)
#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace UnityUtilsSamples.WebViewBridge.Editor
{
    /// <summary>
    /// Android는 평문 http를 막아 웹뷰가 LocalWebSite 주소를 열지 못합니다. 생성된 Gradle 프로젝트에
    /// 루프백만 허용하는 설정 파일을 쓰고 매니페스트에 연결합니다. 앱에 이미 네트워크 보안 설정이 있으면
    /// 건드리지 않고 안내만 남깁니다(그 파일에 아래 domain-config를 넣으세요).
    /// </summary>
    internal sealed class LocalWebAndroidSetup : IPostGenerateGradleAndroidProject
    {
        private const string ConfigName = "unity_utils_local_web";
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";

        private const string Config = @"<?xml version=""1.0"" encoding=""utf-8""?>
<network-security-config>
    <domain-config cleartextTrafficPermitted=""true"">
        <domain includeSubdomains=""false"">127.0.0.1</domain>
        <domain includeSubdomains=""false"">localhost</domain>
    </domain-config>
</network-security-config>
";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(manifestPath);
            var application = doc.SelectSingleNode("/manifest/application") as XmlElement;
            if (application == null)
            {
                Debug.LogWarning("[UnityUtils 샘플] AndroidManifest에 application이 없어 로컬 웹 설정을 넣지 못했습니다.");
                return;
            }

            var current = application.GetAttribute("networkSecurityConfig", AndroidNs);
            if (!string.IsNullOrEmpty(current) && current != "@xml/" + ConfigName)
            {
                Debug.LogWarning("[UnityUtils 샘플] 앱에 이미 네트워크 보안 설정(" + current + ")이 있습니다. " +
                                 "LocalWebSite를 쓰려면 그 파일에 127.0.0.1·localhost 평문 허용 domain-config를 넣으세요.");
                return;
            }

            var xmlDir = Path.Combine(path, "src", "main", "res", "xml");
            Directory.CreateDirectory(xmlDir);
            File.WriteAllText(Path.Combine(xmlDir, ConfigName + ".xml"), Config);
            application.SetAttribute("networkSecurityConfig", AndroidNs, "@xml/" + ConfigName);
            doc.Save(manifestPath);
        }
    }
}
#endif
