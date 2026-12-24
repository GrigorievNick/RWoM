**English** | [Русский](./README.ru.md)

# RWoM Core: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3833946439-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439)

Shared, vendor-neutral **Ability Framework & integration API** for **A RimWorld of Magic: Aetheric** and third-party add-ons on **RimWorld 1.7**.

---

## Ecosystem & Repositories

| Mod | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(This repo)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(Optional Adapters)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Addon)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Addon)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Addon)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Addon)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Included Features

- **Stable Spell Identifiers & Lookup (`AbilityCore`, `SpellIdentityExtension`)** — identify abilities independently of localized display names or `defName` renames.
- **Unified Pawn Resource Access (`TMResource`)** — read, spend, and restore mana, stamina, spirit, hediff energies (`Chi`, `Blood`, `Psionic`, `Hate`, `Light`, `Herbs`), and custom add-on resource providers.
- **Read-Only Spell Knowledge (`PawnSpellKnowledge`)** — query learned abilities, ranks, upgrades, and saved autocast settings supplied by the main mod.
- **Read-Only Class Information (`PawnDisciplines`)** — inspect new progression paths, classic/Kure classes, hybrids, and progression stages.
- **Cast Eligibility Queries (`AbilityCasting`)** — check manual and AI cast eligibility respecting RWoM restrictions without spending resources or starting casts.
- **External Cast Ownership (`CastOwnership`)** — allow automatic casting to yield to another add-on (e.g., Ability AI / VPE) without Core depending on it.
- **Lifecycle Event Bus (`RWoMEvents`)** — exception-isolated events for `SpellCast`, `ClassChanged`, `AtlasNodeChanged`, and `AetherSilenceDetonated`.
- **Aether Pipe Consumer Contract (`IAetherPipeConsumer`)** — build add-on structures connected to `AetherPipeNetwork` (Pure Mana `-1` and impurities `0..3`) depending on Core only.
- **Colony Atlas Satellite Cluster API (`AtlasClusterBuilder`, `AtlasClusterRegistry`)** — register external sub-constellations on the Atlas rim and query node/custom bonus state.
- **Developer Docs & Examples** — start with [`Docs/README.md`](./Docs/README.md), [`Docs/API.md`](./Docs/API.md), `Docs/Examples`, and `Docs/AGENTS.md`.

### What Core Does Not Do
Core does not grant classes, abilities, or mana by itself, and does not provide class-enrollment, spell-learning, or cast-execution APIs. It stays free of third-party assembly references.

---

## Requirements & Load Order

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. **RWoM Core: Aetheric** *(this repository)*
3. [A RimWorld of Magic: Aetheric](https://github.com/kelnmaari/RWoM)
4. Optional adapters & add-ons

Install only one copy and restart the game after changing assemblies or load order.

---

## Build

```powershell
dotnet build Source/TorannMagic.Core.csproj -c Release
```

---

## Community & License

- **Author:** HUGINN (`kelnmaari`)
- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PRs:** [github.com/kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core/issues)
- **License:** **BSD 3-Clause** — see [`LICENSE`](./LICENSE) (Copyright © 2026 HUGINN).
