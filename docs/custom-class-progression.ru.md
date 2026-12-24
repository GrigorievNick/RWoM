# Пример кастомного класса с поддержкой прогрессии (RWoM: Aetheric · RimWorld 1.7)

[English version](custom-class-progression.md) · [Справочник XML-расширений](xml-extensions.ru.md) · [API разработчика Core](../TorannMagic.Core/Docs/API.md)

Руководство по созданию кастомного класса (`TM_CustomClass`) на **чистом XML**, который автоматически работает и в классическом режиме, и в **прогрессии классов** (`Foundation → Adept → Master → Ascended`).

---

## 1. Как работает автоматическая прогрессия

Для подключения аддона к прогрессии классов C#-код **не нужен**. Для каждого стороннего `TM_CustomClass` в `TM_CustomClasses` класс `CustomClassProgression` автоматически собирает профиль во время загрузки:

- **Profile ID:** `custom.<classTrait.defName>` (например, `custom.MyAddon_Glassweaver`).
- **Домен:** `Magic` (`isMage = true`), `Might` (`isFighter = true`) или `WarriorMage` (оба `true`).
- **Дедупликация рангов:** варианты способностей с суффиксами `_I`, `_II`, `_III` не учитываются при распределении по ступеням, если в списке есть базовый `defName`.
- **Автоматическое распределение по ступеням** (по порядку в списке!):
  - **1–2 способности:** все на `Foundation`
  - **3 способности:** 1 `Foundation`, 1 `Adept`, 1 `Master`
  - **4+ способностей:**
    - `foundationCount = max(2, (n + 3) / 4)`
    - `adeptCount = max(1, (n - foundationCount) / 3)`
    - `masterCount = max(1, (n - foundationCount - adeptCount) / 2)`
    - остаток уходит в `Ascended`
- **Пороги уровней** (для гибридов берётся `max(MagicUserLevel, MightUserLevel)`):
  - `Foundation → Adept`: **5 уровень**
  - `Adept → Master`: **12 уровень**
  - `Master → Ascended`: **20 уровень** *(у пешки может быть только одна дисциплина `Ascended`)*
- **Автоматические trial ID:** `custom.<TraitDef>.stage.<NextStage>`.
- **Совместимость сохранений:** уже изученные классические способности и уровни сохраняются при импорте, откат (`BetaRollbackMigration`) тоже работает автоматически.

> **Важно:** размещайте способности в `classMageAbilities` / `classFighterAbilities` от **начальных/базовых** к **финальному ульту** — именно этот порядок задаёт ступени открытия.

---

## 2. Полный XML-пример (`MyAddon_Glassweaver`)

Создайте файл определений (например, `Defs/MyAddon_Glassweaver.xml`) и патч регистрации (например, `Patches/MyAddon_RegisterClass.xml`).

### A. Черта класса (`TraitDef`)

```xml
<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <TraitDef>
    <defName>MyAddon_Glassweaver</defName>
    <commonality>0</commonality>
    <degreeDatas>
      <li>
        <label>glassweaver</label>
        <description>[PAWN_nameDef] bends fractured light and crystalline shields.</description>
        <statOffsets>
          <ResearchSpeed>0.10</ResearchSpeed>
        </statOffsets>
      </li>
    </degreeDatas>
    <modExtensions>
      <li Class="TorannMagic.TMDefs.DefModExtension_TraitEnchantments">
        <maxMP>0.15</maxMP>
        <mpRegenRate>0.05</mpRegenRate>
      </li>
    </modExtensions>
  </TraitDef>
</Defs>
```

### B. Способности (`TMAbilityDef`) + опциональный `SpellIdentityExtension` из Core

Добавьте `TorannMagic.Core.SpellIdentityExtension` с `MayRequire="huginn.rwom.core"`, чтобы у способности был стабильный ID при переименованиях `defName` и доступ через `RWoM Core`.

```xml
<TorannMagic.TMAbilityDef ParentName="BaseMagicAbility">
  <defName>MyAddon_GlassWard</defName>
  <label>glass ward</label>
  <description>Raises a shimmering shield of refraction.</description>
  <!-- Стандартные поля TMAbilityDef: uiIconPath, MainVerb, manaCost и т.д. -->
  <modExtensions>
    <li Class="TorannMagic.Core.SpellIdentityExtension" MayRequire="huginn.rwom.core">
      <spellId>myaddon.glassward</spellId>
      <domain>Magic</domain>
      <tier>0</tier>
    </li>
  </modExtensions>
</TorannMagic.TMAbilityDef>
```

