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

Releases are made by `.github/workflows/release.yml`. A pull request into `main` and its merge (or any push to
`main`) publish. Pull requests and pushes to `develop` only run the unit tests, build and package (the zip is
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

The Steam Workshop is not part of the workflow: `tools\package-release.ps1 -ItemId <Workshop item id>` writes the
module folder and `WorkshopUpdate.xml` for a manual upload.

## License

By contributing to this project, you agree that your contributions will be licensed under the same license as the project.

---

Thank you for contributing to AutoTrader!