// 캐시 폴더 맡기(CacheFolderClaim)가 다른 앱과 다른 웹뷰가 쓰는 폴더를 피하는지 확인하는 테스트
using System;
using System.IO;
using NUnit.Framework;

namespace UnityUtils.WebView.Tests
{
    public class CacheFolderClaimTests
    {
        private string _dir;
        private string _base;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "unity-utils-claim-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _base = Path.Combine(_dir, "UWBCache");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        [Test]
        public void FirstGetsBaseAndNextGetNumbers()
        {
            using var a = CacheFolderClaim.Take(_base);
            using var b = CacheFolderClaim.Take(_base);
            using var c = CacheFolderClaim.Take(_base);
            Assert.That(new[] { a.Path, b.Path, c.Path }, Is.EqualTo(new[] { _base, _base + "-2", _base + "-3" }));
            Assert.That(new[] { a.Number, b.Number, c.Number }, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void SkipsFolderHeldByAnotherProcess()
        {
            // 다른 앱이 쥔 것과 같은 상태입니다. 이 프로세스의 목록에는 없고 파일만 잠겨 있습니다.
            using (new FileStream(_base + ".lock", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            using (var claim = CacheFolderClaim.Take(_base))
                Assert.That(claim.Path, Is.EqualTo(_base + "-2"));

            using var after = CacheFolderClaim.Take(_base);
            Assert.That(after.Path, Is.EqualTo(_base), "놓은 뒤에는 기본 폴더를 다시 써야 합니다.");
        }

        [Test]
        public void LeftoverLockFileDoesNotBlock()
        {
            File.WriteAllText(_base + ".lock", "");
            using var claim = CacheFolderClaim.Take(_base);
            Assert.That(claim.Path, Is.EqualTo(_base));
        }

        [Test]
        public void DisposeTwiceDoesNotReleaseNextOwner()
        {
            var a = CacheFolderClaim.Take(_base);
            a.Dispose();
            using var b = CacheFolderClaim.Take(_base);
            a.Dispose();
            using var c = CacheFolderClaim.Take(_base);
            Assert.That(b.Path, Is.EqualTo(_base));
            Assert.That(c.Path, Is.EqualTo(_base + "-2"));
        }

        [Test]
        public void WorksWithoutLockWhenFolderCannotHoldFile()
        {
            var missing = Path.Combine(_dir, "none", "UWBCache");
            using var a = CacheFolderClaim.Take(missing);
            using var b = CacheFolderClaim.Take(missing);
            Assert.That(a.Path, Is.EqualTo(missing));
            Assert.That(b.Path, Is.EqualTo(missing + "-2"));
        }
    }
}
