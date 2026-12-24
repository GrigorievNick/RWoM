# XML Extensions & Custom Defs Reference (RWoM: Aetheric · RimWorld 1.7)

[Русская версия](xml-extensions.ru.md) · [Custom Class Progression Guide](custom-class-progression.md) · [Core Developer API](../TorannMagic.Core/Docs/API.md)

Reference for public `DefModExtension` classes and key XML-extensible `Def` types available to add-on authors and patch makers across **RWoM Core**, **A RimWorld of Magic: Aetheric**, and **RWoM Integrations**.

> **Optional patches:** When patching a Def with an extension from an optional mod, add `MayRequire` on the `<li>` element (for example `MayRequire="huginn.rwom.core"` for Core, or the appropriate packageId for RWoM / Integrations).

---

## 1. RWoM Core (`TorannMagic.Core.dll`)

### `TorannMagic.Core.SpellIdentityExtension`
Attach to any spell / ability `Def` so `AbilityCore` resolves it by a permanent ID across `defName` renames and `DefDatabase` rebuilds.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `spellId` | `string` | *(required)* | Unique, case-sensitive namespaced ID (e.g. `myaddon.glassward`). |
| `domain` | `string` | `null` | Optional metadata: `"Magic"` or `"Might"`. |
| `tier` | `int` | `0` | Optional metadata (`>= 0`; `0` = base, `1..N` = level variants). |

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

## 2. Aether Flow (`TorannMagic.dll`, `TorannMagic.AetherFlow`)

### `TorannMagic.AetherFlow.TMAetherImpurityDef` *(custom `Def`)*
Defines a dissolved magical miasma / essence transported by local viscous Aether Flow and planetary Leyline currents. Core solver channel indices: `0` = Necrotic Miasma (`TM_Impurity_NecroticMiasma`), `1` = Wild Surge (`TM_Impurity_WildSurge`), `2` = Anima Grace (`TM_Impurity_AnimaGrace`), `3` = Void Haze (`TM_Impurity_VoidHaze`).

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `slotIndex` | `int` | `0` | Solver channel slot (`0..3`). Values outside map to the nearest clamped slot. |
| `overlayColor` | `Color` | `(0.55, 0.85, 0.95, 0.65)` | Map overlay tint. |
| `streamlineColor` | `Color` | `(0.75, 0.92, 1.00, 0.85)` | Flow streamline tint. |
| `annihilatesWithDefName` | `string` | `null` | Opposing `TMAetherImpurityDef` `defName` that annihilates on contact. |
| `annihilationRate` | `float` | `0.42` | Mutual annihilation speed on contact. |
| `decayPerStep` | `float` | `0.004` | Natural dissipation per fluid step (`0..1`). |
| `viscosityFactor` | `float` | `1.0` | Relative drag multiplier (`1.0` = standard). |
| `harmfulFilterable` | `bool` | `true` | Whether Aether Grate filters block this impurity while passing Pure Mana. |
| `minExposureDensity` | `float` | `0.20` | Minimum cell concentration (`0..1`) to trigger pawn exposure. |
| `severityPerInterval` | `float` | `0.045` | Hediff severity added per exposure check. |
| `livingExposureHediff` | `HediffDef` | `null` | Exposure hediff for living pawns. |
| `undeadExposureHediff` | `HediffDef` | `null` | Exposure hediff for undead pawns. |
| `arcaneDmgBonusAtFull` | `float` | `0` | Spell damage offset at 100% concentration. |
| `manaRegenBonusAtFull` | `float` | `0` | Mana regen multiplier offset at 100% concentration. |
| `healsUndead` | `bool` | `false` | Heals undead instead of harming them. |
| `blessesNatureAndHealing` | `bool` | `false` | Boosts nearby plant growth and wound healing. |
| `volatileOverload` | `bool` | `false` | Aggravates Mana Allergy / accelerates Arcane Overload. |
| `empowersDarkDisciplines` | `bool` | `false` | Empowers Blood / Warlock / Shadow / Chaos disciplines. |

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
Attach to a grenade/projectile `ThingDef` using `Projectile_AetherSilenceGrenade` (and `DamageWorker_AetherSilenceBlast` for 0 HP physical damage while keeping AI targeting active). Fires `RWoMEvents.AetherSilenceDetonated` on detonation.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `isVoidCollapse` | `bool` | `false` | `false` = Necrotic silence cloud; `true` = Void vacuum collapse (Antimagic Clarity for non-gifted, Void Dread for others). |
| `cloudRadius` | `float` | `3.7` | Radius of the silence/miasma blast in cells. |
| `muteSeverity` | `float` | `0.85` | Applied Aether Mute severity. |
| `manaBurnFraction` | `float` | `0.28` | Fraction of target mana burned on hit. |

