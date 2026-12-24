# Custom Class Example with Class Progression Support (RWoM: Aetheric · RimWorld 1.7)

[Русская версия](custom-class-progression.ru.md) · [XML Extensions Reference](xml-extensions.md) · [Core Developer API](../TorannMagic.Core/Docs/API.md)

This guide shows how to add a custom class (`TM_CustomClass`) in **pure XML** that automatically works with **both** Classic mode and **Class Progression Beta** (`Foundation → Adept → Master → Ascended`).

---

## 1. How automatic progression works

You do **not** need C# code to integrate an addon class with Class Progression. For every non-built-in `TM_CustomClass` registered inside `TM_CustomClasses`, `CustomClassProgression` automatically synthesizes a progression profile at runtime:

- **Profile ID:** `custom.<classTrait.defName>` (for example, `custom.MyAddon_Glassweaver`).
- **Domain:** `Magic` (`isMage = true`), `Might` (`isFighter = true`), or `WarriorMage` (both `true`).
- **Rank deduplication:** ability variants ending in `_I`, `_II`, or `_III` are ignored for staging when the base `defName` is present in the same list.
- **Automatic stage split** across the remaining base abilities (in list order!):
  - **1–2 abilities:** all in `Foundation`
  - **3 abilities:** 1 `Foundation`, 1 `Adept`, 1 `Master`
  - **4+ abilities:**
    - `foundationCount = max(2, (n + 3) / 4)`
    - `adeptCount = max(1, (n - foundationCount) / 3)`
    - `masterCount = max(1, (n - foundationCount - adeptCount) / 2)`
    - remainder in `Ascended`
- **Level gates** (uses `max(MagicUserLevel, MightUserLevel)` for dual classes):
  - `Foundation → Adept`: **Level 5**
  - `Adept → Master`: **Level 12**
  - `Master → Ascended`: **Level 20** *(a pawn may hold only one `Ascended` discipline)*
- **Generated trial IDs:** `custom.<TraitDef>.stage.<NextStage>`.
- **Save compatibility:** existing classic learned spells and levels are preserved on import, and rollback is handled automatically.

> **Important:** Put your abilities in `classMageAbilities` / `classFighterAbilities` ordered from **earliest/basic** to **ultimate**, because that order directly decides which abilities unlock at `Foundation`, `Adept`, `Master`, and `Ascended`.

---

## 2. Complete XML example (`MyAddon_Glassweaver`)

Create a Def file in your addon (e.g. `Defs/MyAddon_Glassweaver.xml`) and a Patch file (e.g. `Patches/MyAddon_RegisterClass.xml`).

### A. Class `TraitDef`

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

### B. Abilities (`TMAbilityDef`) + optional Core `SpellIdentityExtension`

Add `TorannMagic.Core.SpellIdentityExtension` with `MayRequire="huginn.rwom.core"` so your spell keeps a stable ID across `defName` renames and can be queried via `RWoM Core`.

```xml
<TorannMagic.TMAbilityDef ParentName="BaseMagicAbility">
  <defName>MyAddon_GlassWard</defName>
  <label>glass ward</label>
  <description>Raises a shimmering shield of refraction.</description>
  <!-- Standard TMAbilityDef fields: uiIconPath, MainVerb, manaCost, etc. -->
  <modExtensions>
    <li Class="TorannMagic.Core.SpellIdentityExtension" MayRequire="huginn.rwom.core">
      <spellId>myaddon.glassward</spellId>
      <domain>Magic</domain>
      <tier>0</tier>
    </li>
  </modExtensions>
</TorannMagic.TMAbilityDef>
```

*(Define the remaining abilities in the same way, e.g. `MyAddon_PrismShard`, `MyAddon_MirrorStep`, `MyAddon_CrystalLance`, `MyAddon_ShatterCathedral`, plus optional `_I` / `_II` / `_III` upgrade ranks.)*

