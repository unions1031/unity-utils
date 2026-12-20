// 팩을 임시 폴더에 받아 전체 확인한 뒤에만 제자리로 옮깁니다(zip 풀기, 파일별 복사).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UnityUtils.Voice
{
    /// <summary>
    /// 팩 설치입니다. 대상 폴더 옆 임시 폴더(대상 + ".installing")에 먼저 풀거나 복사하고,
    /// 매니페스트대로 크기·SHA-256을 모두 확인한 뒤에만 대상 폴더를 바꿉니다. 실패하면 대상 폴더는 그대로입니다.
    /// </summary>
    public static class PackInstaller
    {
        /// <summary>전체 확인을 마친 매니페스트의 SHA-256을 적어 두는 표식 파일 이름입니다.</summary>
        public const string MarkerFileName = ".verified";

        // 같은 대상에 두 설치가 겹쳐 한 임시 폴더를 함께 쓰지 않게 설치를 하나씩만 합니다(드문 일이라 전역 하나로 충분).
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private const int MaxManifestBytes = 1 << 20;

        /// <summary>
        /// zip 팩을 풀어 확인한 뒤 <paramref name="destination"/>에 둡니다. manifest.json을 먼저 읽고 목록에 있는 파일만
        /// 그 크기까지 풉니다. 목록 밖 항목, 같은 이름 항목, 크기를 넘는 항목이 있으면 ModelCorrupt입니다.
        /// </summary>
        public static PackManifest InstallZip(string zipPath, string destination, CancellationToken cancellationToken = default)
        {
            if (zipPath == null) throw new ArgumentNullException(nameof(zipPath));
            var target = NormalizeTarget(destination);
            Gate.Wait(cancellationToken);
            string staging = null;
            try
            {
                staging = BeginStaging(target);
                PackManifest manifest;
                using (var stream = File.OpenRead(zipPath))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    ZipArchiveEntry manifestEntry = null;
                    foreach (var entry in archive.Entries)
                    {
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                            continue;
                        if (!PackManifest.IsSafeRelativePath(entry.FullName))
                            throw new VoiceException(VoiceErrorCode.ModelCorrupt, "팩 안에 허용하지 않는 경로가 있습니다.");
                        if (!names.Add(entry.FullName))
                            throw new VoiceException(VoiceErrorCode.ModelCorrupt, "팩 안에 같은 이름의 항목이 있습니다.");
                        if (string.Equals(entry.FullName, PackManifest.FileName, StringComparison.OrdinalIgnoreCase))
                            manifestEntry = entry;
                    }

                    if (manifestEntry == null)
                        throw new VoiceException(VoiceErrorCode.ModelMissing, "팩 매니페스트가 없습니다.");
                    var manifestPath = Path.Combine(staging, PackManifest.FileName);
                    Extract(manifestEntry, manifestPath, MaxManifestBytes, cancellationToken);
                    manifest = PackManifest.Parse(File.ReadAllText(manifestPath));

                    var listed = manifest.Files.ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
                    foreach (var entry in archive.Entries)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry == manifestEntry)
                            continue;
                        if (!listed.TryGetValue(entry.FullName, out var file))
                            throw new VoiceException(VoiceErrorCode.ModelCorrupt, "매니페스트에 없는 파일이 팩에 있습니다: " + entry.FullName);
                        var path = Path.Combine(staging, file.Path);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        Extract(entry, path, file.Size, cancellationToken);
                    }
                }

                PackVerifier.EnsureValid(staging, manifest, PackCheck.Full, cancellationToken);
                WriteMarker(staging);
                Replace(staging, target);
                return manifest;
            }
            catch
            {
                if (staging != null)
                    DeleteDirectory(staging);
                throw;
            }
            finally
            {
                Gate.Release();
            }
        }

        // 항목을 최대 limit 바이트까지 풉니다. 넘으면(압축 폭탄, 매니페스트와 다른 크기) 멈춥니다.
        private static void Extract(ZipArchiveEntry entry, string path, long limit, CancellationToken cancellationToken)
        {
            using var input = entry.Open();
            using var output = File.Create(path);
            var buffer = new byte[1 << 20];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                total += read;
                if (total > limit)
                    throw new VoiceException(VoiceErrorCode.ModelCorrupt, "팩 항목이 매니페스트 크기보다 큽니다: " + entry.FullName);
                output.Write(buffer, 0, read);
            }
        }

        /// <summary>
        /// 다른 곳(예: Android StreamingAssets)의 팩을 파일별로 복사해 확인한 뒤 <paramref name="destination"/>에 둡니다.
        /// 대상에 같은 매니페스트로 전체 확인을 마친 표식이 있으면 매니페스트만 받아 비교하고 크기만 확인합니다.
        /// <paramref name="copyFile"/>은 (팩 안 상대 경로, 저장할 파일 경로, 취소)를 받아 복사합니다.
        /// </summary>
        public static async Task<PackManifest> CopyAsync(Func<string, string, CancellationToken, Task> copyFile, string destination, CancellationToken cancellationToken = default)
        {
            if (copyFile == null) throw new ArgumentNullException(nameof(copyFile));
            var target = NormalizeTarget(destination);
            await Gate.WaitAsync(cancellationToken);
            string staging = null;
            try
            {
                staging = BeginStaging(target);
                var stagedManifest = Path.Combine(staging, PackManifest.FileName);
                await copyFile(PackManifest.FileName, stagedManifest, cancellationToken);
                var manifest = PackManifest.Parse(File.ReadAllText(stagedManifest));
                var hash = PackVerifier.Sha256Of(stagedManifest, cancellationToken);
                if (IsVerifiedCopy(target, manifest, hash))
                {
                    DeleteDirectory(staging);
                    return manifest;
                }

                foreach (var file in manifest.Files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var path = Path.Combine(staging, file.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    await copyFile(file.Path, path, cancellationToken);
                }

                PackVerifier.EnsureValid(staging, manifest, PackCheck.Full, cancellationToken);
                WriteMarker(staging);
                Replace(staging, target);
                return manifest;
            }
            catch
            {
                if (staging != null)
                    DeleteDirectory(staging);
                throw;
            }
            finally
            {
                Gate.Release();
            }
        }

        /// <summary>
        /// zip(예: Android APK) 안 <paramref name="prefix"/> 아래 파일을 꺼내는 복사 함수를 만듭니다. <see cref="CopyAsync"/>에 넘깁니다.
        /// 항목이 없으면 ModelMissing 예외를 냅니다.
        /// </summary>
        public static Func<string, string, CancellationToken, Task> ZipSource(string zipPath, string prefix)
        {
            if (zipPath == null) throw new ArgumentNullException(nameof(zipPath));
            prefix ??= string.Empty;
            return (relative, target, cancellationToken) =>
            {
                using (var stream = File.OpenRead(zipPath))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    var entry = archive.GetEntry(prefix + relative)
                        ?? throw new VoiceException(VoiceErrorCode.ModelMissing, "앱 안에 팩 파일이 없습니다: " + relative);
                    using var input = entry.Open();
                    using var output = File.Create(target);
                    var buffer = new byte[1 << 20];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, read);
                    }
                }

                return Task.CompletedTask;
            };
        }

        /// <summary>폴더의 팩이 표식대로 전체 확인을 마친 것이고 지금 크기도 맞으면 참입니다.</summary>
        public static bool IsVerifiedCopy(string root, PackManifest manifest, string manifestSha256)
        {
            var marker = Path.Combine(root, MarkerFileName);
            var manifestPath = Path.Combine(root, PackManifest.FileName);
            if (!File.Exists(marker) || !File.Exists(manifestPath))
                return false;
            var recorded = File.ReadAllText(marker, Encoding.UTF8).Trim();
            // 표식에는 매니페스트 해시와 확인 당시 파일들의 수정 시각이 들어 있습니다. 크기는 같고 내용만 바뀐 파일도 수정 시각으로 잡습니다.
            return PackVerifier.Sha256Of(manifestPath) == manifestSha256
                && PackVerifier.Verify(root, manifest, PackCheck.Size).Count == 0
                && recorded == (manifestSha256 + "\n" + WriteTimes(root, manifest)).Trim();
        }

        private static void WriteMarker(string root)
        {
            var hash = PackVerifier.Sha256Of(Path.Combine(root, PackManifest.FileName));
            var manifest = PackManifest.Load(root);
            File.WriteAllText(Path.Combine(root, MarkerFileName), hash + "\n" + WriteTimes(root, manifest), new UTF8Encoding(false));
        }

        // 폴더를 옮겨도(이름 바꾸기) 파일의 수정 시각은 그대로입니다.
        private static string WriteTimes(string root, PackManifest manifest)
        {
            var text = new StringBuilder();
            foreach (var file in manifest.Files)
                text.Append(File.GetLastWriteTimeUtc(Path.Combine(root, file.Path)).Ticks).Append(';');
            return text.ToString();
        }

        // 끝 구분자를 떼어 임시 폴더가 대상 안에 생기지 않게 합니다.
        private static string NormalizeTarget(string destination)
        {
            var target = Path.GetFullPath(destination ?? throw new ArgumentNullException(nameof(destination)))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (target.Length == 0 || Path.GetPathRoot(target) == target)
                throw new ArgumentException("팩을 둘 폴더가 필요합니다.", nameof(destination));
            return target;
        }

        private static string BeginStaging(string target)
        {
            var staging = target + ".installing";
            DeleteDirectory(staging);
            Directory.CreateDirectory(staging);
            return staging;
        }

        private static void Replace(string staging, string target)
        {
            var old = target + ".old";
            DeleteDirectory(old);
            if (Directory.Exists(target))
                Directory.Move(target, old);
            Directory.Move(staging, target);
            DeleteDirectory(old);
        }

        private static void DeleteDirectory(string path)
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
    }
}
