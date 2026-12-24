# Dot-sourced by package-release.ps1, publish-steam.ps1 and tests\Check-ReleasePrivacy.ps1.

# The git identity of this PC, which must not appear in a released file. One exception: a git user.name that is
# spelled exactly like the public project name. The mods ship under that name and it is part of their settings path.
function Get-GitIdentityTerms([string]$UserName, [string]$UserEmail) {
    if ($UserName -and $UserName -cne 'SchattenwolfMods') { @{ Name = 'git user.name'; Value = $UserName } }
    if ($UserEmail) { @{ Name = 'git user.email'; Value = $UserEmail } }
}

# Everything package-release.ps1 looks for.
function Get-PrivacyNeedles([string]$RepoPath, [string]$UserName, [string]$UserEmail) {
    @{ Name = 'user folder path'; Value = '\Users\' }
    @{ Name = 'repository path'; Value = $RepoPath }
    @{ Name = 'repository path'; Value = $RepoPath.Replace('\', '/') }
    Get-GitIdentityTerms $UserName $UserEmail
}

# Looks for every needle as single-byte text and as UTF-16LE at both byte offsets. The needle itself is never printed.
function Assert-Clean([string]$What, [byte[]]$Bytes, [string]$AllowedPrefix) {
    $latin1 = [Text.Encoding]::GetEncoding(28591)
    $texts = @($latin1.GetString($Bytes), [Text.Encoding]::Unicode.GetString($Bytes))
    if ($Bytes.Length -gt 1) { $texts += [Text.Encoding]::Unicode.GetString($Bytes, 1, $Bytes.Length - 1) }
    if ($AllowedPrefix) { $texts = @($texts | ForEach-Object { $_.Replace($AllowedPrefix, '') }) }
    foreach ($needle in $needles) {
        $variants = @($needle.Value, $latin1.GetString([Text.Encoding]::UTF8.GetBytes($needle.Value)))
        foreach ($text in $texts) {
            foreach ($variant in $variants) {
                if ($text.IndexOf($variant, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    throw "$What contains the $($needle.Name)"
                }
            }
        }
    }
}
