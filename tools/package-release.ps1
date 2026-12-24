<#
.SYNOPSIS
    Builds the public release and packs it for Nexus Mods and the Steam Workshop.

.DESCRIPTION
    Rebuilds Release x64 with PublicRelease=true into <OutDir>\stage (never into the game folder) and writes
    <OutDir>\AutoTrader-<version>-nexus.zip, <OutDir>\workshop\AutoTraderSpeed\, <OutDir>\workshop\preview.png,
    <OutDir>\store\ (page texts and screenshots) and <OutDir>\workshop\WorkshopCreate.xml. With -ItemId (the id of the
    already published Workshop item) it writes WorkshopUpdate.xml instead, so a second item is never created. The result is verified (no personal paths or names, proof log off,
    expected files only, matching versions); a failed check removes the package.

    OutDir must not exist yet or must hold the marker file of an earlier run. Only the script's own entries in it
    are replaced.

    Needs Bannerlord, MCM and UIExtenderEx installed (AutoTrader\Directory.Build.props), unless
    -UseReferenceAssemblies is set, and the Visual Studio Build Tools (MSBuild).

.PARAMETER UseReferenceAssemblies
    For CI: build against the NuGet reference assemblies instead of an installed game.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-release.ps1
#>
param(
    [string]$OutDir = 'C:\SchattenwolfRelease\AutoTraderSpeed',
    [ValidatePattern('^\d*$')][string]$ItemId = '',
    [string]$ChangeNotes = 'Update.',
    [switch]$AllowDirty,
    [switch]$UseReferenceAssemblies
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$moduleName = 'AutoTraderSpeed'
$markerName = '.autotrader-package'
$dllRelative = 'bin\Win64_Shipping_Client\AutoTrader.dll'
# The Workshop page description is the full store text, so nothing has to be pasted by hand.
$description = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\release\steam-description.txt')).Trim().Replace("`r`n", "`n")
$tags = @('Utility', 'UI', 'Singleplayer', 'Medieval', 'War Sails', 'v1.5.7')

$repo = Split-Path -Parent $PSScriptRoot
$source = Join-Path $repo 'AutoTrader'
$project = Join-Path $source 'src\AutoTrader.csproj'
$previewSource = Join-Path $repo 'docs\release\images\preview.png'

function Invoke-Git([string[]]$Arguments) {
    $output = & git -C $repo @Arguments
    if ($LASTEXITCODE -ne 0) { throw "git $($Arguments[0]) failed with exit code $LASTEXITCODE" }
    $output
}

function Find-MSBuild {
    $known = 'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
    if (Test-Path -LiteralPath $known) { return $known }
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
            Select-Object -First 1
        if ($found) { return $found }
    }
    throw 'MSBuild.exe not found (install the Visual Studio Build Tools)'
}

function Remove-Owned([string]$Path) {
    if (Test-Path -LiteralPath $Path) { Remove-Item -LiteralPath $Path -Recurse -Force }
}

# Everything this script creates inside OutDir, apart from the marker.
function Remove-Package {
    Remove-Owned $stage
    Remove-Owned $workshop
    Remove-Owned $store
    Get-ChildItem -LiteralPath $OutDir -File -Filter "AutoTrader*-nexus.zip" | ForEach-Object { Remove-Owned $_.FullName }
}

function Get-RelativeFiles([string]$Root) {
    @(Get-ChildItem -LiteralPath $Root -Recurse -File -Force | ForEach-Object { $_.FullName.Substring($Root.Length + 1) })
}

