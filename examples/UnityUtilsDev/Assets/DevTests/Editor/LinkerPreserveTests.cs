// 시작 시 자기 등록하는 UnityUtils 어셈블리가 IL2CPP 코드 줄이기에서 지워지지 않게 표시됐는지 보는 시험
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Scripting;

namespace UnityUtils.DevTests
{
    public class LinkerPreserveTests
    {
        // 장면이 참조하지 않고 RuntimeInitializeOnLoadMethod로만 등록하는 어셈블리는
        // AlwaysLinkAssembly가 없으면 Android(IL2CPP) 빌드에서 클래스째 사라집니다.
        [Test]
        public void SelfRegisteringAssembliesAreAlwaysLinked()
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.StartsWith("UnityUtils.", StringComparison.Ordinal))
                .Where(a => !a.GetName().Name.Contains(".Tests") && !a.GetName().Name.Contains(".DevTests"))
                .ToList();
            var registering = assemblies.Where(HasRuntimeInitialize).ToList();

            Assert.That(registering.Select(a => a.GetName().Name),
                Is.SupersetOf(new[] { "UnityUtils.WebView.Tlab", "UnityUtils.WebView.Uwb", "UnityUtils.WebView.Xri" }));
            var missing = registering
                .Where(a => a.GetCustomAttribute<AlwaysLinkAssemblyAttribute>() == null)
                .Select(a => a.GetName().Name);
            Assert.That(missing, Is.Empty);
        }

        private static bool HasRuntimeInitialize(Assembly assembly) =>
            assembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Any(m => m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>() != null);
    }
}
