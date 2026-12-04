# Installation (development machine)

## Automatic

```powershell
# a new machine (as Administrator: installs the tools with Chocolatey, clones the repository with its submodules)
powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1          # scripts/setup/install.ps1 downloaded alone
# inside an existing clone: no admin, only the settings and the checks
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup\install.ps1 -SkipDependencies -Yes
```

Steps (each one can be run alone from `scripts/setup/`):

| Step | Script | What |
|---|---|---|
| 1 | `00-install-dependencies.ps1` | .NET Framework 4.7.2 Developer Pack, .NET 9 SDK, Git (+ Git LFS), Python, GitHub CLI, 7-Zip (Administrator) |
| 2 | `01-clone-repository.ps1` | clone + submodule `GuiGuBaHuang-ModLib`, Git LFS DLLs |
| 3 | `02-configure-settings.ps1` | repository / Steam Workshop paths into `scripts/settings.json` and `3849553033/scripts/settings.json` |
| 4 | `04-verify-environment.ps1` | checks tools, submodules, settings, game + MelonLoader, `.csproj` references (read-only) |

## Manual

1. Tools: Visual Studio 2019+ or the .NET SDK, .NET Framework 4.7.2 Developer Pack, Git with **Git LFS** (`git lfs install`),
   Python 3 (auto-build watcher, Translate, viewers).
2. The game with **MelonLoader** started once (it generates `<game>\MelonLoader\Managed`, the game DLLs of the build).
3. Clone with the submodules:
   ```powershell
   git clone --recurse-submodules https://github.com/4azuo/GuiGuBaHuang-MyriadRaces.git
   ```
4. Edit `repositoryPath` / `steamWorkshopPath` in `scripts/settings.json` and `3849553033/scripts/settings.json`
   (or `GuiGuBaHuang-ModLib\scripts\setup\02-configure-settings.ps1`).
5. Build ModLib once (as in the Taoist and Dao of Creation repositories): `GuiGuBaHuang-ModLib\3385996759\scripts\build-project.ps1`.
   It fills `GuiGuBaHuang-ModLib/3385996759/debug/Mod_flQrxq` (`ModConf`, `ModImg`...: git-ignored), the folder a deploy copies
   to the Workshop folder as the dependency of the mod; without it the deployed ModLib has no configs (its dialogues are missing).
   Then `git -C GuiGuBaHuang-ModLib checkout -- 3385996759/debug/Mod_flQrxq/ModCode/dll` (keep the committed DLLs). Again after a
   submodule update.
6. Build: `powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\build-project.ps1`.

## Submodules

| Submodule / folder | Used for |
|---|---|
| `GuiGuBaHuang-ModLib` | ModLib: its build `3385996759/debug/Mod_flQrxq/ModCode/dll/` (`ModLib.dll`, `Newtonsoft.Json.dll`) referenced by the mod, `3385996759/SampleConfs` (config templates, read by the unit tests), docs (`docs/guide/`, `docs/ModConf/`), the shared scripts and tools. ModLib is built here once (step 5) only for its deploy folder |
| `GuiGuBaHuang-DaoOfCreation` | Dao of Creation (read only): the source of its API `DocApi` (checked by the unit tests); the mod in the game comes from the Steam Workshop (`3844723387`) |
| `GuiGuBaHuang-Taoist` | Taoist (read only): the example mod (features, configs, texts, autotest scenarios) |
| `3849553033/CodeArtifacts` | third-party DLLs of ModLib (Git LFS), copied into `debug/Mod_tzPClH` by the build |
| ModLib in the game | from the Steam Workshop (`3385996759`), or deployed with the mod (`"dependencies"` of `scripts/settings.json`: the build of the submodule) |

- Empty submodule folder: `git submodule update --init` (ModLib, Dao of Creation, Taoist)
- DLLs of 130 bytes (Git LFS pointers): `git lfs install`, then `git lfs pull`
- A newer ModLib: `git -C GuiGuBaHuang-ModLib pull origin main` (+ `git -C GuiGuBaHuang-ModLib lfs pull`), rebuild, test, then commit the new submodule commit here
  (and raise `MODLIB_REQUIRED_VERSION` in `Const/ModConst.cs` when the mod needs it). Keep the submodule on the ModLib
  version published on the Workshop: the game loads the `ModLib.dll` of the ModLib mod.

## Game installed in another folder

The `.csproj` files reference the game DLLs at `C:\Program Files (x86)\Steam\steamapps\common\鬼谷八荒\MelonLoader\...`.
Another folder: replace that path in `3849553033/ModProject/ModCode/ModMain/ModMain.csproj` (the unit tests take
`-p:GameFolder=<path>`: `GuiGuBaHuang-ModLib\scripts\run-unittests.ps1 -GameFolder <path>`).

Many "missing type/member" build errors after a game update: the game DLLs of `MelonLoader\Managed` are stale - start the
game once (`GuiGuBaHuang-ModLib\scripts\game\run-game.ps1 -UntilModLoaded -StopGame -Duration 900`).
