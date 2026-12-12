# TorannMagic.Core SDK v2 (`huginn.rwom.core`)

Lightweight, zero-RWoM-dependency interoperability contract for **A RimWorld of Magic 1.7**.
Add-ons, UI mods, and compatibility packages can reference `TorannMagic.Core.dll` without taking a binary dependency on `TorannMagic.dll`.

## 1. Unified Pawn Resources (`TMResource`)
Queries, debits, and credits both `Need`-backed (`TM_Mana`, `TM_Stamina`) and `Hediff`/Spirit-backed RWoM energies (`TM_ChiHD`, `TM_BloodHD`, `TM_PsionicHD`, `TM_HateHD`, `TM_LightCapacitanceHD`, `TM_ApothecaryHerbsHD`, `TM_Spirit`), plus custom third-party resources:

```csharp
if (TMResource.TryGetLevel(pawn, TMResource.Chi, out float cur, out float max))
{
    if (TMResource.TryConsume(pawn, TMResource.Chi, 15f))
    {
        // Execute custom monk technique
    }
}

// Enumerate all active RWoM / add-on resources on a pawn (for RimHUD / Numbers / custom UIs):
foreach (var (resourceId, current, maximum) in TMResource.GetAllResources(pawn)) { ... }

// Register a custom add-on resource provider:
TMResource.RegisterProvider("myaddon.fury", QueryFury, MutateFury, new[] { "MyAddon_Fury" });
```

## 2. Lifecycle Event Bus (`RWoMEvents`)
Exception-isolated events raised on the main game thread:
- `RWoMEvents.SpellCast` (`SpellCastEvent(Caster, AbilityDef, Target, ResourceId, ResourceCost)`)
- `RWoMEvents.ClassChanged` (`ClassChangedEvent(Pawn, ClassId, Kind, OldStage, NewStage)`)
- `RWoMEvents.AtlasNodeChanged` (`AtlasNodeChangedEvent(NodeId, OldLevel, NewLevel, EssenceSpent)`)

## 3. Discipline & Spell Knowledge Inspection (`PawnDisciplines`, `PawnSpellKnowledge`, `AbilityCore`)
- `PawnDisciplines.TryRead(pawn, out var disciplines)`: reads active Classic / Progression 2.0 disciplines and `DisciplineStage` (`Foundation`, `Adept`, `Master`, `Ascended`).
- `PawnSpellKnowledge.Read(pawn, spellId, out var record)`: non-mutating snapshot of learned state, tier, `Power`/`Efficiency`/`Versatility` ranks, and autocast flag.
- `AbilityCore.Register(spellId, def)` / `AbilityCore.TryResolve(spellId, out var def)`: stable cross-reload `spellId` registry (`SpellIdentityExtension`).

## 4. Cast Admission & External Cast Ownership (`AbilityCasting`, `CastOwnership`)
- `AbilityCasting.Check(verb, target, CastMode.Automatic)`: validates whether an RWoM ability verb can fire manually or via external autocast.
- `CastOwnership.Register(providerId, pawn => ...)`: prevents RWoM's automatic caster from interrupting custom channelled jobs or external casting sequences.

## 5. Colony Atlas Satellite Clusters (`TorannMagic.Core.Atlas.AtlasClusterBuilder`)
Dynamically attaches custom satellite node clusters to the Colony Atlas graph with multi-level upgrade scaling (`Minor: 6`, `Notable: 5`, `Keystone: 4`):

```csharp
AtlasClusterBuilder.Create("mymod_cluster", "MyMod_ClusterKey", "Astral Spire", "My Mod",
        AtlasAnchorBranch.Arcane, new Color(0.5f, 0.8f, 1f))
    .AddNode("gate", AtlasClusterNodeTier.Minor, null, "Astral Lens", 0f, 0f, baseCost: 1,
        statMods: new[] { new AtlasExternalStatMod("ResearchSpeed", 0.04f) })
    .Register();
```
