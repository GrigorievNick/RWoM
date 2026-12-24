# Справочник XML-расширений и пользовательских Def (RWoM: Aetheric · RimWorld 1.7)

[English version](xml-extensions.md) · [Пример кастомного класса с прогрессией](custom-class-progression.ru.md) · [API разработчика Core](../TorannMagic.Core/Docs/API.md)

Справочник публичных классов `DefModExtension` и основных расширяемых через XML типов `Def` для авторов аддонов и XML-патчей (**RWoM Core**, **A RimWorld of Magic: Aetheric**, **RWoM Integrations**).

> **Опциональные патчи:** если добавляете расширение из опционального мода, указывайте `MayRequire` на элементе `<li>` (например, `MayRequire="huginn.rwom.core"` для Core или `packageId` соответствующего мода).

---

## 1. RWoM Core (`TorannMagic.Core.dll`)

### `TorannMagic.Core.SpellIdentityExtension`
Вешается на `Def` способности/заклинания, чтобы `AbilityCore` находил её по стабильному ID независимо от переименования `defName` и пересборки `DefDatabase`.

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `spellId` | `string` | *(обязательно)* | Уникальный регистрозависимый ID с префиксом (например, `myaddon.glassward`). |
| `domain` | `string` | `null` | Метаданные: `"Magic"` или `"Might"`. |
| `tier` | `int` | `0` | Метаданные (`>= 0`; `0` — база, `1..N` — варианты уровней). |

```xml
<modExtensions>
  <li Class="TorannMagic.Core.SpellIdentityExtension" MayRequire="huginn.rwom.core">
    <spellId>myaddon.glassward</spellId>
    <domain>Magic</domain>
    <tier>0</tier>
  </li>
</modExtensions>
```

---

## 2. Эфирные потоки (`TorannMagic.dll`, `TorannMagic.AetherFlow`)

### `TorannMagic.AetherFlow.TMAetherImpurityDef` *(пользовательский `Def`)*
Описывает растворённую магическую миазму / эссенцию, переносимую локальными вязкими потоками эфира и планетарными лей-линиями. Базовые слоты солвера: `0` — некротическая миазма (`TM_Impurity_NecroticMiasma`), `1` — дикий эфир (`TM_Impurity_WildSurge`), `2` — благодать анимы (`TM_Impurity_AnimaGrace`), `3` — дымка пустоты (`TM_Impurity_VoidHaze`).

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `slotIndex` | `int` | `0` | Канал солвера (`0..3`). Значения вне диапазона приводятся к ближайшему слоту. |
| `overlayColor` | `Color` | `(0.55, 0.85, 0.95, 0.65)` | Цвет оверлея на карте. |
| `streamlineColor` | `Color` | `(0.75, 0.92, 1.00, 0.85)` | Цвет линий потока. |
| `annihilatesWithDefName` | `string` | `null` | `defName` противоположной примеси для взаимной аннигиляции. |
| `annihilationRate` | `float` | `0.42` | Скорость взаимной аннигиляции при контакте. |
| `decayPerStep` | `float` | `0.004` | Естественное рассеивание за шаг симуляции (`0..1`). |
| `viscosityFactor` | `float` | `1.0` | Множитель вязкости (`1.0` — стандарт). |
| `harmfulFilterable` | `bool` | `true` | Задерживают ли эфирные решётки-фильтры эту примесь, пропуская чистую ману. |
| `minExposureDensity` | `float` | `0.20` | Минимальная концентрация в клетке (`0..1`) для воздействия на пешку. |
| `severityPerInterval` | `float` | `0.045` | Прирост `severity` hediff за интервал воздействия. |
| `livingExposureHediff` | `HediffDef` | `null` | Hediff воздействия для живых пешек. |
| `undeadExposureHediff` | `HediffDef` | `null` | Hediff воздействия для нежити. |
| `arcaneDmgBonusAtFull` | `float` | `0` | Бонус урона заклинаний при 100% концентрации. |
| `manaRegenBonusAtFull` | `float` | `0` | Бонус множителя регенерации маны при 100% концентрации. |
| `healsUndead` | `bool` | `false` | Лечит нежить вместо урона. |
| `blessesNatureAndHealing` | `bool` | `false` | Ускоряет рост растений и естественное заживление ран. |
| `volatileOverload` | `bool` | `false` | Усиливает аллергию на ману и ускоряет магическую перегрузку. |
| `empowersDarkDisciplines` | `bool` | `false` | Усиливает дисциплины Крови / Чернокнижия / Тени / Хаоса. |

