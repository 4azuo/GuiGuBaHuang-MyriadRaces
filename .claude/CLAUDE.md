# GuiGuBaHuang-MyriadRaces

Myriad Races, a mod for Gui Gu Ba Huang (鬼谷八荒), C# (.NET Framework 4.7.2) + MelonLoader/Harmony, built on ModLib and
Dao of Creation. Steam Workshop id 3849553033, mod id (soleID) `tzPClH`: namespace `MOD_tzPClH`, build folder `debug/Mod_tzPClH`.

## Projects

- **3849553033** - Myriad Races mod (this repository)
- **GuiGuBaHuang-ModLib** - submodule (public repo `4azuo/GuiGuBaHuang-ModLib`): ModLib sources `ModLib/`, its Workshop project
  `3385996759/` (SampleConfs, build output: the **ModLib.dll** referenced here, `3385996759/debug/Mod_flQrxq/ModCode/dll/`),
  docs (`docs/guide/`: writing a mod with ModLib) and the tools shared by the mods (scripts, viewers, Translate, unit test
  setup, the autotest runner `ModLib/AutoTest/`). ModLib is built and released in its own repository; a change there is
  committed and pushed in the submodule, then the new submodule commit is committed here (read `GuiGuBaHuang-ModLib/CLAUDE.md` first)
- **GuiGuBaHuang-DaoOfCreation** - submodule (public repo `4azuo/GuiGuBaHuang-DaoOfCreation`, mod Dao of Creation `3844723387`,
  soleID `rLvJjS`), read only here: a **required mod**, reached only through its API `MOD_rLvJjS.Helper.DocApi` by reflection
  (`Helper/DocBridge.cs`, no reference to its assembly). A new member of DocApi is added in that repository first (raise its
  `VERSION`), then `DOC_API_REQUIRED_VERSION` of `Const/ModConst.cs` here. It is also the example of the repository layout
- **GuiGuBaHuang-Taoist** - submodule (public repo `4azuo/GuiGuBaHuang-Taoist`, mod Taoist `3161035078`, soleID `nE7UL2`), read only here:
  the example mod to follow for features, configs, texts, autotest scenarios
