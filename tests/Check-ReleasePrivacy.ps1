<#
.SYNOPSIS
    Proves what the privacy check of the release scripts lets through and what it still blocks.

.DESCRIPTION
    Runs both matchers (Assert-Clean of package-release.ps1, Test-ForbiddenText of publish-steam.ps1) on invented
    names and addresses. Only the public project name, spelled exactly, may pass as a git user.name.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tests\Check-ReleasePrivacy.ps1
    Exit code 0 = every case behaved as expected, 1 = at least one did not.
#>
$ErrorActionPreference = 'Stop'
$tools = Join-Path (Split-Path -Parent $PSScriptRoot) 'tools'
. (Join-Path $tools 'release-privacy.ps1')
. (Join-Path $tools 'forbidden-text.ps1')

$public = 'SchattenwolfMods'
$mail = 'someone@example.org'
$settingsPath = "Documents\Mount and Blade II Bannerlord\Configs\$public\AutoTraderSpeed.json"
$repoPath = 'X:\work\repo'
$sample = Join-Path ([IO.Path]::GetTempPath()) ('release-privacy-' + [Guid]::NewGuid().ToString('N') + '.bin')

# Each case: who git says we are, what the released file holds, whether the check must reject it.
$cases = @(
    @{ Case = 'public project name passes'; User = $public; Text = $settingsPath; Blocked = $false }
    @{ Case = 'e-mail stays blocked'; User = $public; Text = "by $mail"; Blocked = $true }
    @{ Case = 'e-mail holding the public name stays blocked'; User = $public; Mail = "$public@example.org"; Text = "by $public@example.org"; Blocked = $true }
    @{ Case = 'user folder path stays blocked'; User = $public; Text = 'C:\Users\someone\mod'; Blocked = $true }
    @{ Case = 'another user name stays blocked'; User = 'Jane Doe'; Text = 'built by Jane Doe'; Blocked = $true }
    @{ Case = 'public name in other letter case stays blocked'; User = $public.ToLowerInvariant(); Text = $settingsPath; Blocked = $true }
    @{ Case = 'public name with a suffix stays blocked'; User = "$public-dev"; Text = "built by $public-dev"; Blocked = $true }
    @{ Case = 'part of the public name stays blocked'; User = 'Schattenwolf'; Text = $settingsPath; Blocked = $true }
)

$failed = 0
try {
    foreach ($case in $cases) {
        $email = if ($case.Mail) { $case.Mail } else { $mail }
        foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
            $bytes = $encoding.GetBytes($case.Text)
            [IO.File]::WriteAllBytes($sample, $bytes)

            $needles = @(Get-PrivacyNeedles $repoPath $case.User $email)
            $packageBlocked = $false
            try { Assert-Clean 'sample' $bytes } catch { $packageBlocked = $true }

            $terms = @(Get-GitIdentityTerms $case.User $email | ForEach-Object { $_.Value })
            $publishBlocked = $false
            try { Test-ForbiddenText -Files $sample -PrivateTerms $terms } catch { $publishBlocked = $true }

            if ($packageBlocked -ne $case.Blocked -or $publishBlocked -ne $case.Blocked) {
                $failed++
                Write-Output ('FAIL {0} ({1}): package blocked={2}, publish blocked={3}' -f $case.Case, $encoding.WebName, $packageBlocked, $publishBlocked)
            }
        }
    }
}
finally {
    Remove-Item -LiteralPath $sample -Force -ErrorAction SilentlyContinue
}

Write-Output ('{0} cases in two encodings, {1} failure(s)' -f $cases.Count, $failed)
if ($failed -gt 0) { exit 1 }
exit 0