```xml
<TorannMagic.AetherFlow.TMAetherImpurityDef>
  <defName>MyAddon_Impurity_FrostMist</defName>
  <label>frost mist</label>
  <slotIndex>2</slotIndex>
  <overlayColor>(0.55, 0.85, 1.0, 0.65)</overlayColor>
  <harmfulFilterable>false</harmfulFilterable>
  <manaRegenBonusAtFull>0.15</manaRegenBonusAtFull>
</TorannMagic.AetherFlow.TMAetherImpurityDef>
```

### `TorannMagic.AetherFlow.AetherSilenceGrenadeExtension`
Вешается на `ThingDef` гранаты/снаряда с `Projectile_AetherSilenceGrenade` (и `DamageWorker_AetherSilenceBlast` для нулевого физического урона при сохранении наведения ИИ). При детонации публикует событие `RWoMEvents.AetherSilenceDetonated`.

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `isVoidCollapse` | `bool` | `false` | `false` — некротическая тишина; `true` — вакуумный коллапс Пустоты. |
| `cloudRadius` | `float` | `3.7` | Радиус облака в клетках. |
| `muteSeverity` | `float` | `0.85` | Накладываемый `severity` немоты. |
| `manaBurnFraction` | `float` | `0.28` | Доля сжигаемой маны у целей. |

### `TorannMagic.AetherFlow.AetherShellModExtension`
Вешается на `ThingDef` миномётного снаряда/проджектайла для впрыска облака примеси в локальную симуляцию эфира при взрыве.

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `impuritySlot` | `int` | `0` | Слот примеси (`0..3`). |
| `cloudRadius` | `float` | `4.2` | Радиус облака в клетках. |
| `centerConcentration` | `float` | `0.88` | Концентрация в центре взрыва. |

---

## 3. Классы, способности и фракции (`TorannMagic.dll`)

### `TorannMagic.DefModExtension_LearnAbilityRequiredTraits`
Задаёт список `TraitDef` (`traits`), требуемых для изучения способности.

### `TorannMagic.TMDefs.DefModExtension_SpiritTraitPolicy`
Вешается на `TraitDef` для настройки проекции черты при вселении духа (Spirit Possession).

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `transfersOnPossession` | `bool` | `false` | Переносит ментальную черту на носителя. |
| `bodyBound` | `bool` | `false` | Оставляет черту привязанной к телу. |
| `neverTransfer` | `bool` | `false` | Полностью запрещает перенос. |

### `TorannMagic.ClassProgression.WeatherMageCompatibility`
Вешается на `WeatherDef` для совместимости с заклинаниями Мага Погоды.

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `canDisperse` | `bool` | `false` | Разрешает рассеивать погоду (если она не принудительная). |
| `canShortenFallout` | `bool` | `false` | Разрешает сокращать длительность осадков. |

### `TorannMagic.Factions.FactionClassRole`
Вешается на `PawnKindDef` для назначения профиля прогрессии фракционным пешкам.

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `profileId` | `string` | `null` | ID профиля прогрессии (например, `rwom.fire`). |
| `hybrid` | `bool` | `false` | Разрешает гибридную роль. |

---

## 4. Зачарования, метки и крафт (`TorannMagic.dll`)

### `TorannMagic.TMDefs.DefModExtension_TraitEnchantments`
Вешается на `TraitDef` для выдачи бонусов магии/воина. Все поля — `float` (по умолчанию `0`):
- Магия: `maxMP`, `mpRegenRate`, `magicCooldown`, `mpCost`, `arcaneDmg`
- Мощь: `maxSP`, `spRegenRate`, `mightCooldown`, `spCost`, `combatDmg`
- Общее: `xpGain`, `arcaneRes`

### `TorannMagic.TMDefs.DefModExtension_HediffEnchantments`
Вешается на `HediffDef` и содержит `stages` (`List<HediffEnchantment>`). Каждый элемент задаёт `minSeverity`, `maxSeverity` (`float`) и блок `enchantments` (`DefModExtension_TraitEnchantments`).

