## Project Context

- **3849553033** - Myriad Races mod (namespace `MOD_tzPClH`, uses ModLib and Dao of Creation)
- **GuiGuBaHuang-ModLib** (submodule) - ModLib (its build ModLib.dll used here), docs, shared scripts and tools; its own instructions: `GuiGuBaHuang-ModLib/.github/`
- **GuiGuBaHuang-DaoOfCreation** (submodule, read only) - Dao of Creation, a required mod reached through `MOD_rLvJjS.Helper.DocApi` by reflection (`Helper/DocBridge.cs`)
- **GuiGuBaHuang-Taoist** (submodule, read only) - Taoist, the example mod (features, configs, texts, autotest scenarios)
- **3849553033/CodeArtifacts** - third-party DLLs of ModLib copied into the build

## Working Principles

### Structure
- **ModConf/** - JSON configs (name as `*_<original>.json`, reference SampleConfs)
- **ModCode/** - C# source (compiles to `debug/Mod_tzPClH/ModCode/dll/`); every file listed in `ModMain.csproj`
- **SampleConfs/** - Templates for all config types (`GuiGuBaHuang-ModLib/3385996759/SampleConfs`)

### Guidelines
- Read instruction files before modifying matching code
- Event cache ids start with `MR_` and are listed in `_EventOrderIndex.json`
- Use existing Helper utilities (ModLib, Dao of Creation / Taoist patterns) before creating new ones
- Check SampleConfs when working with configs
- Use `*_localText.json` for all user-facing text (keys `mr_...`, ids `-1300000000` and down)

### Workflow
- Use `3849553033/scripts/rebuild-and-deploy.ps1` for build/deploy
- Unit tests: `GuiGuBaHuang-ModLib/scripts/run-unittests.ps1`; autotest in the game: `GuiGuBaHuang-ModLib/scripts/game/run-autotest.ps1`

## Documentation

- **docs/README.md** - map; **GuiGuBaHuang-ModLib/docs/guide/00-Getting-Started.md** - setup and structure
- **docs/MyriadRaces/** - ideas, features, configs, test scenarios, backlog
- **GuiGuBaHuang-ModLib/docs/** - ModLib architecture, event reference, cache, built-in events, UI framework, SampleConfs list

Reference appropriate docs when answering questions.