*(Аналогично опишите остальные способности, например `MyAddon_PrismShard`, `MyAddon_MirrorStep`, `MyAddon_CrystalLance`, `MyAddon_ShatterCathedral`, и при желании ранги `_I` / `_II` / `_III`.)*

### C. Прокачиваемые силы (`TM_CustomPowerDef`)

`maxLevel` должен быть равен `abilityDefs.Count - 1` (`0`, если указан только один `TMAbilityDef`). Метки навыков — строго `<defName>_pwr`, `<defName>_eff`, `<defName>_ver` с соответствующими ключами перевода.

```xml
<TorannMagic.TM_CustomPowerDef ParentName="CustomPower">
  <defName>MyAddon_GlassWard</defName>
  <customPower>
    <forMage>true</forMage>
    <maxLevel>0</maxLevel>
    <learnCost>2</learnCost>
    <costToLevel>1</costToLevel>
    <abilityDefs>
      <li>MyAddon_GlassWard</li>
    </abilityDefs>
    <skills>
      <li>
        <label>MyAddon_GlassWard_pwr</label>
        <description>MyAddon_GlassWard_pwr_desc</description>
        <levelMax>3</levelMax>
        <costToLevel>1</costToLevel>
      </li>
      <li>
        <label>MyAddon_GlassWard_eff</label>
        <description>MyAddon_GlassWard_eff_desc</description>
        <levelMax>3</levelMax>
        <costToLevel>1</costToLevel>
      </li>
      <li>
        <label>MyAddon_GlassWard_ver</label>
        <description>MyAddon_GlassWard_ver_desc</description>
        <levelMax>3</levelMax>
        <costToLevel>1</costToLevel>
      </li>
    </skills>
  </customPower>
</TorannMagic.TM_CustomPowerDef>
```

### D. Книги класса (`tornScript` / `fullScript`)

Для магических классов наследуйтесь от `Partial_ArcaneScriptBase` / `ArcaneScriptBase` (включают `TorannMagic.CompUseEffect_LearnMagic`). Для воинских классов используйте `ThingDef` с `TorannMagic.CompUseEffect_LearnMight`.

```xml
<ThingDef ParentName="Partial_ArcaneScriptBase">
  <defName>MyAddon_TornBookOfGlass</defName>
  <label>torn script: glassweaver</label>
  <description>Initiates a gifted pawn as a Glassweaver.</description>
  <graphicData>
    <texPath>Books/torn_arcane</texPath>
    <graphicClass>Graphic_Single</graphicClass>
  </graphicData>
</ThingDef>

<ThingDef ParentName="ArcaneScriptBase">
  <defName>MyAddon_BookOfGlass</defName>
  <label>arcane tome: glassweaver</label>
  <description>Full tome of the Glassweaver discipline.</description>
  <graphicData>
    <texPath>Books/arcane</texPath>
    <graphicClass>Graphic_Single</graphicClass>
  </graphicData>
</ThingDef>
```

### E. Регистрация в `TM_CustomClasses` (`Patches/MyAddon_RegisterClass.xml`)

```xml
<?xml version="1.0" encoding="utf-8"?>
<Patch>
  <Operation Class="PatchOperationAdd">
    <xpath>Defs/TorannMagic.TM_CustomClassDef[defName="TM_CustomClasses"]/customClasses</xpath>
    <value>
      <li>
        <classTrait>MyAddon_Glassweaver</classTrait>
        <traitDegree>0</traitDegree>
        <classIconPath>CustomFlame</classIconPath>
        <classIconColor>(0.45, 0.85, 1.0)</classIconColor>
        <classTexturePath>shadowFlame</classTexturePath>
        <tornScript>MyAddon_TornBookOfGlass</tornScript>
        <fullScript>MyAddon_BookOfGlass</fullScript>

        <!-- Порядок от начальных к ульту; автоматически делятся по ступеням -->
        <classMageAbilities>
          <!-- 5 базовых способностей -> 2 Foundation, 1 Adept, 1 Master, 1 Ascended -->
          <li>MyAddon_GlassWard</li>
          <li>MyAddon_PrismShard</li>
          <li>MyAddon_MirrorStep</li>
          <li>MyAddon_CrystalLance</li>
          <li>MyAddon_ShatterCathedral</li>
        </classMageAbilities>

        <learnableSpells>
          <!-- Опциональные defName свитков, доступных этому классу -->
        </learnableSpells>
        <canLearnCantrips>true</canLearnCantrips>

        <classFighterAbilities />
        <learnableSkills />
        <canLearnKnacks>true</canLearnKnacks>

        <isMage>true</isMage>
        <maxMageLevel>200</maxMageLevel>
        <isFighter>false</isFighter>
        <isAdvancedClass>false</isAdvancedClass>
        <shouldShow>true</shouldShow>
      </li>
    </value>
  </Operation>
</Patch>
```

