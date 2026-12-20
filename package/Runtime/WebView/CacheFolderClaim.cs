// 웹 엔진 캐시 폴더를 한 웹뷰만 쓰도록 맡아 둡니다(같은 앱을 여러 개 켠 경우 포함).
using System;
using System.Collections.Generic;
using System.IO;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 비어 있는 첫 번째 캐시 폴더를 맡습니다. 첫 번째는 기본 폴더, 그다음은 "-2", "-3"을 붙인 폴더입니다.
    /// 폴더 옆의 ".lock" 파일을 혼자 열어 두어 다른 프로세스에도 알립니다. 프로세스가 비정상 종료돼도 운영체제가 파일을 닫으므로 잠금이 남지 않습니다.
    /// </summary>
    public sealed class CacheFolderClaim : IDisposable
    {
        // 잠금 파일을 만들 수 없는 곳에서도 한 앱 안의 웹뷰끼리는 나눕니다.
        private static readonly HashSet<string> InUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly FileStream _lock;
        private bool _disposed;

        private CacheFolderClaim(string path, int number, FileStream lockFile)
        {
            Path = path;
            Number = number;
            _lock = lockFile;
        }

        /// <summary>맡은 캐시 폴더 경로입니다.</summary>
        public string Path { get; }

        /// <summary>1이면 기본 폴더, 2부터는 번호를 붙인 폴더입니다.</summary>
        public int Number { get; }

        public static CacheFolderClaim Take(string basePath)
        {
            if (string.IsNullOrEmpty(basePath))
                throw new ArgumentException("캐시 폴더 경로가 비어 있습니다.", nameof(basePath));
            lock (InUse)
            {
                for (var number = 1; ; number++)
                {
                    var path = number == 1 ? basePath : basePath + "-" + number;
                    if (InUse.Contains(path) || !TryLock(path + ".lock", out var lockFile))
                        continue;
                    InUse.Add(path);
                    return new CacheFolderClaim(path, number, lockFile);
                }
            }
        }

        // 다른 쪽이 쓰고 있을 때만 false입니다. 쓰기 권한이 없는 등 잠글 수 없는 곳이면 잠금 없이 진행합니다.
        private static bool TryLock(string file, out FileStream lockFile)
        {
            lockFile = null;
            try
            {
                lockFile = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return true;
            }
            catch (IOException)
            {
                // 이미 있는 파일을 열지 못하면 다른 쪽이 쥔 것이고, 파일이 없으면 만들 수 없는 곳입니다.
                return !File.Exists(file);
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            lock (InUse)
                InUse.Remove(Path);
            _lock?.Dispose();
        }
    }
}
