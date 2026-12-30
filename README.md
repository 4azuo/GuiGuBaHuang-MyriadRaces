# Myriad Races (万族 / Vạn Tộc) — a mod for Gui Gu Ba Huang (鬼谷八荒 / Tale of Immortal)

[![Steam Workshop](https://img.shields.io/badge/Steam-Workshop-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033)
[![Discord](https://img.shields.io/badge/Discord-community-5865F2?logo=discord&logoColor=white)](https://discord.gg/42Qw4jH8Ru)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-support-ff5e5b?logo=ko-fi)](https://ko-fi.com/fouru)
[![Patreon](https://img.shields.io/badge/Patreon-support-f96854?logo=patreon)](https://www.patreon.com/Fouru)

> Status: **v1.0.0**, the first release. The features are listed in [docs/MyriadRaces/01-Features.md](docs/MyriadRaces/01-Features.md),
> the ideas in [docs/MyriadRaces/00-Ideas.md](docs/MyriadRaces/00-Ideas.md).

Myriad Races adds **6 races** to the world: Human, Demon Beast, Devil, Spirit, Dragon, Ghost. Every cultivator has one,
shown as a destiny: its strengths and weaknesses, the lifespan its realms give, resistances to the statuses of
[Dao of Creation](https://github.com/4azuo/GuiGuBaHuang-DaoOfCreation), special battle stats with
[Taoist](https://github.com/4azuo/GuiGuBaHuang-Taoist). You choose your race once, after entering the game; the
relations between the races follow what their cultivators think of each other. In the sects the races live together
or apart: closed sects, tension, quarrels and duels (the player is challenged too); a town master's race changes the
prices of its shops. Later, a **community website** will let
players share their Dao of Creation arts.

Myriad Races is **free for everyone**, its source open to read (Fouru Mod License 1.1). Support the work on [Ko-fi](https://ko-fi.com/fouru) or support me on [Patreon](https://www.patreon.com/Fouru) if you like it.

## Requirements

1. [Fouru's ModLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3385996759) (v2.4.21 or newer), at the **TOP of your mod list**.
2. [Dao of Creation](https://steamcommunity.com/sharedfiles/filedetails/?id=3844723387) (v1.2.10 or newer, DocApi 5: the resistances of the races, the design codes of the forged arts on the website).
3. [Taoist](https://steamcommunity.com/sharedfiles/filedetails/?id=3161035078) (v6.6.13 or newer, TaoistApi 10: the special battle stats of the races, the births, the town masters and their prices, the relations of the races, the rebirths in the journal of the website, the profile and the S&M configs of the save, the cohesion of the races and the kills of its storylines).
4. [Myriad Races](https://steamcommunity.com/sharedfiles/filedetails/?id=3849553033).
## Repository

| Folder | What |
|---|---|
| `3849553033/` | the mod (its Steam Workshop id): `ModProject/` (code, configs, images), `debug/Mod_tzPClH/` (build output), `scripts/`, `tests/` (scenarios) |
| `GuiGuBaHuang-ModLib/` | submodule: ModLib (its build `ModLib.dll` used here), docs, the shared scripts, viewers, Translate, test setup |
| `GuiGuBaHuang-DaoOfCreation/` | submodule (read only): Dao of Creation, reached through its API `DocApi` |
| `GuiGuBaHuang-Taoist/` | submodule (read only): Taoist, a required mod reached through its API `TaoistApi`, and the example mod |
| `scripts/` | `settings.json`, `setup/` (install); the scripts themselves are shared in `GuiGuBaHuang-ModLib/scripts/` |
| `tests/UnitTests/` | unit tests (no game) |
| `docs/` | documentation ([docs/README.md](docs/README.md)) |

## Development

Setup on a new machine: [INSTALLATION.md](INSTALLATION.md). Then:

```powershell
git clone https://github.com/4azuo/GuiGuBaHuang-MyriadRaces.git
cd GuiGuBaHuang-MyriadRaces; git submodule update --init   # the 3 direct submodules, not recursive
powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\build-project.ps1        # build (Release)
powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\rebuild-and-deploy.ps1   # build + copy to the game (tests)
powershell -NoProfile -ExecutionPolicy Bypass -File .\GuiGuBaHuang-ModLib\scripts\run-unittests.ps1                   # unit tests
powershell -NoProfile -ExecutionPolicy Bypass -File .\GuiGuBaHuang-ModLib\scripts\game\run-autotest.ps1 -Deploy       # autotest in the game
```

Every script is also a VS Code task (`.vscode/tasks.json`). Start with [GuiGuBaHuang-ModLib/docs/guide/00-Getting-Started.md](GuiGuBaHuang-ModLib/docs/guide/00-Getting-Started.md).

## License

Fouru Mod License 1.1, see [LICENSE](LICENSE) (the same license as every mod of Fouru): read and learn from it, make
your own mod with its ideas and code (with credit); no re-release of Myriad Races as it is or with small changes, no commercial use without a written agreement (versions
released before it stay MIT). The third-party libraries keep their own licenses.
