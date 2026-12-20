// 모델 팩·런타임 팩의 매니페스트(파일, 크기, SHA-256, 라이선스)입니다.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace UnityUtils.Voice
{
    /// <summary>팩 루트의 manifest.json 내용입니다. 모델 팩과 네이티브 런타임 팩이 같은 형식을 씁니다.</summary>
    public sealed class PackManifest
    {
        /// <summary>팩 루트에 두는 매니페스트 파일 이름입니다.</summary>
        public const string FileName = "manifest.json";

        /// <summary>형식 번호입니다. 지금은 1입니다.</summary>
        [JsonProperty("format")] public int Format { get; set; } = 1;

        /// <summary>팩 이름입니다.</summary>
        [JsonProperty("name")] public string Name { get; set; }

        /// <summary>팩 버전입니다.</summary>
        [JsonProperty("version")] public string Version { get; set; }

        /// <summary>팩에 든 파일입니다.</summary>
        [JsonProperty("files")] public List<PackFile> Files { get; set; } = new List<PackFile>();

        /// <summary>팩에 든 것들의 라이선스입니다.</summary>
        [JsonProperty("licenses")] public List<PackLicense> Licenses { get; set; } = new List<PackLicense>();

        /// <summary>JSON을 읽고 형식과 경로를 확인합니다. 잘못되면 ModelCorrupt 예외를 냅니다.</summary>
        public static PackManifest Parse(string json)
        {
            PackManifest manifest;
            try
            {
                manifest = JsonConvert.DeserializeObject<PackManifest>(json);
            }
            catch (JsonException e)
            {
                throw new VoiceException(VoiceErrorCode.ModelCorrupt, "매니페스트를 읽지 못했습니다.", e);
            }

            if (manifest == null || manifest.Format != 1 || manifest.Files == null || manifest.Files.Count == 0)
                throw new VoiceException(VoiceErrorCode.ModelCorrupt, "매니페스트 형식이 맞지 않습니다.");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in manifest.Files)
            {
                if (file == null || !IsSafeRelativePath(file.Path) || file.Size < 0 || !IsSha256(file.Sha256) || !seen.Add(file.Path)
                    || string.Equals(file.Path, FileName, StringComparison.OrdinalIgnoreCase))
                    throw new VoiceException(VoiceErrorCode.ModelCorrupt, "매니페스트 파일 항목이 잘못됐습니다.");
            }

            return manifest;
        }

        /// <summary>팩 루트의 manifest.json을 읽습니다. 없으면 ModelMissing 예외를 냅니다.</summary>
        public static PackManifest Load(string root)
        {
            var path = Path.Combine(root ?? string.Empty, FileName);
            if (string.IsNullOrEmpty(root) || !File.Exists(path))
                throw new VoiceException(VoiceErrorCode.ModelMissing, "팩 매니페스트가 없습니다.");
            return Parse(File.ReadAllText(path));
        }

        /// <summary>팩 안 상대 경로가 안전한지 봅니다. '/' 구분, '..'·빈 마디·절대 경로·'\'·':'·끝이 점이나 공백인 마디 없음.</summary>
        public static bool IsSafeRelativePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.IndexOf('\\') >= 0 || path.IndexOf(':') >= 0 || path.IndexOf('\0') >= 0)
                return false;
            foreach (var part in path.Split('/'))
            {
                // 끝이 점·공백인 마디는 Windows에서 다른 이름과 같은 파일이 되므로 막습니다.
                if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private static bool IsSha256(string value)
        {
            if (value == null || value.Length != 64)
                return false;
            foreach (var c in value)
            {
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f'))
                    return false;
            }

            return true;
        }
    }

    /// <summary>팩 안 파일 하나입니다.</summary>
    public sealed class PackFile
    {
        /// <summary>팩 루트 기준 상대 경로('/' 구분)입니다.</summary>
        [JsonProperty("path")] public string Path { get; set; }

        /// <summary>바이트 크기입니다.</summary>
        [JsonProperty("size")] public long Size { get; set; }

        /// <summary>소문자 16진 SHA-256입니다.</summary>
        [JsonProperty("sha256")] public string Sha256 { get; set; }
    }

    /// <summary>팩에 든 것의 라이선스 고지입니다.</summary>
    public sealed class PackLicense
    {
        /// <summary>대상 이름입니다.</summary>
        [JsonProperty("name")] public string Name { get; set; }

        /// <summary>라이선스 식별자(예: Apache-2.0)입니다.</summary>
        [JsonProperty("license")] public string License { get; set; }

        /// <summary>팩 안 라이선스 원문 파일 경로입니다.</summary>
        [JsonProperty("file")] public string File { get; set; }

        /// <summary>원 출처 주소입니다.</summary>
        [JsonProperty("source")] public string Source { get; set; }

        /// <summary>사용자에게 전할 추가 고지입니다.</summary>
        [JsonProperty("notice")] public string Notice { get; set; }
    }
}