### C. Upgradeable powers (`TM_CustomPowerDef`)

`maxLevel` must equal `abilityDefs.Count - 1` (`0` if only one `TMAbilityDef` is listed). Skill labels must match `<defName>_pwr`, `<defName>_eff`, or `<defName>_ver` with matching translation keys.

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

### D. Class books (`tornScript` / `fullScript`)

Inherit from `Partial_ArcaneScriptBase` / `ArcaneScriptBase` for mage classes (which include `TorannMagic.CompUseEffect_LearnMagic`). For fighter/might classes, use a `ThingDef` with `TorannMagic.CompUseEffect_LearnMight`.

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

### E. Register inside `TM_CustomClasses` (`Patches/MyAddon_RegisterClass.xml`)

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

        <!-- Ordered early -> ultimate; auto-split across Foundation / Adept / Master / Ascended -->
        <classMageAbilities>
          <!-- 5 base abilities -> 2 Foundation, 1 Adept, 1 Master, 1 Ascended -->
          <li>MyAddon_GlassWard</li>
          <li>MyAddon_PrismShard</li>
          <li>MyAddon_MirrorStep</li>
          <li>MyAddon_CrystalLance</li>
          <li>MyAddon_ShatterCathedral</li>
        </classMageAbilities>

        <learnableSpells>
          <!-- Optional extra spell-scroll item defNames usable by this class -->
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

With this 5-ability example, `CustomClassProgression` produces:
- **Foundation (start):** `MyAddon_GlassWard`, `MyAddon_PrismShard`
- **Adept (level 5):** `MyAddon_MirrorStep`
- **Master (level 12):** `MyAddon_CrystalLance`
- **Ascended (level 20):** `MyAddon_ShatterCathedral`

---

## 3. Advanced option: explicit `ClassDisciplineDef` (C# trials/books)

RWoM's own classes (for example, `TM_PathWeatherMage` in `v1.7/Defs/CustomDefs/TM_WeatherMage.xml`) use `TorannMagic.ClassProgression.ClassDisciplineDef` to specify exact per-spell stages, custom `adeptTrialId` / `masterTrialId`, and dedicated `foundationBook` / `adeptBook` / `masterBook` items:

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

> **Warning:** `CustomClassProgression` intentionally skips any `TraitDef` referenced by a `ClassDisciplineDef.legacyTrait`. Only define an explicit `ClassDisciplineDef` if your C# mod also implements custom enrollment books, trials, and stage advancement! For pure XML addons, stick to `TM_CustomClasses` (Section 2) so automatic progression works out of the box.

---

## 4. Reading your custom class from C# (`RWoM Core`)

Using only `TorannMagic.Core.dll`, you can inspect your class in both Progression and Classic modes:

```csharp
using TorannMagic.Core;
using Verse;

public static bool TryGetGlassweaverStage(Pawn pawn, out DisciplineStage stage)
{
    stage = DisciplineStage.Classic;
    if (!PawnDisciplines.TryRead(pawn, out var rows)) return false;
    foreach (var row in rows)
    {
        // Progression Beta: "custom.<TraitDef>" with Foundation..Ascended
        // Classic mode:     "legacy.<TraitDef>.<degree>" with Classic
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

## 5. Checklist before publishing

- [ ] `shouldShow` is `true` inside `TM_CustomClasses`.
- [ ] `classMageAbilities` / `classFighterAbilities` are ordered early → ultimate (base ability before its `_I` / `_II` / `_III` variants).
- [ ] Every `TM_CustomPowerDef` has `maxLevel == abilityDefs.Count - 1` and matching `_pwr`/`_eff`/`_ver` language keys.
- [ ] Optional `SpellIdentityExtension` carries `MayRequire="huginn.rwom.core"`.
- [ ] Tested with **Class Progression ON** (levels 1, 5, 12, 20) and **Class Progression OFF** (Classic mode).
- [ ] Tested loading an existing save copy after adding the addon.