```xml
<modExtensions>
  <li Class="TorannMagic.AetherFlow.AetherSilenceGrenadeExtension">
    <isVoidCollapse>true</isVoidCollapse>
    <cloudRadius>4.2</cloudRadius>
    <muteSeverity>0.90</muteSeverity>
    <manaBurnFraction>0.35</manaBurnFraction>
  </li>
</modExtensions>
```

### `TorannMagic.AetherFlow.AetherShellModExtension`
Attach to mortar shell / projectile `ThingDef`s to inject a dissolved impurity cloud into the local Aether Flow simulation on detonation.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `impuritySlot` | `int` | `0` | Impurity channel (`0..3`). |
| `cloudRadius` | `float` | `4.2` | Cloud radius in cells. |
| `centerConcentration` | `float` | `0.88` | Concentration at impact center. |

---

## 3. Classes, Abilities & Factions (`TorannMagic.dll`)

### `TorannMagic.DefModExtension_LearnAbilityRequiredTraits`
Attach to a `ThingDef` (e.g. a skill book / scroll) or ability Def to require any/all listed traits before learning.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `traits` | `List<TraitDef>` | `null` | Required `TraitDef` entries. |

### `TorannMagic.TMDefs.DefModExtension_SpiritTraitPolicy`
Attach to a `TraitDef` to override how Spirit Possession projects or excludes that trait.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `transfersOnPossession` | `bool` | `false` | Forces mental trait projection onto the possessed host. |
| `bodyBound` | `bool` | `false` | Keeps the trait bound to the physical body. |
| `neverTransfer` | `bool` | `false` | Excludes the trait from transfer completely. |

```xml
<modExtensions>
  <li Class="TorannMagic.TMDefs.DefModExtension_SpiritTraitPolicy">
    <transfersOnPossession>true</transfersOnPossession>
  </li>
</modExtensions>
```

### `TorannMagic.ClassProgression.WeatherMageCompatibility`
Attach to a `WeatherDef` so Weather Mage spells can disperse or shorten modded weather / fallout.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `canDisperse` | `bool` | `false` | Allows dispersing this weather (when not forced). |
| `canShortenFallout` | `bool` | `false` | Allows shortening fallout-like duration. |

### `TorannMagic.Factions.FactionClassRole`
Attach to a `PawnKindDef` to assign a progression discipline profile to spawned faction pawns.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `profileId` | `string` | `null` | Progression profile ID (e.g. `rwom.fire`). |
| `hybrid` | `bool` | `false` | Marks the pawn role as eligible for hybrid assignment. |

---

## 4. Enchantments, Branding & Crafting (`TorannMagic.dll`)

### `TorannMagic.TMDefs.DefModExtension_TraitEnchantments`
Attach to a `TraitDef` to grant magic/might stat bonuses. All fields are `float` defaulting to `0`:
- Magic: `maxMP`, `mpRegenRate`, `magicCooldown`, `mpCost`, `arcaneDmg`
- Might: `maxSP`, `spRegenRate`, `mightCooldown`, `spCost`, `combatDmg`
- Shared: `xpGain`, `arcaneRes`

### `TorannMagic.TMDefs.DefModExtension_HediffEnchantments`
Attach to a `HediffDef` to grant severity-banded bonuses via `stages` (`List<HediffEnchantment>`). Each `HediffEnchantment` has `minSeverity` (`float`), `maxSeverity` (`float`), and `enchantments` (`DefModExtension_TraitEnchantments`).

```xml
<modExtensions>
  <li Class="TorannMagic.TMDefs.DefModExtension_HediffEnchantments">
    <stages>
      <li>
        <minSeverity>0.1</minSeverity>
        <maxSeverity>1.0</maxSeverity>
        <enchantments>
          <arcaneDmg>0.10</arcaneDmg>
          <mpRegenRate>0.05</mpRegenRate>
        </enchantments>
      </li>
    </stages>
  </li>
</modExtensions>
```

