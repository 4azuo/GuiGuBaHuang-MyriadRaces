# Myriad Races (万族 / Vạn Tộc) — a mod for Gui Gu Ba Huang (鬼谷八荒 / Tale of Immortal)

[![Steam Workshop](https://img.shields.io/badge/Steam-Workshop-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033)

> Status: **early development** (v0.1.0: the project skeleton). The ideas are in [docs/MyriadRaces/00-Ideas.md](docs/MyriadRaces/00-Ideas.md).

Myriad Races adds **races** to the world. Each race has its own martial arts (made with [Dao of Creation](https://github.com/4azuo/GuiGuBaHuang-DaoOfCreation)) and its own way to grow.
Later, a **community website** will let players share their Dao of Creation arts and see statistics of the factions.

## Requirements

1. [Fouru's ModLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3385996759) (v2.3.12 or newer), at the **TOP of your mod list**.
2. [Dao of Creation](https://steamcommunity.com/sharedfiles/filedetails/?id=3844723387) (the race arts are built on it).
3. [Myriad Races](https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033).

## Repository

| Folder | What |
|---|---|
| `3849553033/` | the mod (its Steam Workshop id): `ModProject/` (code, configs, images), `debug/Mod_tzPClH/` (build output), `scripts/`, `tests/` (scenarios) |
| `GuiGuBaHuang-ModLib/` | submodule: ModLib (its build `ModLib.dll` used here), docs, the shared scripts, viewers, Translate, test setup |
| `GuiGuBaHuang-DaoOfCreation/` | submodule (read only): Dao of Creation, reached through its API `DocApi` |
| `GuiGuBaHuang-Taoist/` | submodule (read only): Taoist, the example mod |
| `scripts/` | `settings.json`, `setup/` (install); the scripts themselves are shared in `GuiGuBaHuang-ModLib/scripts/` |
| `tests/UnitTests/` | unit tests (no game) |
| `docs/` | documentation ([docs/README.md](docs/README.md)) |

## Development

Setup on a new machine: [INSTALLATION.md](INSTALLATION.md). Then:

```powershell
git clone --recurse-submodules https://github.com/4azuo/GuiGuBaHuang-MyriadRaces.git
powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\build-project.ps1        # build (Release)
powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\rebuild-and-deploy.ps1   # build + copy to the game (tests)
powershell -NoProfile -ExecutionPolicy Bypass -File .\GuiGuBaHuang-ModLib\scripts\run-unittests.ps1                   # unit tests
powershell -NoProfile -ExecutionPolicy Bypass -File .\GuiGuBaHuang-ModLib\scripts\game\run-autotest.ps1 -Deploy       # autotest in the game
```

Every script is also a VS Code task (`.vscode/tasks.json`). Start with [GuiGuBaHuang-ModLib/docs/guide/00-Getting-Started.md](GuiGuBaHuang-ModLib/docs/guide/00-Getting-Started.md).

## License

[MIT](LICENSE). GuiGuBaHuang-ModLib, Dao of Creation and the third-party libraries keep their own licenses.
