[English](./README.md) | **Русский**

# A RimWorld of Magic: Aetheric (RimWorld 1.7)

[![RimWorld 1.7](https://img.shields.io/badge/RimWorld-1.7-blue.svg)](https://rimworldgame.com/)
[![License: BSD 3-Clause](https://img.shields.io/badge/License-BSD%203--Clause-green.svg)](./LICENSE)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg)](https://discord.gg/H2KPpBn4w6)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3823345404-1b2838.svg)](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404)

Независимое продолжение и глубокая модернизация **A RimWorld of Magic** для **RimWorld 1.7**, поддерживаемое **HUGINN** (`kelnmaari`).

> **Автор оригинала и происхождение**  
> Этот репозиторий основан на оригинальном **A RimWorld of Magic** от **TorannD**.  
> - Оригинальный репозиторий GitHub: **https://github.com/TorannD/RWoM** *(переведён автором в архив read-only 11 декабря 2026 года — финальный релиз `v2.6.4.4`)*  
> - Оригинальный мод в Steam Workshop: **https://steamcommunity.com/sharedfiles/filedetails/?id=1201382956**  
>
> После завершения прямой поддержки оригинала (и рекомендации TorannD направлять QoL-правки и интеграции в поддерживаемые ветки) репозиторий был отделён от fork network GitHub для независимого развития, трекера задач, цикла релизов и экосистемы аддонов под RimWorld 1.7. Мод **поддерживается независимо с одобрения и поддержки TorannD** — баги, баланс и реворки Aetheric ведёт **HUGINN**, а не TorannD. Вся заслуга за создание оригинального мода и годы разработки принадлежит TorannD и исходным контрибьюторам.
>
> Ищете порт на RimWorld 1.7 ближе к оригиналу без моих реворков?  
> Альтернативный форк: **https://steamcommunity.com/sharedfiles/filedetails/?id=3828893021**

---

## Экосистема и репозитории

| Мод | GitHub | Steam Workshop |
| --- | --- | --- |
| **A RimWorld of Magic: Aetheric** *(Content)* | [kelnmaari/RWoM](https://github.com/kelnmaari/RWoM) | [3823345404](https://steamcommunity.com/sharedfiles/filedetails/?id=3823345404) |
| **RWoM Core: Aetheric** *(Общий API)* | [kelnmaari/RWOM-Core](https://github.com/kelnmaari/RWOM-Core) | [3833946439](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946439) |
| **RWoM Integrations: Aetheric** *(Опциональные адаптеры)* | [kelnmaari/RWOM-Integrations](https://github.com/kelnmaari/RWOM-Integrations) | [3833946677](https://steamcommunity.com/sharedfiles/filedetails/?id=3833946677) |
| **RWoM: Aether Appliances** *(Аддон)* | [kelnmaari/RWOM-Aether-Appliance](https://github.com/kelnmaari/RWOM-Aether-Appliance) | [3860258171](https://steamcommunity.com/sharedfiles/filedetails/?id=3860258171) |
| **RWoM: Aether Realms** *(Аддон)* | [kelnmaari/RWOM-Aether-Realms](https://github.com/kelnmaari/RWOM-Aether-Realms) | [3860261079](https://steamcommunity.com/sharedfiles/filedetails/?id=3860261079) |
| **RWoM: Aetheric Crystalloid** *(Аддон)* | [kelnmaari/RWOM-Aether-Crystalloid](https://github.com/kelnmaari/RWOM-Aether-Crystalloid) | [3861672419](https://steamcommunity.com/sharedfiles/filedetails/?id=3861672419) |
| **RWoM: Xenotype & Race Support** *(Аддон)* | [kelnmaari/RWOM-Race-Support](https://github.com/kelnmaari/RWOM-Race-Support) | [3861877811](https://steamcommunity.com/sharedfiles/filedetails/?id=3861877811) |

---

## Ключевые особенности (Aetheric / 1.7)

- **36+ классов, мультиклассы и обновлённые иконки** — классический режим и Class Progression 2.0, до 6 классов на одной пешке, 375 перерисованных иконок с переключателем в классический стиль.
- **Единый Гримуар и встроенная Вики** — управление заклинаниями, репетиции, настройки автокаста, созвездия Атласа колонии, Гримуар Голема и интерактивная Вики EN/RU (`Wiki/English`, `Wiki/Russian (Русский)`).
- **Потоки эфира 1:1 и трубопроводная инженерия** — планетарные лей-линии, симуляция эфира с реакцией на стены/решётки/заклинания, селективные помпы (`r=2`), резервуары (`1500`), кристаллизаторы, Тигель маны, 3-уровневые ускорители роста Парацита и антимагическое снаряжение.
- **Расширенные големы и контроль нежити** — парирование и контратаки големов ближнего боя, мирный краб-носильщик, энергоядра, пробуждение для караванов и порталов, назначение хозяина нежити у некроманта и Перерождение Духа.
- **9 языков** — English, Русский, 简体中文, 日本語, Español, Português, Português (Brasil), Türkçe, Українська.
- **Модульная архитектура** — опциональная совместимость с другими модами вынесена в `RWoM Integrations`, общие интерфейсы — в `RWoM Core`.

---

## Требования и порядок загрузки (RimWorld 1.7)

1. [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
2. [JecsLite](https://steamcommunity.com/sharedfiles/filedetails/?id=3312959701) *(не совмещайте с оригинальным JecsTools)*
3. [RWoM Core: Aetheric](https://github.com/kelnmaari/RWOM-Core)
4. **A RimWorld of Magic: Aetheric** *(этот репозиторий)*
5. [RWoM Integrations: Aetheric](https://github.com/kelnmaari/RWOM-Integrations) *(опционально — загружать после целевых модов)*

DLC нужны только для связанных с ними функций (например, Odyssey для космической магии, Biotech для генов ксенотипов).

---

## Структура репозитория

- `RimWorldOfMagic/` — основной исходный код на C# (`TorannMagic.dll`).
- `v1.7/` — активные Defs, патчи, текстуры, сборки и локализация на 9 языков для RimWorld 1.7.
- `Wiki/` — внешние страницы для In-game wiki (`English`, `Russian (Русский)`).
- `tests/` — набор регрессионных тестов (`tests/run-regression-tests.ps1`).
- `docs/` — метаданные версий, чейнджлоги и техническая документация.
- `TorannMagic.Core/` и `TorannMagic.Integrations/` — независимые вложенные Git-репозитории, отслеживаемые здесь как обычные снапшоты файлов (см. `docs/releases/repositories.json`).
- `RWOM-Aether-Appliance/`, `RWOM-Aether-Realms/`, `RWOM-Aether-Crystalloid/`, `RWOM-Race-Support/` — аддоны, подключённые как Git submodules (`git submodule update --init`).

---

## Запуск регрессионных тестов

```powershell
pwsh -NoProfile -File tests/run-regression-tests.ps1 -ArtifactsDir <внешняя-папка-артефактов>
```

Всегда указывайте `-ArtifactsDir` вне репозитория, чтобы сборки не перезаписывали отслеживаемые DLL.

---

## Авторы и благодарности

- **Создатель оригинала:** [TorannD](https://steamcommunity.com/sharedfiles/filedetails/?id=1201382956) ([TorannD/RWoM](https://github.com/TorannD/RWoM)) — разработка ведётся с разрешения и поддержки Torann.
- **Продолжение и переработка Aetheric:** HUGINN (`kelnmaari`).
- **JecsLite:** Zaljerem.
- **Контрибьюторы и переводчики сообщества:** Nevelian, GrigorievNick и участники PR и переводов.
- **Оригинальные авторы вклада:** KuanKuan (китайский), Caferino (испанский), Felinoel (Wiki), DrMrEd (арты элементалей), SihvMan (свитки/книги), Draegon (жезлы), Diannetea (арт Поппи), Angry Wizard (иконки UI), Trisscar (стол огранки и крылья суккуба), Crustypeanut (сырой магицит, иконки классов и мира), Rebelrot/AvP (посохи/жезлы), ZE (тестирование), Bendigeidfran (звуки), Kasmex Forever (броня/оружие/VFX заклинаний), Control Assuming Director (миньоны), Kolton (оптимизация).

При разработке и создании части визуальных ресурсов используются инструменты ИИ.

---

## Баг-репорты и сообщество

- **Discord:** https://discord.gg/H2KPpBn4w6
- **Issues / PR:** [github.com/kelnmaari/RWoM](https://github.com/kelnmaari/RWoM/issues) (указывайте версии модов, класс, режим прогрессии, шаги воспроизведения и прикладывайте `Player.log`)

---

## Лицензия

Репозиторий распространяется под лицензией **BSD 3-Clause** ([`LICENSE`](./LICENSE)):

- Оригинальный код: Copyright © 2019 **TorannD**.
- Модификации и новые дополнения: Copyright © 2026 **HUGINN (`kelnmaari`)** и контрибьюторы.

Согласно пункту 3 лицензии BSD 3-Clause, имя **TorannD** и имена исходных контрибьюторов нельзя использовать для продвижения или создания впечатления официального одобрения производных продуктов без отдельного письменного разрешения.