### `TorannMagic.BrandTargetsExtension`
Attach to a brand's `TMAbilityDef` to restrict Battle Branding target eligibility.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `magicUsersOnly` | `bool` | `false` | Only target magic users (or races listed in `alsoRaces`). |
| `alsoRaces` | `List<ThingDef>` | `null` | Additional allowed race `ThingDef`s even if not magic users. |

### `TorannMagic.Golems.Extended.MeleeBrandExtension`
Attach to the Melee Brand `HediffDef` so add-ons can append extra boosted stats (e.g., parry) with individual caps.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `stats` | `List<MeleeBrandStat>` | empty list | Entries with `stat` (`StatDef`) and `cap` (`float`, default `9999`). |

### `TorannMagic.SpellItems.SpellItemRecipeRequirement`
Attach to an explicit spell-item `RecipeDef` to require knowing a spell family before crafting.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `requiredSpell` | `TMAbilityDef` | `null` | Any learned rank in the family containing this `TMAbilityDef` unlocks the recipe. |

### `TorannMagic.TM_CircleMaterialExtension`
Attach to a stuff/material `ThingDef` to mark it as providing the Jade spell-success bonus in magic circles without altering the material itself.

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `jadeSpellSuccess` | `bool` | `false` | Grants the Jade-equivalent circle spell success bonus. |

---

## 5. Golems (`TorannMagic.dll`, `TorannMagic.Golems.Extended`)

| Extension class | Target Def | Fields & defaults |
| --- | --- | --- |
| `GolemRoleExtension` | Race `ThingDef` or `PawnKindDef` | `support` (`bool = false`: skips golemancer fight stances); `peaceful` (`bool = false`: never attacks unprovoked, still fights back in melee & obeys orders). |
| `GolemRuneExtension` | `RecipeDef` | `hediff` (`HediffDef = null`, `null` for scour); `scour` (`bool = false`); `slot` (`Torso \| Arm \| Leg`, default `Torso`); `slotIndex` (`int = -1`, scour: `0` left/first, `1` right/second); `needsGolemEnergy` (`bool = false`). |
| `GolemUpgradeGroupExtension` | `TM_GolemUpgradeDef` | `group` (`string`): only one upgrade per group can be installed on a golem. |
| `GolemRestIdleDefaults` | Golem Def | `threatRange` (`float = 0`); `followsMaster` (`bool = true`); `followsMasterDrafted` (`bool = true`). Starts the golem with "rest when idle" enabled. |
| `GolemEnergyCoreDropExtension` | Non-player golem race `ThingDef` | Marker extension (no fields): drops `TM_GolemEnergyCore` when killed. |
| `CarrierExtension` | Race `ThingDef` | `massCapacity` (`float = 0`). Current implementation treats `> 0` as enabled and applies `ExtendedSettings.crabCaravanCapacity` (returns `0` when carrying a Crab Pylon). |
| `SphereGemExtension` | Gem stuff `ThingDef` | `element` (`string`): starting element when a Magic Sphere is crafted from this material. |
| `SphereAttuneExtension` | Attunement `RecipeDef` | `element` (`string`): element applied to the dormant Magic Sphere on completion. |

---

## 6. Other Custom `Def` Types & Integrations

- **Main mod custom `Def`s:** `TMAbilityDef`, `TMBridgeAbilityDef`, `ClassDisciplineDef`, `TM_CustomClassDef`, `TM_CustomPowerDef`, `TM_CustomDef`, `TM_AutocastConditionDef`, `MagicRecipeDef`, `BestiaryFamilyDef`, `TM_GolemDef`, `TM_GolemAbilityDef`, `TM_GolemUpgradeDef`, `TM_GolemItemRecipeDef`, `TM_ElementalAspectDef`, `TM_VfxDef`, `TM_VfxElementDef`.
- **RWoM Integrations (`TorannMagic.Integrations.dll`):**
  - `JewelryRecipeExtension` (marker extension for Jewelry bill migration).
  - `PermitDeliveryChoices` (Royalty `SecretCachePermit` delivery configuration).