### `TorannMagic.BrandTargetsExtension`
Вешается на `TMAbilityDef` метки для фильтрации целей боевого клеймения (Battle Branding):
- `magicUsersOnly` (`bool = false`) — накладывать только на магов и расы из `alsoRaces`.
- `alsoRaces` (`List<ThingDef>`) — дополнительные разрешённые расы.

### `TorannMagic.Golems.Extended.MeleeBrandExtension`
Вешается на `HediffDef` Метки ближнего боя (`Melee Brand`), позволяя аддонам добавлять повышаемые статы (например, парирование):
- `stats` (`List<MeleeBrandStat>`): элементы с `stat` (`StatDef`) и `cap` (`float = 9999`).

### `TorannMagic.SpellItems.SpellItemRecipeRequirement`
Вешается на `RecipeDef` магических предметов, требуя знание семейства заклинания:
- `requiredSpell` (`TMAbilityDef`) — подходит любой изученный ранг в том же семействе.

### `TorannMagic.TM_CircleMaterialExtension`
Вешается на `ThingDef` материала (stuff), чтобы дать бонус успеха заклинаний в магических кругах, эквивалентный нефриту (`jadeSpellSuccess = true`), без изменения самого материала.

---

## 5. Големы (`TorannMagic.dll`, `TorannMagic.Golems.Extended`)

| Класс расширения | Целевой Def | Поля и значения по умолчанию |
| --- | --- | --- |
| `GolemRoleExtension` | `ThingDef` расы или `PawnKindDef` | `support` (`bool = false`: не участвует в боевых стойках големансера); `peaceful` (`bool = false`: не атакует сам, но отвечает в ближнем бою и выполняет приказы). |
| `GolemRuneExtension` | `RecipeDef` | `hediff` (`HediffDef = null`, `null` для очистки); `scour` (`bool = false`); `slot` (`Torso \| Arm \| Leg`, по умолчанию `Torso`); `slotIndex` (`int = -1`, для очистки: `0` — левый/первый, `1` — правый/второй); `needsGolemEnergy` (`bool = false`). |
| `GolemUpgradeGroupExtension` | `TM_GolemUpgradeDef` | `group` (`string`): на голема можно установить только одно улучшение из группы. |
| `GolemRestIdleDefaults` | Def голема | `threatRange` (`float = 0`); `followsMaster` (`bool = true`); `followsMasterDrafted` (`bool = true`). Включает «отдых в простое» по умолчанию. |
| `GolemEnergyCoreDropExtension` | `ThingDef` дикого голема | Маркерное расширение (без полей): выпадает `TM_GolemEnergyCore` при гибели. |
| `CarrierExtension` | `ThingDef` расы | `massCapacity` (`float = 0`). Сейчас `> 0` включает перенос грузов с лимитом из `ExtendedSettings.crabCaravanCapacity` (`0` при установленном пилоне краба). |
| `SphereGemExtension` | `ThingDef` самоцвета (stuff) | `element` (`string`): стартовая стихия Магической Сферы, созданной из этого материала. |
| `SphereAttuneExtension` | `RecipeDef` настройки | `element` (`string`): стихия, на которую переключается спящая Сфера. |

---

## 6. Другие пользовательские `Def` и интеграции

- **Пользовательские `Def` основного мода:** `TMAbilityDef`, `TMBridgeAbilityDef`, `ClassDisciplineDef`, `TM_CustomClassDef`, `TM_CustomPowerDef`, `TM_CustomDef`, `TM_AutocastConditionDef`, `MagicRecipeDef`, `BestiaryFamilyDef`, `TM_GolemDef`, `TM_GolemAbilityDef`, `TM_GolemUpgradeDef`, `TM_GolemItemRecipeDef`, `TM_ElementalAspectDef`, `TM_VfxDef`, `TM_VfxElementDef`.
- **RWoM Integrations (`TorannMagic.Integrations.dll`):**
  - `JewelryRecipeExtension` (маркер для миграции рецептов Jewelry).
  - `PermitDeliveryChoices` (настройка доставки для `SecretCachePermit` в Royalty).
