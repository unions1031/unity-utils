// 팩 파일이 매니페스트의 크기·SHA-256과 같은지 확인합니다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace UnityUtils.Voice
{
    /// <summary>확인 강도입니다.</summary>
    public enum PackCheck
    {
        /// <summary>있는지와 크기만 봅니다.</summary>
        Size,

        /// <summary>크기와 SHA-256을 모두 봅니다.</summary>
        Full,
    }

    /// <summary>확인에서 찾은 문제 종류입니다.</summary>
    public enum PackProblemKind
    {
        /// <summary>파일이 없습니다.</summary>
        Missing,

        /// <summary>크기가 다릅니다.</summary>
        SizeMismatch,

        /// <summary>SHA-256이 다릅니다.</summary>
        HashMismatch,
    }

    /// <summary>파일 하나의 문제입니다.</summary>
    public readonly struct PackProblem
    {
        /// <summary>문제를 만듭니다.</summary>
        public PackProblem(string path, PackProblemKind kind)
        {
            Path = path;
            Kind = kind;
        }

        /// <summary>팩 안 상대 경로입니다.</summary>
        public string Path { get; }

        /// <summary>문제 종류입니다.</summary>
        public PackProblemKind Kind { get; }

        /// <inheritdoc />
        public override string ToString() => Path + ": " + Kind;
    }

    /// <summary>팩 확인입니다.</summary>
    public static class PackVerifier
    {
        /// <summary>매니페스트의 모든 파일을 확인하고 문제 목록을 돌려줍니다(없으면 빈 목록).</summary>
        public static IReadOnlyList<PackProblem> Verify(string root, PackManifest manifest, PackCheck check, CancellationToken cancellationToken = default)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));

            var problems = new List<PackProblem>();
            foreach (var file in manifest.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = Path.Combine(root, file.Path);
                var info = new FileInfo(path);
                if (!info.Exists)
                    problems.Add(new PackProblem(file.Path, PackProblemKind.Missing));
                else if (info.Length != file.Size)
                    problems.Add(new PackProblem(file.Path, PackProblemKind.SizeMismatch));
                else if (check == PackCheck.Full && !string.Equals(Sha256Of(path, cancellationToken), file.Sha256, StringComparison.Ordinal))
                    problems.Add(new PackProblem(file.Path, PackProblemKind.HashMismatch));
            }

            return problems;
        }

        /// <summary>문제가 있으면 VoiceException을 냅니다. 없는 파일이 있으면 ModelMissing, 아니면 ModelCorrupt입니다.</summary>
        public static void EnsureValid(string root, PackManifest manifest, PackCheck check, CancellationToken cancellationToken = default)
        {
            var problems = Verify(root, manifest, check, cancellationToken);
            if (problems.Count == 0)
                return;

            var missing = false;
            var names = new StringBuilder();
            foreach (var problem in problems)
            {
                missing |= problem.Kind == PackProblemKind.Missing;
                if (names.Length > 0) names.Append(", ");
                names.Append(problem);
            }

            throw new VoiceException(missing ? VoiceErrorCode.ModelMissing : VoiceErrorCode.ModelCorrupt,
                "팩 '" + manifest.Name + "' 확인 실패: " + names);
        }

        /// <summary>파일의 소문자 16진 SHA-256을 구합니다.</summary>
        public static string Sha256Of(string path, CancellationToken cancellationToken = default)
        {
            using var stream = File.OpenRead(path);
            return Sha256Of(stream, cancellationToken);
        }

        /// <summary>스트림 끝까지의 소문자 16진 SHA-256을 구합니다.</summary>
        public static string Sha256Of(Stream stream, CancellationToken cancellationToken = default)
        {
            using var sha = SHA256.Create();
            var buffer = new byte[1 << 20];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                sha.TransformBlock(buffer, 0, read, null, 0);
            }

            sha.TransformFinalBlock(buffer, 0, 0);
            return ToHex(sha.Hash);
        }

        internal static string ToHex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
                text.Append(b.ToString("x2"));
            return text.ToString();
        }
    }
}