Для этого примера из 5 способностей `CustomClassProgression` сформирует:
- **Foundation (старт):** `MyAddon_GlassWard`, `MyAddon_PrismShard`
- **Adept (5 ур.):** `MyAddon_MirrorStep`
- **Master (12 ур.):** `MyAddon_CrystalLance`
- **Ascended (20 ур.):** `MyAddon_ShatterCathedral`

---

## 3. Продвинутый вариант: явный `ClassDisciplineDef` (свои испытания/книги на C#)

Встроенные классы RWoM (например, `TM_PathWeatherMage` в `v1.7/Defs/CustomDefs/TM_WeatherMage.xml`) используют `TorannMagic.ClassProgression.ClassDisciplineDef`, чтобы вручную задать ступень каждого заклинания, свои `adeptTrialId` / `masterTrialId` и книги `foundationBook` / `adeptBook` / `masterBook`:

```xml
<TorannMagic.ClassProgression.ClassDisciplineDef>
  <defName>MyAddon_PathGlassweaver</defName>
  <label>glassweaver</label>
  <profileId>myaddon.glassweaver</profileId>
  <domain>Magic</domain>
  <legacyTrait>MyAddon_Glassweaver</legacyTrait>
  <magicPowerList>magicPowerCustom</magicPowerList>
  <foundationBook>MyAddon_TornBookOfGlass</foundationBook>
  <adeptBook>MyAddon_BookOfGlass</adeptBook>
  <adeptTrialId>myaddon.glassweaver.foundation</adeptTrialId>
  <masterBook>MyAddon_MasterTomeGlass</masterBook>
  <masterTrialId>myaddon.glassweaver.mastery</masterTrialId>
  <spells>
    <li><ability>MyAddon_GlassWard</ability><stage>Foundation</stage></li>
    <li><ability>MyAddon_PrismShard</ability><stage>Foundation</stage></li>
    <li><ability>MyAddon_MirrorStep</ability><stage>Adept</stage></li>
    <li><ability>MyAddon_CrystalLance</ability><stage>Master</stage></li>
    <li><ability>MyAddon_ShatterCathedral</ability><stage>Ascended</stage></li>
  </spells>
</TorannMagic.ClassProgression.ClassDisciplineDef>
```

> **Осторожно:** `CustomClassProgression` намеренно пропускает любой `TraitDef`, на который ссылается `ClassDisciplineDef.legacyTrait`. Объявляйте явный `ClassDisciplineDef` только если ваш мод на C# сам реализует книги инициации, испытания и переходы между ступенями. Для XML-аддонов используйте `TM_CustomClasses` (раздел 2).

---

## 4. Чтение своего класса из C# через `RWoM Core`

Используя только `TorannMagic.Core.dll`, можно проверить статус класса в обоих режимах:

```csharp
using TorannMagic.Core;
using Verse;

public static bool TryGetGlassweaverStage(Pawn pawn, out DisciplineStage stage)
{
    stage = DisciplineStage.Classic;
    if (!PawnDisciplines.TryRead(pawn, out var rows)) return false;
    foreach (var row in rows)
    {
        // Прогрессия:   "custom.<TraitDef>" со ступенью Foundation..Ascended
        // Классический: "legacy.<TraitDef>.<degree>" со ступенью Classic
        if (row.Id == "custom.MyAddon_Glassweaver"
            || row.Id == "legacy.MyAddon_Glassweaver.0")
        {
            stage = row.Stage;
            return true;
        }
    }
    return false;
}
```

---

## 5. Чеклист перед релизом

- [ ] `shouldShow` установлен в `true` внутри `TM_CustomClasses`.
- [ ] `classMageAbilities` / `classFighterAbilities` отсортированы от ранних способностей к ульту (база раньше рангов `_I` / `_II` / `_III`).
- [ ] В каждом `TM_CustomPowerDef` соблюдено `maxLevel == abilityDefs.Count - 1` и есть переводы `_pwr`/`_eff`/`_ver`.
- [ ] Опциональный `SpellIdentityExtension` имеет `MayRequire="huginn.rwom.core"`.
- [ ] Проверены **обе** настройки: прогрессия включена (уровни 1, 5, 12, 20) и выключена (классический режим).
- [ ] Проверена загрузка копии существующего сохранения после подключения аддона.
