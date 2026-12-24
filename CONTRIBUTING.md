# Contributing to AutoTrader

Thank you for your interest in contributing to the AutoTrader mod for Mount & Blade II: Bannerlord! This document will help you get set up and started with development.

## Prerequisites

Before you begin, make sure you have the following installed:

- **Visual Studio 2019 or later** 
- **.NET Framework 4.8 SDK**
- **Mount & Blade II: Bannerlord** 

## Initial Setup

### 1. Clone the Repository

```
git clone https://github.com/SchattenwolfMods/BannerlordAutoTrader.git
```

### 2. Configure Your Environment

To make the project portable, we use a user-specific configuration file to point to your local paths. Currently that is only the Bannerlord installation path.

1. Copy the template file:
   ```
   cd BannerlordAutoTrader/AutoTrader
   copy paths.props.user.template paths.props.user
   ```

1. Update the `BannerlordPath` to point to your Bannerlord installation directory:
   ```xml
   <BannerlordPath>YOUR_PATH_HERE\Mount &amp; Blade II Bannerlord</BannerlordPath>
   ```

   **Common installation paths:**
   - Steam (default): `C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord`
   - Steam (custom library): `D:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord`
   - Epic Games: `C:\Program Files\Epic Games\Mount & Blade II Bannerlord`

**Note:** The `paths.props.user` file is gitignored and will not be committed to the repository. This keeps everyone's local configuration private.


## Build and Deployment

### Building the Mod

- **Debug Build**: Press `F5` or select Debug > Start Debugging
  - This will build the mod and launch Bannerlord with the mod enabled
  - The debugger will be attached for debugging
  
- **Release Build**: Change configuration to Release and build (Ctrl+Shift+B)

- **No local paths in the shipped files**: the PDB ships with the mod, so the csproj maps the build folder with `PathMap`.
  Check a build before release (exit 0 = no `C:\Users\<name>` path in DLL or PDB):
  `powershell -NoProfile -File tests\Check-NoUserPaths.ps1 -Path AutoTrader\src\bin\x64\Release`

- **Names in release files**: the release scripts reject the repository path, user folder paths and the git identity of
  the PC. Only a git user name spelled exactly like the public project name passes. After a change to that check run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Check-ReleasePrivacy.ps1`.

### Automatic Deployment

When you build the project, it will automatically deploy the mod to your Bannerlord installation:

```
[BannerlordPath]\Modules\AutoTraderSpeed\
SubModule.xml
bin\
    Win64_Shipping_Client\
        AutoTrader.dll
        AutoTrader.pdb
ModuleData\
    Languages\
        DE\
            language_data.xml
            std_autotrader_strings_de.xml
```

This matches the exact structure required by Bannerlord.

## Releasing

Releases are made by `.github/workflows/release.yml`. Merging a pull request into `main` (or any push to `main`)
publishes. Pull requests and pushes to `develop` only run the unit tests, build and package (the zip is
attached to the workflow run).

1. Set the new version in both places: `ModVersion` in `AutoTrader/src/AutoTrader.csproj` and
   `<Version value="vX.Y.Z"/>` in `AutoTrader/src/SubModule.xml`.
2. Add a `## [X.Y.Z]` section to `CHANGELOG.md`; it becomes the release notes.
3. Merge into `main`.

The push to `main` uploads the zip to Nexus Mods, archives the file version it replaces and then creates the
GitHub Release `vX.Y.Z`. If the tag `vX.Y.Z` already exists, nothing is published; a version lower than an
existing tag or than the newest version on Nexus Mods fails the run. If Nexus Mods already has this version but
there is no tag (manual upload, or the release step failed), nothing is published either: create the release by
hand with tag `vX.Y.Z`, the CHANGELOG section and the file that is on Nexus Mods (normally the zip artifact of
the run). The workflow needs the repository secret `NEXUSMODS_API_KEY`
([Nexus Mods API key](https://www.nexusmods.com/settings/api-keys)).
What a run really published is listed under "Deployments" on the repository as `NexusMods` and `GitHub Release`.

CI builds without the game, against NuGet reference assemblies. To do the same locally (the folder must not
exist yet, or come from an earlier run of the script):

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package-release.ps1 -UseReferenceAssemblies -OutDir <folder>
```

After a game, MCM or UIExtenderEx update, change the package versions in `AutoTrader/src/AutoTrader.csproj`.

The two `GameDriftTests` read a game DLL. CI skips them; run the unit tests with `BANNERLORD_PATH` set to your
game folder before a release:

```
dotnet test tests/SpeedTradingTests/SpeedTradingTests.csproj
```

### Steam Workshop

The Workshop is updated by hand from your own PC, not by the workflow. The script takes the zip of a GitHub
Release, so the release has to exist (`-ZipPath` checks a local zip, only together with `-DryRun`). It uses
[SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD):

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\publish-steam.ps1 -Account <steam account> -SteamCmd <path to steamcmd.exe>
```

SteamCMD asks for the password and Steam Guard code itself. `-Version X.Y.Z` picks an older release, `-DryRun`
shows what would be uploaded. The Workshop item has to be created once first (`tools/package-release.ps1` writes
`WorkshopCreate.xml` for the official uploader); then put its id into `docs/release/steam-item-id.txt` or pass
`-ItemId`. According to third-party reports SteamCMD does not set the game version tags, so update those on the
Workshop page by hand.

After the upload the script lists it under "Deployments" as `Steam Workshop`. That needs the
[GitHub CLI](https://cli.github.com) with a sign-in for the account `SchattenwolfMods` (`gh auth login`). The
script always uses that account, whichever one is active; without it nothing is written on GitHub and the script
only warns.

## License

By contributing to this project, you agree that your contributions will be licensed under the same license as the project.

---

Thank you for contributing to AutoTrader!