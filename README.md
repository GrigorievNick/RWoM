**English** | [Русский](./README.ru.md)

# A RimWorld of Magic: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3823345404-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404)

An independent continuation and deep modernization of **A RimWorld of Magic** for **RimWorld 1.7**, maintained by **HUGINN** (`kelnmaari`).

> **Upstream Credit & Lineage**  
> This repository is built upon the original **A RimWorld of Magic** created by **TorannD**.  
> - Original GitHub repository: **https://github.com/TorannD/RWoM** *(archived read-only by TorannD on December 11, 2026 — final release `v2.6.4.4`)*  
> - Original Steam Workshop mod: **https://steamcommunity.com/sharedfiles/filedetails/?id=1201382956**  
>
> Since upstream development ended and **TorannD/RWoM** was archived (with TorannD inviting contributors to bring QoL improvements and integrations to maintained branches), this repository was detached from GitHub's fork network to maintain an independent roadmap, issue tracker, release cycle, and companion ecosystem for RimWorld 1.7. It is **maintained independently with TorannD's blessing and support** — bugs, balance changes, and Aetheric reworks are maintained by **HUGINN**, not by TorannD. All credit for the original mod, core concept, and years of development belongs to TorannD and the original contributors.
>
> Looking for a RimWorld 1.7 port closer to the original design without these reworks?  
> See the alternative fork: **https://steamcommunity.com/sharedfiles/filedetails/?id=3828893021**

---

## Ecosystem & Repositories

| Mod | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(Shared API)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(Optional Adapters)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Addon)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Addon)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Addon)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Addon)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Highlights (Aetheric / 1.7)

- **36+ Classes, Multi-Classing & Remastered Icons** — classic mode and Class Progression 2.0, multi-classing up to 6 classes per pawn, 375 remastered icons with a 1-click classic icon toggle.
- **Unified Grimoire & Built-in Wiki** — spell management, rehearsals, autocast controls, Colony Atlas constellations, Golem Grimoire, and interactive EN/RU Wiki (`Wiki/English`, `Wiki/Russian (Русский)`).
- **1:1 Aether Flow & Pipe Engineering** — planetary leylines, fluid solver reacting to walls/vents/spells, selective pumps (`r=2`), reservoirs (`1500`), crystallizers, Mana Crucible, 3-tier Paracyte Growth Accelerators, and anti-mage gear.
- **Extended Golems & Undead Control** — melee golem parry/counter, peaceful crab hauler role, energy cores, caravan/portal wake behavior, Necromancer undead assignment controls, and Spirit Rebirth.
- **9 Bundled Languages** — English, Russian, Chinese (Simplified), Japanese, Portuguese, Portuguese (Brazilian), Spanish, Turkish, Ukrainian.
- **Modular Architecture** — optional third-party compatibility lives in `RWoM Integrations`, shared interfaces in `RWoM Core`.

---

## Requirements & Load Order (RimWorld 1.7)

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. [JecsLite](https://steamcommunity.com/sharedfiles/filedetails/?id=3312959701) *(do not combine with original JecsTools)*
3. [RWoM Core: Aetheric](https://github.com/kelnmaari/RWOM-Core)
4. **A RimWorld of Magic: Aetheric** *(this repository)*
5. [RWoM Integrations: Aetheric](https://github.com/kelnmaari/RWOM-Integrations) *(optional — load after target mods)*

DLCs are only required for features that specifically use them (e.g., Odyssey for space magic, Biotech for xenotype genes).

---

## Repository Layout

- `RimWorldOfMagic/` — main C# mod source (`TorannMagic.dll`).
- `v1.7/` — active RimWorld 1.7 defs, patches, textures, assemblies, and 9-language localization.
- `Wiki/` — external In-game wiki pages (`English`, `Russian (Русский)`).
- `tests/` — headless regression test suite (`tests/run-regression-tests.ps1`).
- `docs/` — release versioning metadata, changelogs, and technical documentation.
- `TorannMagic.Core/` & `TorannMagic.Integrations/` — independent nested Git repositories mirrored here as ordinary file snapshots (see `docs/releases/repositories.json`).
- `RWOM-Aether-Appliance/`, `RWOM-Aether-Realms/`, `RWOM-Aether-Crystalloid/`, `RWOM-Race-Support/` — companion addons linked as Git submodules (`git submodule update --init`).

---

## Running Regression Tests

```powershell
pwsh -NoProfile -File tests/run-regression-tests.ps1 -ArtifactsDir <external-output-dir>
```

Keep `-ArtifactsDir` outside the repository so builds never overwrite tracked assemblies during testing.

---

## Credits & Acknowledgments

- **Original creator:** [TorannD](https://steamcommunity.com/sharedfiles/filedetails/?id=1201382956) ([TorannD/RWoM](https://github.com/TorannD/RWoM)) — developed with Torann's permission and support.
- **Continuation & Aetheric rework:** HUGINN (`kelnmaari`).
- **JecsLite:** Zaljerem.
- **Community contributors & translators:** Nevelian, GrigorievNick, and contributors across PRs and localizations.
- **Original contributors:** KuanKuan (Chinese), Caferino (Spanish), Felinoel (Wiki), DrMrEd (Elemental art), SihvMan (Scrolls/books), Draegon (Wands), Diannetea (Poppi art), Angry Wizard (UI icons), Trisscar (Gemcutting workbench, Succubus wings), Crustypeanut (Magicyte, class/world icons), Rebelrot/AvP (Staves/wands), ZE (Testing), Bendigeidfran (Sound effects), Kasmex Forever (Armor/weapons/spell VFX), Control Assuming Director (Minions), Kolton (Optimization).

AI tools assist development and select artwork in this continuation.

---

## Bug Reports & Community

- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PRs:** [github.com/kelnmaari/RWoM](https://github.com/kelnmaari/RWoM/issues) (include mod versions, class, progression mode, reproduction steps, and `Player.log`)

---

## License

This repository preserves the original **BSD 3-Clause License** in [`LICENSE`](./LICENSE):

- Original code copyright © 2019 **TorannD**.
- Modifications and new additions copyright © 2026 **HUGINN (`kelnmaari`)** and contributors, distributed under the same **BSD 3-Clause License** unless explicitly noted otherwise.

Per Clause 3 of the BSD 3-Clause License, neither **TorannD**'s name nor the names of upstream contributors may be used to endorse or promote derived products without prior written permission.
