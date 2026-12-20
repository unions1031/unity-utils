// 코드로 붙인 TLab 패널 브라우저가 Android 초기화 때 쓰는 직렬화 필드를 비워 두지 않는지 보는 시험
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UnityUtils.DevTests
{
    public class TlabPanelBrowserTests
    {
        // TLab Browser.InitNativePlugin은 m_downloadOption.directory와 m_intentFilters를 바로 씁니다.
        // 인스펙터 없이 AddComponent로 붙이면 둘 다 null이라 Quest에서 NullReferenceException이 났습니다.
        [Test]
        public void ConfigureFillsFieldsUsedByNativeInit()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .First(a => a.GetName().Name == "UnityUtils.WebView.Tlab")
                .GetType("UnityUtils.WebView.Tlab.TlabPanelBrowser", true);
            var go = new GameObject("tlab-test", typeof(RectTransform), typeof(RawImage));
            try
            {
                var browser = go.AddComponent(type);
                type.GetMethod("Configure", BindingFlags.Instance | BindingFlags.Public)
                    .Invoke(browser, new object[] { go.GetComponent<RawImage>(), new Vector2Int(640, 480) });

                var browserType = type.BaseType.BaseType; // TlabPanelBrowser → TLab WebView → TLab Browser
                Assert.That(browserType.Name, Is.EqualTo("Browser"));
                Assert.That(Field(browserType, "m_downloadOption").GetValue(browser), Is.Not.Null);
                Assert.That(Field(browserType, "m_intentFilters").GetValue(browser), Is.Not.Null);
                Assert.That(Field(browserType, "m_eventCallback").GetValue(browser), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static FieldInfo Field(Type type, string name) =>
            type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(type.Name, name);
    }
}