function Assert-SameSet([string]$What, [string[]]$Expected, [string[]]$Actual) {
    $difference = @(Compare-Object -ReferenceObject @($Expected | Sort-Object) -DifferenceObject @($Actual | Sort-Object))
    if ($difference.Count -gt 0) {
        $lines = $difference | ForEach-Object { '{0} {1}' -f $(if ($_.SideIndicator -eq '<=') { 'missing' } else { 'unexpected' }), $_.InputObject }
        throw "$What holds the wrong files: $($lines -join '; ')"
    }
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

function Write-WorkshopXml([string]$Path, [string]$ModuleFolder, [string]$Image) {
    $settings = New-Object Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.Encoding = New-Object Text.UTF8Encoding $false
    $writer = [Xml.XmlWriter]::Create($Path, $settings)
    function Write-Value([string]$Name, [string]$Value) {
        $writer.WriteStartElement($Name)
        $writer.WriteAttributeString('Value', $Value)
        $writer.WriteEndElement()
    }
    try {
        $writer.WriteStartElement('Tasks')
        if ($ItemId) {
            $writer.WriteStartElement('GetItem')
            Write-Value 'ItemId' $ItemId
        }
        else {
            $writer.WriteStartElement('CreateItem')
        }
        $writer.WriteEndElement()
        $writer.WriteStartElement('UpdateItem')
        Write-Value 'ModuleFolder' $ModuleFolder
        # An update leaves the page description alone: the full text is edited on the Steam page.
        if ($ItemId) { Write-Value 'ChangeNotes' $ChangeNotes } else { Write-Value 'ItemDescription' $description }
        $writer.WriteStartElement('Tags')
        foreach ($tag in $tags) { Write-Value 'Tag' $tag }
        $writer.WriteEndElement()
        if (-not $ItemId) {
            Write-Value 'Image' $Image
            Write-Value 'Visibility' 'Private'
        }
        $writer.WriteEndElement()
        $writer.WriteEndElement()
    }
    finally {
        $writer.Close()
    }
}

# --- Preconditions -----------------------------------------------------------

$OutDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir).TrimEnd('\')
if ($OutDir -match '[;%]') { throw 'OutDir must not contain ";" or "%" (MSBuild would split or expand the path)' }
$stage = Join-Path $OutDir 'stage'
$workshop = Join-Path $OutDir 'workshop'
$store = Join-Path $OutDir 'store'
if ($OutDir -match 'Mount & Blade II Bannerlord') { throw 'OutDir must not lie inside the game folder' }
$marker = Join-Path $OutDir $markerName

$dirty = @(Invoke-Git @('status', '--porcelain'))
if ($dirty.Count -gt 0 -and -not $AllowDirty) {
    throw "the git tree has $($dirty.Count) uncommitted change(s); commit them or pass -AllowDirty"
}
if (-not (Test-Path -LiteralPath $previewSource)) { throw 'docs\release\images\preview.png is missing (tools\make-preview.ps1)' }
$previewBytes = (Get-Item -LiteralPath $previewSource).Length
if ($previewBytes -ge 1MB) { throw "preview.png is $previewBytes bytes, the Workshop limit is below 1 MB" }
if ((Test-Path -LiteralPath $OutDir) -and -not (Test-Path -LiteralPath $marker -PathType Leaf)) {
    throw "OutDir exists without the marker file $markerName, so this script did not create it: $OutDir"
}

$manifest = [xml](Get-Content -LiteralPath (Join-Path $source 'src\SubModule.xml') -Raw -Encoding UTF8)
$version = $manifest.Module.Version.value
if ($version -notmatch '^v\d+\.\d+\.\d+$') { throw "unexpected module version in SubModule.xml: $version" }
$msbuild = Find-MSBuild

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Set-Content -LiteralPath $marker -Value 'Written by tools/package-release.ps1; the script may replace its output in this folder.' -Encoding Ascii
Remove-Package

$succeeded = $false
try {
    # --- Build ---------------------------------------------------------------

    # Own output folders below stage: nothing stale gets in and the repository's bin/obj stay untouched.
    # BannerlordModulesPath is mandatory: without it the post-build step deploys into the installed game.
    $referenceArguments = @()
    if ($UseReferenceAssemblies) {
        # -restore fetches the packages; its files go below stage like every other build output.
        $referenceArguments = @('-restore', '-p:UseReferenceAssemblies=true', "-p:BaseIntermediateOutputPath=$stage\obj/")
    }
    & $msbuild $project @referenceArguments -nologo -v:quiet -t:Rebuild -p:Configuration=Release -p:Platform=x64 -p:PublicRelease=true "-p:BannerlordModulesPath=$stage" "-p:OutputPath=$stage\bin/" "-p:IntermediateOutputPath=$stage\obj/"
    if ($LASTEXITCODE -ne 0) { throw "MSBuild failed with exit code $LASTEXITCODE" }
    $built = Join-Path $stage $moduleName
    if (-not (Test-Path -LiteralPath (Join-Path $built $dllRelative))) { throw 'the build did not deploy into the stage folder' }

    # --- Package -------------------------------------------------------------

    $dataFiles = @(Invoke-Git @('ls-files', '--', 'AutoTrader/ModuleData', 'AutoTrader/GUI') |
        ForEach-Object { $_.Substring('AutoTrader/'.Length).Replace('/', '\') })
    $expected = @('SubModule.xml', $dllRelative, 'LICENSE.txt') + $dataFiles

    $module = Join-Path $workshop $moduleName
    foreach ($relative in $expected) {
        $from = if ($relative -eq 'LICENSE.txt') { Join-Path $repo $relative } else { Join-Path $built $relative }
        $to = Join-Path $module $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $to) | Out-Null
        Copy-Item -LiteralPath $from -Destination $to
    }
    # A file the build deployed but git does not know would otherwise be dropped silently.
    Assert-SameSet 'the build output' @($expected | Where-Object { $_ -ne 'LICENSE.txt' }) (Get-RelativeFiles $built)

    $preview = Join-Path $workshop 'preview.png'
    Copy-Item -LiteralPath $previewSource -Destination $preview
    $xmlName = if ($ItemId) { 'WorkshopUpdate.xml' } else { 'WorkshopCreate.xml' }
    $xmlPath = Join-Path $workshop $xmlName
    Write-WorkshopXml $xmlPath $module $preview

    New-Item -ItemType Directory -Force -Path $store | Out-Null
    $pages = Join-Path $repo 'docs\release'
    Copy-Item -Path (Join-Path $pages '*.txt'), (Join-Path $pages 'images\screenshot-*.png') -Destination $store

    # Entry names with "/" by hand: the .NET Framework folder zipper writes "\".
    $zipPath = Join-Path $OutDir "AutoTrader-$version-nexus.zip"
    $zip = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($relative in $expected) {
            $entry = "$moduleName/" + $relative.Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $module $relative), $entry) | Out-Null
        }
    }
    finally {
        $zip.Dispose()
    }
    Remove-Owned $stage

    # --- Verify --------------------------------------------------------------

    $needles = @(
        @{ Name = 'user folder path'; Value = '\Users\' },
        @{ Name = 'repository path'; Value = $repo },
        @{ Name = 'repository path'; Value = $repo.Replace('\', '/') })
    # The public project name is also the config folder of the mods, so the DLL holds it on purpose.
    $publicNames = @('SchattenwolfMods')
    foreach ($key in 'user.name', 'user.email') {
        $value = & git -C $repo config $key
        if ($value -and $publicNames -notcontains $value) { $needles += @{ Name = "git $key"; Value = $value } }
    }
    # An unset key makes git exit 1; a CI step running this script must not take that as the script's result.
    $global:LASTEXITCODE = 0

    # (c) only the expected files.
    Assert-SameSet 'the workshop folder' (@($expected | ForEach-Object { "$moduleName\$_" }) + @('preview.png', $xmlName)) (Get-RelativeFiles $workshop)
    $reader = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        Assert-SameSet 'the zip' @($expected | ForEach-Object { "$moduleName/" + $_.Replace('\', '/') }) @($reader.Entries | ForEach-Object { $_.FullName })

        # (a) no personal data, in the files, the zip and its unpacked entries.
        foreach ($entry in $reader.Entries) {
            $buffer = New-Object IO.MemoryStream
            $stream = $entry.Open()
            try { $stream.CopyTo($buffer) } finally { $stream.Dispose() }
            Assert-Clean "zip entry $($entry.FullName)" $buffer.ToArray()
        }
    }
    finally {
        $reader.Dispose()
    }
    Assert-Clean 'the zip file' ([IO.File]::ReadAllBytes($zipPath))
    foreach ($relative in Get-RelativeFiles $workshop) {
        # The XML stays on this PC and has to name the folders inside OutDir; only that prefix is exempt.
        $allowed = if ($relative -eq $xmlName) { [Security.SecurityElement]::Escape($OutDir) } else { '' }
        Assert-Clean $relative ([IO.File]::ReadAllBytes((Join-Path $workshop $relative))) $allowed
    }

    foreach ($relative in Get-RelativeFiles $store) {
        Assert-Clean "store\$relative" ([IO.File]::ReadAllBytes((Join-Path $store $relative)))
    }

    # (b) the public default is compiled in. A separate process keeps the DLL out of this session.
    $dll = Join-Path $module $dllRelative
    $job = Start-Job -ArgumentList $dll -ScriptBlock {
        param($path)
        $assembly = [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($path))
        $assembly.GetType('AutoTrader.Diagnostics.BuildDefaults', $true).GetField('ProofLog').GetRawConstantValue()
    }
    try { $proofLog = Receive-Job -Job $job -Wait -ErrorAction Stop } finally { Remove-Job -Job $job -Force }
    if (-not ($proofLog -is [bool]) -or $proofLog) { throw "BuildDefaults.ProofLog in the DLL is not false: $proofLog" }

    # (d) manifest and DLL carry the same version.
    $informational = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion
    $packedVersion = ([xml](Get-Content -LiteralPath (Join-Path $module 'SubModule.xml') -Raw -Encoding UTF8)).Module.Version.value
    if ($packedVersion -ne ('v' + $informational.Split('+')[0])) {
        throw "version mismatch: SubModule.xml $packedVersion, DLL $informational"
    }
    $succeeded = $true
}
finally {
    # A package that failed a step or a check must not be left for upload.
    if (-not $succeeded) { Remove-Package }
}

Write-Output ''
Write-Output "AutoTrader $version packaged (DLL $informational$(if ($dirty.Count) { ', uncommitted changes' }))"
Write-Output "  zip      : $zipPath ($([int]((Get-Item -LiteralPath $zipPath).Length / 1KB)) KB)"
Write-Output "  workshop : $module ($($expected.Count) files)"
Write-Output "  preview  : $preview ($([int]($previewBytes / 1KB)) KB)"
Write-Output "  store    : $store"
Write-Output "  xml      : $xmlPath"
Write-Output '  checks   : personal data none, proof log default off, file list exact, versions match'
