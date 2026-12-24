[English](./README.md) | **Русский**

# RWoM Core: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3833946439-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439)

Общий, независимый от сторонних модов **фреймворк способностей и API интеграций** для **A RimWorld of Magic: Aetheric** и аддонов на **RimWorld 1.7**.

---

## Экосистема и репозитории

| Мод | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(Этот репозиторий)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(Опциональные адаптеры)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Аддон)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Аддон)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Аддон)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Аддон)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Что входит в Core

- **Стабильные идентификаторы заклинаний и поиск Def (`AbilityCore`, `SpellIdentityExtension`)** — работа со способностями независимо от локализации и переименований `defName`.
- **Единый доступ к ресурсам пешек (`TMResource`)** — чтение, расход и восстановление маны, выносливости, духа, hediff-энергий (`Chi`, `Blood`, `Psionic`, `Hate`, `Light`, `Herbs`) и кастомных провайдеров.
- **Read-only знания о заклинаниях (`PawnSpellKnowledge`)** — изученные способности, ранги, улучшения и настройки автокаста из основного мода.
- **Read-only информация о классах (`PawnDisciplines`)** — новые ветки прогрессии, классические/Kure классы, гибриды и этапы.
- **Проверки доступности каста (`AbilityCasting`)** — запросы для ручного и ИИ-каста с учётом ограничений RWoM без траты ресурсов и запуска способности.
- **Регистрация владения автокастом (`CastOwnership`)** — позволяет другим модам (например, Ability AI / VPE) безопасно перехватывать управление без зависимостей в Core.
- **Шина событий жизненного цикла (`RWoMEvents`)** — изолированные от исключений события `SpellCast`, `ClassChanged`, `AtlasNodeChanged` и `AetherSilenceDetonated`.
- **Контракт потребителя эфирных труб (`IAetherPipeConsumer`)** — позволяет аддонам подключать постройки к `AetherPipeNetwork` (чистая мана `-1` и примеси `0..3`), завися только от Core.
- **API сателлитных кластеров Атласа Колонии (`AtlasClusterBuilder`, `AtlasClusterRegistry`)** — регистрация внешних суб-созвездий и чтение состояния узлов/бонусов.
- **Документация и примеры** — см. [`Docs/README.md`](./Docs/README.md), [`Docs/API.md`](./Docs/API.md), `Docs/Examples` и `Docs/AGENTS.md`.

### Чего Core не делает
Core сам по себе не выдаёт классы, заклинания или ману и не содержит API записи в класс, изучения заклинаний или исполнения каста. В Core нет жёстких ссылок на сторонние сборки.

---

## Требования и порядок загрузки

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. **RWoM Core: Aetheric** *(этот репозиторий)*
3. [A RimWorld of Magic: Aetheric](https://github.com/kelnmaari/RWoM)
4. Опциональные адаптеры и аддоны

Держите только одну копию мода и перезапускайте игру после смены сборок или порядка загрузки.

---

## Сборка

```powershell
dotnet build Source/TorannMagic.Core.csproj -c Release
```

---

## Сообщество и лицензия

- **Автор:** HUGINN (`kelnmaari`)
- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PR:** [github.com/kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core/issues)
- **Лицензия:** **BSD 3-Clause** — см. [`LICENSE`](./LICENSE) (Copyright © 2026 HUGINN).
