# 공개 전 추적 및 스테이지 파일의 비밀정보 노출을 점검합니다.
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$forbiddenPath = Join-Path $repoRoot 'tools/forbidden.local.txt'
if ($env:UNITY_UTILS_FORBIDDEN) {
    $forbiddenPath = $env:UNITY_UTILS_FORBIDDEN
}

$forbidden = @()
if (Test-Path -LiteralPath $forbiddenPath -PathType Leaf) {
    foreach ($line in [System.IO.File]::ReadAllLines($forbiddenPath, [System.Text.Encoding]::UTF8)) {
        $entry = $line.Trim()
        if ($entry.Length -gt 0 -and -not $entry.StartsWith('#')) {
            $forbidden += $entry
        }
    }
} else {
    Write-Warning '금지어 목록 파일이 없어 금지어 검사를 건너뜁니다.'
}

$rules = @(
    @('JWT', 'eyJ[A-Za-z0-9_-]*\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+'),
    @('PEM 개인키', '-----BEGIN (?:[A-Z0-9]+ )?PRIVATE KEY-----'),
    @('Bearer', '(?i)\bBearer[ \t]+[A-Za-z0-9._~+/-]{20,}={0,2}'),
    @('URL 쿼리', '(?i)https?://[^\s"''<>#]*\?(?:[^\s"''<>#]*&)?(?:secret|token)=[^\s&#"''<>]+')
)

$trackedOutput = @(git -C $repoRoot ls-files -z)
if ($LASTEXITCODE -ne 0) { exit 2 }
$stagedOutput = @(git -C $repoRoot diff --cached --name-only -z)
if ($LASTEXITCODE -ne 0) { exit 2 }
$tracked = @(($trackedOutput -join "`n") -split [char]0 | Where-Object { $_.Length -gt 0 })
$staged = @(($stagedOutput -join "`n") -split [char]0 | Where-Object { $_.Length -gt 0 })

$count = 0
foreach ($relativePath in (($tracked + $staged) | Sort-Object -Unique)) {
    $path = Join-Path $repoRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }

    $bytes = [System.IO.File]::ReadAllBytes($path)
    if ([System.Array]::IndexOf($bytes, [byte]0) -ge 0) { continue }

    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    $lines = [System.Text.RegularExpressions.Regex]::Split($text, '\r\n|\n|\r')
    $checkForbidden = ($relativePath.Replace('\', '/') -ine 'tools/forbidden.local.txt' -and
        $relativePath.Replace('\', '/') -ine 'tools/check-public.ps1')

    for ($lineIndex = 0; $lineIndex -lt $lines.Length; $lineIndex++) {
        foreach ($rule in $rules) {
            if ([System.Text.RegularExpressions.Regex]::IsMatch($lines[$lineIndex], $rule[1])) {
                Write-Output ('{0}:{1} [{2}]' -f $relativePath, ($lineIndex + 1), $rule[0])
                $count++
            }
        }

        if ($checkForbidden) {
            for ($forbiddenIndex = 0; $forbiddenIndex -lt $forbidden.Count; $forbiddenIndex++) {
                if ($lines[$lineIndex].IndexOf($forbidden[$forbiddenIndex], [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    Write-Output ('{0}:{1} [금지어 {2}]' -f $relativePath, ($lineIndex + 1), ($forbiddenIndex + 1))
                    $count++
                }
            }
        }
    }
}

if ($count -eq 0) {
    Write-Output '점검 통과: 0건'
    exit 0
}

Write-Output ('점검 실패: {0}건' -f $count)
exit 1
