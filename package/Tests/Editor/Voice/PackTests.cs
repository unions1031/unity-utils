// 팩 매니페스트·확인·설치(zip, 파일별 복사) 시험입니다.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class PackTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "uu-voice-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        // root에 파일을 만들고 그 파일들의 매니페스트를 적습니다.
        private static PackManifest MakePack(string root, params (string Path, string Text)[] files)
        {
            var manifest = new PackManifest { Name = "test", Version = "1" };
            foreach (var (path, text) in files)
            {
                var full = Path.Combine(root, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, text);
                manifest.Files.Add(new PackFile { Path = path, Size = new FileInfo(full).Length, Sha256 = PackVerifier.Sha256Of(full) });
            }

            manifest.Licenses.Add(new PackLicense { Name = "test", License = "MIT", File = files[0].Path });
            File.WriteAllText(Path.Combine(root, PackManifest.FileName), JsonConvert.SerializeObject(manifest));
            return manifest;
        }

        private static VoiceErrorCode CodeOf(TestDelegate action) => Assert.Throws<VoiceException>(action).Code;

        [Test]
        public void ManifestRoundTripsAndHashIsKnown()
        {
            var root = Path.Combine(_dir, "pack");
            MakePack(root, ("a/b.txt", "abc"), ("c.txt", ""));
            var manifest = PackManifest.Load(root);
            Assert.That(manifest.Files.Select(f => f.Path), Is.EqualTo(new[] { "a/b.txt", "c.txt" }));
            Assert.That(manifest.Files[0].Sha256, Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
            Assert.That(manifest.Licenses[0].License, Is.EqualTo("MIT"));
        }

        [TestCase("../x")]
        [TestCase("a/../../x")]
        [TestCase("/etc/x")]
        [TestCase("C:/x")]
        [TestCase("a\\b")]
        [TestCase("a//b")]
        [TestCase("./a")]
        [TestCase("")]
        [TestCase("manifest.json")]
        [TestCase("a/b.")]
        [TestCase("a /b")]
        public void ManifestRejectsUnsafePaths(string path)
        {
            var json = "{\"format\":1,\"name\":\"n\",\"files\":[{\"path\":" + JsonConvert.SerializeObject(path) + ",\"size\":0,\"sha256\":\"" + new string('0', 64) + "\"}]}";
            Assert.That(CodeOf(() => PackManifest.Parse(json)), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
        }

        [Test]
        public void ManifestRejectsBadShapes()
        {
            var good = new string('a', 64);
            Assert.That(CodeOf(() => PackManifest.Parse("{")), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(CodeOf(() => PackManifest.Parse("{\"format\":2,\"files\":[{\"path\":\"a\",\"size\":0,\"sha256\":\"" + good + "\"}]}")), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(CodeOf(() => PackManifest.Parse("{\"format\":1,\"files\":[]}")), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(CodeOf(() => PackManifest.Parse("{\"format\":1,\"files\":[{\"path\":\"a\",\"size\":0,\"sha256\":\"" + good.ToUpperInvariant() + "\"}]}")), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(CodeOf(() => PackManifest.Parse("{\"format\":1,\"files\":[{\"path\":\"a\",\"size\":0,\"sha256\":\"" + good + "\"},{\"path\":\"A\",\"size\":0,\"sha256\":\"" + good + "\"}]}")), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(CodeOf(() => PackManifest.Load(Path.Combine(_dir, "none"))), Is.EqualTo(VoiceErrorCode.ModelMissing));
        }

        [Test]
        public void VerifyFindsMissingSizeAndHashProblems()
        {
            var root = Path.Combine(_dir, "pack");
            var manifest = MakePack(root, ("a.txt", "aaa"), ("b.txt", "bbb"), ("c.txt", "ccc"));
            Assert.That(PackVerifier.Verify(root, manifest, PackCheck.Full), Is.Empty);

            File.WriteAllText(Path.Combine(root, "b.txt"), "bbbb");
            File.WriteAllText(Path.Combine(root, "c.txt"), "xxx");
            Assert.That(PackVerifier.Verify(root, manifest, PackCheck.Size).Select(p => p.ToString()), Is.EqualTo(new[] { "b.txt: SizeMismatch" }));
            Assert.That(PackVerifier.Verify(root, manifest, PackCheck.Full).Select(p => p.ToString()), Is.EqualTo(new[] { "b.txt: SizeMismatch", "c.txt: HashMismatch" }));
            Assert.That(CodeOf(() => PackVerifier.EnsureValid(root, manifest, PackCheck.Full)), Is.EqualTo(VoiceErrorCode.ModelCorrupt));

            File.Delete(Path.Combine(root, "a.txt"));
            var error = Assert.Throws<VoiceException>(() => PackVerifier.EnsureValid(root, manifest, PackCheck.Full));
            Assert.That(error.Code, Is.EqualTo(VoiceErrorCode.ModelMissing));
            Assert.That(error.Message, Does.Not.Contain(_dir), "전체 경로를 메시지에 넣지 않음");
        }

        private string Zip(string source, params (string Entry, string Text)[] extra)
        {
            var zip = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".zip");
            using var stream = File.Create(zip);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var name = file.Substring(source.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
                using var entry = archive.CreateEntry(name).Open();
                var bytes = File.ReadAllBytes(file);
                entry.Write(bytes, 0, bytes.Length);
            }

            foreach (var (name, text) in extra)
            {
                using var entry = archive.CreateEntry(name).Open();
                var bytes = Encoding.UTF8.GetBytes(text);
                entry.Write(bytes, 0, bytes.Length);
            }

            return zip;
        }

        [Test]
        public void InstallZipReplacesDestinationOnlyAfterFullCheck()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("models/a.onnx", "model"), ("LICENSE.txt", "license"));
            var dest = Path.Combine(_dir, "dest");
            Directory.CreateDirectory(dest);
            File.WriteAllText(Path.Combine(dest, "old.txt"), "old");

            var manifest = PackInstaller.InstallZip(Zip(source), dest);
            Assert.That(manifest.Name, Is.EqualTo("test"));
            Assert.That(File.ReadAllText(Path.Combine(dest, "models", "a.onnx")), Is.EqualTo("model"));
            Assert.That(File.Exists(Path.Combine(dest, "old.txt")), Is.False);
            Assert.That(File.Exists(Path.Combine(dest, PackInstaller.MarkerFileName)), Is.True);
            Assert.That(Directory.Exists(dest + ".installing"), Is.False);
            Assert.That(Directory.Exists(dest + ".old"), Is.False);
        }

        [Test]
        public void VerifiedCopyIsRejectedWhenAFileIsRewrittenWithTheSameSize()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("models/a.onnx", "model"));
            var dest = Path.Combine(_dir, "dest");
            var manifest = PackInstaller.InstallZip(Zip(source), dest);
            var hash = PackVerifier.Sha256Of(Path.Combine(dest, PackManifest.FileName));
            Assert.That(PackInstaller.IsVerifiedCopy(dest, manifest, hash), Is.True);

            var file = Path.Combine(dest, "models", "a.onnx");
            File.WriteAllText(file, "MODEL");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
            Assert.That(PackInstaller.IsVerifiedCopy(dest, manifest, hash), Is.False);
        }

        [Test]
        public void InstallZipWithBadFileKeepsDestination()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("a.onnx", "model"));
            File.WriteAllText(Path.Combine(source, "a.onnx"), "MODEL");
            var dest = Path.Combine(_dir, "dest");
            Directory.CreateDirectory(dest);
            File.WriteAllText(Path.Combine(dest, "old.txt"), "old");

            Assert.That(CodeOf(() => PackInstaller.InstallZip(Zip(source), dest)), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(File.ReadAllText(Path.Combine(dest, "old.txt")), Is.EqualTo("old"));
            Assert.That(Directory.Exists(dest + ".installing"), Is.False);
        }

        [Test]
        public void InstallZipRejectsEntriesOutsideThePack()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("a.onnx", "model"));
            var dest = Path.Combine(_dir, "sub", "dest");
            Assert.That(CodeOf(() => PackInstaller.InstallZip(Zip(source, ("../evil.txt", "x")), dest)), Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(File.Exists(Path.Combine(_dir, "sub", "evil.txt")), Is.False);
            Assert.That(Directory.Exists(dest), Is.False);
        }

        [Test]
        public void InstallZipRejectsUnlistedDuplicateAndOversizedEntries()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("a.onnx", "model"));
            var dest = Path.Combine(_dir, "dest");

            Assert.That(CodeOf(() => PackInstaller.InstallZip(Zip(source, ("Editor/X.cs", "class X {}")), dest)), Is.EqualTo(VoiceErrorCode.ModelCorrupt), "목록 밖 항목");
            Assert.That(CodeOf(() => PackInstaller.InstallZip(Zip(source, ("manifest.json", "{}")), dest)), Is.EqualTo(VoiceErrorCode.ModelCorrupt), "같은 이름 항목");

            // 매니페스트 크기보다 큰 항목은 끝까지 풀지 않고 멈춥니다.
            var big = Path.Combine(_dir, "big");
            MakePack(big, ("a.onnx", "model"));
            File.WriteAllText(Path.Combine(big, "a.onnx"), new string('x', 100000));
            Assert.That(CodeOf(() => PackInstaller.InstallZip(Zip(big), dest)), Is.EqualTo(VoiceErrorCode.ModelCorrupt), "큰 항목");
            Assert.That(Directory.Exists(dest), Is.False);
            Assert.That(Directory.Exists(dest + ".installing"), Is.False);
        }

        [Test]
        public void InstallZipIgnoresTrailingSeparatorInDestination()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("a.onnx", "model"));
            var dest = Path.Combine(_dir, "dest");
            PackInstaller.InstallZip(Zip(source), dest + Path.DirectorySeparatorChar);
            Assert.That(File.ReadAllText(Path.Combine(dest, "a.onnx")), Is.EqualTo("model"));
            Assert.That(Directory.Exists(Path.Combine(dest, ".installing")), Is.False);
        }

        [Test]
        public async Task CopyChecksFullyOnceThenOnlyComparesManifest()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("stt/a.onnx", "model-a"), ("tts/b.onnx", "model-b"));
            var dest = Path.Combine(_dir, "persistent", "pack");
            var copied = new List<string>();
            Func<string, string, CancellationToken, Task> copy = (relative, target, ct) =>
            {
                copied.Add(relative);
                File.Copy(Path.Combine(source, relative), target, true);
                return Task.CompletedTask;
            };

            await PackInstaller.CopyAsync(copy, dest);
            Assert.That(copied, Is.EqualTo(new[] { "manifest.json", "stt/a.onnx", "tts/b.onnx" }));
            Assert.That(File.ReadAllText(Path.Combine(dest, "tts", "b.onnx")), Is.EqualTo("model-b"));

            copied.Clear();
            await PackInstaller.CopyAsync(copy, dest);
            Assert.That(copied, Is.EqualTo(new[] { "manifest.json" }), "같은 매니페스트면 다시 복사하지 않음");

            File.WriteAllText(Path.Combine(dest, "stt", "a.onnx"), "short");
            copied.Clear();
            await PackInstaller.CopyAsync(copy, dest);
            Assert.That(copied.Count, Is.EqualTo(3), "크기가 다르면 다시 복사");

            MakePack(source, ("stt/a.onnx", "model-a2"), ("tts/b.onnx", "model-b"));
            copied.Clear();
            await PackInstaller.CopyAsync(copy, dest);
            Assert.That(copied.Count, Is.EqualTo(3), "매니페스트가 바뀌면 다시 복사");
            Assert.That(File.ReadAllText(Path.Combine(dest, "stt", "a.onnx")), Is.EqualTo("model-a2"));
        }

        [Test]
        public async Task CopyFromZipPrefixLikeAndroidApk()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("stt/a.onnx", "model-a"));
            var apk = Path.Combine(_dir, "app.apk");
            using (var stream = File.Create(apk))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var name in new[] { "manifest.json", "stt/a.onnx" })
                {
                    using var entry = archive.CreateEntry("assets/UnityUtilsVoice/pack/" + name).Open();
                    var bytes = File.ReadAllBytes(Path.Combine(source, name));
                    entry.Write(bytes, 0, bytes.Length);
                }
            }

            var dest = Path.Combine(_dir, "persistent");
            await PackInstaller.CopyAsync(PackInstaller.ZipSource(apk, "assets/UnityUtilsVoice/pack/"), dest);
            Assert.That(File.ReadAllText(Path.Combine(dest, "stt", "a.onnx")), Is.EqualTo("model-a"));

            var error = Assert.ThrowsAsync<VoiceException>(() => PackInstaller.CopyAsync(PackInstaller.ZipSource(apk, "assets/none/"), Path.Combine(_dir, "other")));
            Assert.That(error.Code, Is.EqualTo(VoiceErrorCode.ModelMissing));
        }

        [Test]
        public void CopyOfCorruptSourceKeepsPreviousCopy()
        {
            var source = Path.Combine(_dir, "src");
            MakePack(source, ("a.onnx", "model"));
            var dest = Path.Combine(_dir, "dest");
            Func<string, string, CancellationToken, Task> copy = (relative, target, ct) =>
            {
                File.Copy(Path.Combine(source, relative), target, true);
                return Task.CompletedTask;
            };
            PackInstaller.CopyAsync(copy, dest).GetAwaiter().GetResult();

            MakePack(source, ("a.onnx", "model2"));
            File.WriteAllText(Path.Combine(source, "a.onnx"), "MODEL2");
            var error = Assert.ThrowsAsync<VoiceException>(() => PackInstaller.CopyAsync(copy, dest));
            Assert.That(error.Code, Is.EqualTo(VoiceErrorCode.ModelCorrupt));
            Assert.That(File.ReadAllText(Path.Combine(dest, "a.onnx")), Is.EqualTo("model"));
            Assert.That(Directory.Exists(dest + ".installing"), Is.False);
        }
    }
}