- **3849553033/CodeArtifacts/** - third-party DLLs of ModLib (MonoMod, Mono.Cecil, Newtonsoft...: Git LFS) copied into our build
- **SampleConfs** (templates of all game config types): `GuiGuBaHuang-ModLib/3385996759/SampleConfs`

## Structure

- **3849553033/ModProject/ModCode/ModMain/** - C# source (solution `ModMain.sln`): `Mod/` events, `Const/`, `Helper/`,
  `Object/`, `AutoTest/` (`Scenarios/<Group>/<Id>_<Feature>.cs`; the runner and the shortcuts are ModLib's: `AutoTestRunner`,
  `using static ModLib.AutoTest.AutoTestHelper` / `TownTestHelper`; `Mod/AutoTestEvent.cs` is its Myriad Races subclass)
- **3849553033/ModProject/ModConf/** - JSON configs (name as `<feature>_<original>.json`, reference SampleConfs),
  `mod_configs.json` (= `Object/ModStts.cs`), `_EventOrderIndex.json` (order of every event), `*_localText.json` + locale folders
- **3849553033/ModProject/ModImg/** - Assets; **SteamImg/** - Workshop pictures (promo)
- **3849553033/ModProject/ModProject.cache** - the project of the game's mod editor (soleID, Workshop id, version: `"ver"` set by the build)
- **3849553033/debug/Mod_tzPClH/** - Build output (`ModCode/dll/` committed, `ModConf/`, `ModImg/` copied by the build; `ModExportData.cache` written by the mod editor)
- **3849553033/debug-ml-<ver>/** - Build for MelonLoader `<ver>` (0.6+; `melonLoaderVersions` of `scripts/settings.json`): `GuiGuBaHuang-ModLib/scripts/project/build-ml-variant.ps1 -RepoRoot . -MelonVersion <ver>` (VS Code task "Project: Build MelonLoader Variant"), committed, zipped by the release (`MyriadRaces-<ver>-ml-<MelonLoader ver>.zip`)
- **3849553033/tests/** - `scenarios.json` (test scenarios + promo pictures), `scenario-status.json` (latest OK/NG)
- **3849553033/scripts/** - `settings.json` + 3-line wrappers of the shared build/deploy scripts (`GuiGuBaHuang-ModLib/scripts/project/`)
- **scripts/** - `settings.json` (projects, dependencies, `modProject`, `modName`, `modId`), `setup/` (install, clone), `game/export-scenarios-doc.py`, `game/read-bugsplat.ps1` (the error reports of BugSplat, before ModLib 2.4.8 `fc0c4ca`; the reports now go to the `Endpoint` of `ModConf/crash_reports.json`, fpage.site); every other script is shared in `GuiGuBaHuang-ModLib/scripts/`
- **tests/UnitTests/** - Unit tests (no game; shared setup `GuiGuBaHuang-ModLib/tests/UnitTests.props`)

## Guidelines

- Folder-specific rules live in `.claude/rules/` and load automatically for matching files; for a change in ModLib, read `GuiGuBaHuang-ModLib/CLAUDE.md` and its `.claude/rules/` first
- Every event cache id starts with `MR_` (cache ids are shared by all loaded mods: Dao of Creation and Taoist have their own
  `AutoTestEvent`, `UITitleScreenEvent`...) and has an entry in `_EventOrderIndex.json` (checked by the unit tests)
- New C# file: add it to `ModMain.csproj` (`<Compile Include=...>`, the project lists every file)
- Use ModLib helpers and the Dao of Creation / Taoist patterns before creating new ones; check SampleConfs when working with configs
- All user-facing text in `*_localText.json` (ids `-1300000000` and down, one block of 1000 per file, keys prefixed `mr_`: checked by the unit tests)
- No TODO notes in code: write open work in `docs/MyriadRaces/05-Backlog.md`
- Scenario `Create()` must not touch Il2Cpp game types (it also runs in the unit tests): game enums/types only inside steps
- Documentation in English

## Build & Deploy

Always build in Release. Run scripts with `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`.

- Build: `3849553033/scripts/build-project.ps1` (clean + build: `rebuild-project.ps1`)
- Build + deploy to Steam Workshop: `3849553033/scripts/rebuild-and-deploy.ps1`
- Auto-build watcher writes failures to `3849553033/scripts/auto-built-errors.log` (use `/fix-build-errors`)
- ModLib.dll: the build committed in the submodule (`git submodule update --init`; the DLLs are Git LFS files: `git lfs pull`); `MODLIB_REQUIRED_VERSION` of `Const/ModConst.cs` follows the ModLib version the mod needs
- Same scripts are exposed as VS Code tasks in `.vscode/tasks.json`
- Environment check: `GuiGuBaHuang-ModLib/scripts/setup/04-verify-environment.ps1`
- Release: `GuiGuBaHuang-ModLib/scripts/release/create-release-tag.ps1` (tag `MyriadRaces-<MYRIAD_RACES_VERSION>` -> CI
  `.github/workflows/release.yml` zips `debug/Mod_tzPClH`)

## Testing

- Unit tests (no game): `GuiGuBaHuang-ModLib/scripts/run-unittests.ps1` (`tests/UnitTests`)
- Run the game and collect logs: `GuiGuBaHuang-ModLib/scripts/game/run-game.ps1`; read `logs/game-runs/<latest>/summary.json` first
- Autotest (scenarios + evidence): `GuiGuBaHuang-ModLib/scripts/game/run-autotest.ps1 -Deploy` -> evidence in `logs/autotest/<time>/`; OK/NG per
  scenario id in `3849553033/tests/scenario-status.json`. New scenario = a class in `AutoTest/Scenarios/<Group>/` + an entry in `scenarios.json`
- Promo pictures (Steam Workshop): `"promo"` entries of `scenarios.json` (TT-01, the tools TR-01 `AutoTest/Scenarios/Tool/TR01_Promo.cs` and TR-02 `TR02_PromoTitle.cs`, title screen: S&M Configs of Taoist)
  taken by `GuiGuBaHuang-ModLib/scripts/game/run-promo.ps1 -Deploy` into `ModProject/SteamImg/promo-<promoVersion>/`; view:
  `logs/promo-viewer/index.html` (`GuiGuBaHuang-ModLib/promo-viewer/update-data.py --open`)
- Preview images: `marketing/preview/preview.html` rendered by `marketing/preview/render.ps1` (Edge headless, as Dao of Creation and
  Taoist): `ModProject/SteamImg/Preview.png` (1024 square, Workshop) and `ModProject/ModProjectPreview.png` (1092 x 300, the game's mod list)
- Marketing video: `marketing/video-<version>/` (Remotion, the dusk of the preview pictures `src/Dusk.tsx` with the brush and seals of
  Taoist's 6.6.7 video `src/Ink.tsx`): the promo pictures on the beats of the song, whole then closer on the part to look at (`FOCUS`, a few circled: `RINGS`, `src/timeline.ts`), `npm ci` then `npm run render` -> `out/myriad-races-promo.mp4`; YouTube texts in `youtube-description.md`
- Known bugs to check: `docs/Known-Issues.md`

## Documentation

Read the relevant doc before answering questions or making non-trivial changes:

- `docs/README.md` - Map of the documentation
- `docs/MyriadRaces/` - `00-Ideas.md` (races, bloodlines, website, factions), `01-Features.md`, `02-Configs.md`, `03-Test-Scenarios.md`, `05-Backlog.md`
- `GuiGuBaHuang-ModLib/docs/guide/` - how to make a mod with ModLib (`00-Getting-Started` .. `07-Build-Deploy`)
- `GuiGuBaHuang-DaoOfCreation/docs/DaoOfCreation/01-Features.md` - what Dao of Creation does (DocApi: its `ModMain` options row)
