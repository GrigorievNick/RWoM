# Public API for add-on authors

Build against RimWorld 1.7, .NET 10, the game's `Assembly-CSharp.dll`, `UnityStubs.dll`, and the installed `TorannMagic.Core.dll`. Use the same game assemblies as your players. Set `Private=false` for game and Core references, and ship your own assembly only. Code that directly uses these types requires Core at runtime.

```xml
<!-- Inside modDependencies in your About.xml -->
<li><packageId>huginn.rwom.core</packageId><displayName>RWoM Core (Ability Framework)</displayName></li>
```

```xml
<!-- Inside ItemGroup; set RWoMCoreDir to the installed Core mod directory -->
<Reference Include="TorannMagic.Core" HintPath="$(RWoMCoreDir)/Assemblies/TorannMagic.Core.dll" Private="false" />
```

## API overview

All public contracts in `TorannMagic.Core.dll` live in three namespaces:

| Namespace | Types | Purpose |
| --- | --- | --- |
| `TorannMagic.Core` | `AbilityCore`, `SpellIdentityExtension` | Stable spell IDs and `Def` lookup |
| `TorannMagic.Core` | `TMResource`, `ResourceQueryDelegate`, `ResourceMutateDelegate` | Unified pawn resources (needs, hediff energies, custom providers) |
| `TorannMagic.Core` | `PawnSpellKnowledge`, `KnowledgeStatus`, `SpellKnowledgeSnapshot` | Read-only learned spell ranks and autocast preferences |
| `TorannMagic.Core` | `PawnDisciplines`, `DisciplineKind`, `DisciplineStage`, `DisciplineSnapshot` | Read-only class / discipline paths, hybrids, and stages |
| `TorannMagic.Core` | `AbilityCasting`, `CastMode`, `CastAdmission` | Read-only manual / automatic cast eligibility checks |
| `TorannMagic.Core` | `CastOwnership` | Core-only registry allowing add-ons to claim active casting |
| `TorannMagic.Core` | `RWoMEvents`, `SpellCastEvent`, `ClassChangedEvent`, `AtlasNodeChangedEvent`, `AetherSilenceDetonatedEvent` | Exception-isolated lifecycle event bus |
| `TorannMagic.AetherFlow` | `IAetherPipeConsumer` | Extension point for buildings consuming fluid from aether pipes |
| `TorannMagic.Core.Atlas` | `AtlasClusterBuilder`, `AtlasClusterRegistry`, `AtlasClusterSpec`, `AtlasClusterNodeSpec`, `AtlasExternalStatMod`, `AtlasCustomEffectMod`, enums | Colony Atlas satellite sub-constellations and runtime queries |

---

## 1. Spell lookup (`AbilityCore`, `SpellIdentityExtension`)

Namespace: `TorannMagic.Core`

`SpellIdentityExtension` is a `DefModExtension` authored directly in spell Def XML so identity survives `defName` renames and `DefDatabase` rebuilds:

```xml
<modExtensions>
  <li Class="TorannMagic.Core.SpellIdentityExtension">
    <spellId>myaddon.glassward</spellId>
    <domain>Magic</domain> <!-- optional: "Magic" or "Might" -->
    <tier>0</tier>         <!-- >= 0; 0 = base, 1..N = level variants -->
  </li>
</modExtensions>
```

`ConfigErrors()` validates that `spellId` is non-blank, `tier >= 0`, and `domain` (if set) is `"Magic"` or `"Might"`.

### Public members of `AbilityCore`

| Member | Behavior |
| --- | --- |
| `IReadOnlyDictionary<string, Def> Registry` | Read-only view of indexed IDs (`StringComparer.Ordinal`). Re-acquire after a Def reload. |
| `bool TryResolve(string spellId, out Def def)` | Exact case-sensitive lookup. Returns `false` for blank or missing IDs. |
| `Def Resolve(string spellId)` | Returns the `Def` or `null` if missing. |
| `void Register(string spellId, Def def)` | Adds a runtime alias. Prefer XML for published identities. Non-matching declared IDs are kept as aliases by `(Type, defName)` across reloads. |
| `void Invalidate()` | Drops the cached index so the next lookup rebuilds XML identities and rebinds aliases. Use only when managing a Def reload, never per tick. |

Call on the game thread after Def loading. Declared XML IDs are indexed before runtime aliases during a rebuild. On a conflict, the first accepted binding is kept and a one-time warning (`Log.WarningOnce`) names the ID and competing `defName`s. Registering the same `Def` instance twice is harmless. The `domain` and `tier` fields are metadata only; the resolver maps one ID to one `Def` (there is no composite family-and-tier lookup). The main mod also registers convention IDs derived from Def names, but explicit namespaced XML IDs are recommended for published add-ons.

---

## 2. Pawn resources (`TMResource`)

Namespace: `TorannMagic.Core`

`TMResource` provides a unified API for querying and modifying pawn energies without referencing RWoM-internal `Need` or `Hediff` subclasses.

### Built-in resource ID constants

| Constant | Value | Host backing |
| --- | --- | --- |
| `TMResource.Mana` | `"TM_Mana"` | Native `Need` |
| `TMResource.Stamina` | `"TM_Stamina"` | Native `Need` |
| `TMResource.Spirit` | `"TM_Spirit"` | Spirit `Need` (host also accepts `"TM_SpiritND"` / `"TM_SpiritPossessorHD"`) |
| `TMResource.Chi` | `"TM_ChiHD"` | Hediff (`HediffComp_Chi.maxSev` / `MaxSeverity`, fallback `100`) |
| `TMResource.Blood` | `"TM_BloodHD"` | Hediff (`100` + `TM_Artifact_BloodBoostHD`) |
| `TMResource.Psionic` | `"TM_PsionicHD"` | Hediff (`100` + `TM_Artifact_PsionicBoostHD`) |
| `TMResource.Hate` | `"TM_HateHD"` | Hediff (`TM_HateHD` / `TM_HateHD_I..V`; `100` + `TM_Artifact_HateBoostHD`) |
| `TMResource.Light` | `"TM_LightCapacitanceHD"` | `HediffComp_LightCapacitance` (`LightEnergy` / `LightEnergyMax`) |
| `TMResource.Herbs` | `"TM_ApothecaryHerbsHD"` | Generic `HediffDef` fallback when present on the pawn |

Other `HediffDef` names passed to `TryGetLevel` / `TryConsume` / `TryAdd` fall back in the host to `HediffWithCompsExtra` (`Severity` / `MaxSeverity`) or standard `Hediff` (`maxSeverity` if `< 1e6`, else `100`).

> **Note:** When mutating hediff-based resources other than `TM_LightCapacitanceHD` and `TM_Spirit`, the host clamps the minimum severity to `0.001f` (not `0f`) so the resource hediff stays attached to the pawn. `TM_Spirit` and `TM_LightCapacitanceHD` clamp to `[0, max]`.

### Delegates and public members

```csharp
public delegate bool ResourceQueryDelegate(Pawn pawn, string resourceId, out float current, out float max);
public delegate bool ResourceMutateDelegate(Pawn pawn, string resourceId, float delta);
```

| Member | Behavior |
| --- | --- |
| `Need FindNeed(Pawn pawn, string resourceDefName)` | Returns the native `Need` by `NeedDef` name, or `null`. |
| `bool TryGetLevel(Pawn pawn, string resourceDefName, out float current, out float max)` | Resolution order: native `Need` → RWoM host (`HostQuery`) → registered custom providers. Non-finite values are normalized to `0f`. |
| `bool TryConsume(Pawn pawn, string resourceDefName, float amount)` | Rejects null pawn, blank ID, negative, or non-finite `amount`. Checks balance and deducts on success. `amount == 0f` is a valid no-op for a present resource. |
| `void TryAdd(Pawn pawn, string resourceDefName, float amount)` | Rejects null pawn, blank ID, non-positive, or non-finite `amount`. Credits the first matching backing (native `Need` → host → custom provider). |
| `IReadOnlyList<(string ResourceId, float Current, float Max)> GetAllResources(Pawn pawn)` | Queries all 9 built-in IDs plus any IDs registered via `RegisterProvider(..., resourceIds: ...)`, returning entries with `max > 0f`. |
| `bool IsMagicUser(Pawn pawn)` | True if the pawn has the `TM_Mana` need. Does not prove class membership. |
| `bool IsMightUser(Pawn pawn)` | True if the pawn has the `TM_Stamina` need. Does not prove class membership. |
| `bool RegisterProvider(string providerId, ResourceQueryDelegate query, ResourceMutateDelegate mutate = null, IEnumerable<string> resourceIds = null)` | Registers (or replaces by `providerId`) a custom resource provider using a thread-safe copy-on-write snapshot. `resourceIds` adds IDs to `GetAllResources`. |
| `bool UnregisterProvider(string providerId)` | Removes a custom provider by ID. Returns `true` if removed. |

Provider and host exceptions are caught, logged once (`Log.ErrorOnce`), and isolated so other resources keep working. Note that `TryConsume` / `TryAdd` stop and return `false` / return immediately if the matching host or provider throws.

```csharp
using TorannMagic.Core;
using Verse;

public static class GlassWard
{
    public static bool CanOffer(Pawn pawn)
    {
        return AbilityCore.TryResolve("myaddon.glassward", out _)
            && TMResource.TryGetLevel(pawn, TMResource.Mana, out float mana, out float max)
            && max > 0f && mana >= max * 0.10f;
    }
}
```

Use the returned `max` for percentage math rather than assuming a fixed UI scale (e.g., 100). Read-only eligibility checks must not consume resources. For an add-on-owned action, charge at its single authoritative commit point; if RWoM's cast already charges the pawn, leave payment to RWoM.

---

## 3. Reading a pawn's spell knowledge (`PawnSpellKnowledge`)

Namespace: `TorannMagic.Core`

Call `PawnSpellKnowledge.Read(pawn, spellId, out var snapshot)` on the game thread after startup. Supply the exact ID stored for the spell. The returned `SpellKnowledgeSnapshot` is an immutable `readonly record struct` copy; query again after training or load. Reading never grants a spell, starts migration, or spends resources.

Fields of `SpellKnowledgeSnapshot`: `SpellId`, `Learned`, `Tier`, `Power`, `Efficiency`, `Versatility`, `Autocast`.

| `KnowledgeStatus` | Meaning and handling |
| --- | --- |
| `InvalidRequest` | Null pawn or blank ID. Correct the input. |
| `ProviderUnavailable` | Core alone, older host, or host startup still pending. Disable the knowledge-dependent feature. |
| `PendingImport` | The pawn awaits its first import or post-load reconciliation. Wait for a normal pawn tick before showing ranks. |
| `NoRecord` | No knowledge component or no entry for this ID in the ready store. |
| `MissingDefinition` | A saved entry exists but its `Def` is absent. The snapshot is valid; show it as dormant and preserve its ID. |
| `Available` | Both the record and `Def` exist. Check `Learned` independently. |

Only `Available` and `MissingDefinition` supply meaningful snapshots. `Autocast` records a preference; it does not authorize a cast. The query works with class progression beta off. Never write the snapshot back to Scribe.

```csharp
var status = PawnSpellKnowledge.Read(pawn, "myaddon.glassward", out var spell);
if (status == KnowledgeStatus.Available && spell.Learned)
    return $"Tier {spell.Tier}, power {spell.Power}";
if (status == KnowledgeStatus.MissingDefinition)
    return "Remembered spell (content unavailable)";
if (status == KnowledgeStatus.PendingImport)
    return "Waiting for pawn data";
return "No displayable spell";
```

---

## 4. Disciplines, hybrid characters & classic add-ons (`PawnDisciplines`)

Namespace: `TorannMagic.Core`

```csharp
[Flags]
public enum DisciplineKind { None = 0, Magic = 1, Might = 2 }
public enum DisciplineStage { Classic = 0, Foundation = 1, Adept = 2, Master = 3, Ascended = 4 }
public readonly record struct DisciplineSnapshot(string Id, DisciplineKind Kind, DisciplineStage Stage);
```

Call `PawnDisciplines.TryRead(pawn, out IReadOnlyList<DisciplineSnapshot> disciplines)` after startup on the game thread. `false` indicates an absent provider or null pawn. `true` with zero rows means the query ran and found no active disciplines. Rows are immutable copies detached from future progression.

- Native progression uses saved profile IDs (for example `rwom.fire` and `rwom.ice`) and `Foundation`, `Adept`, `Master`, or `Ascended`. A hybrid returns a separate row per discipline and can have different stages.
- A classic character matching a discipline definition has its profile ID and stage `Classic`.
- Registered custom classes (including Kure) identify the exact trait and degree, e.g. `legacy.TM_Pridestalker.4`.
- `Kind` is a `[Flags]` enum; a single row can carry both `Magic` and `Might`.
- With progression disabled, inactive saved foundations are not reported. Reading never enrolls a character.

---

## 5. Cast eligibility queries (`AbilityCasting`)

Namespace: `TorannMagic.Core`

```csharp
public enum CastMode { Manual, Automatic }
public enum CastAdmission
{
    Allowed, ProviderUnavailable, UnsupportedAbility, InvalidRequest, OffMap, Busy,
    ViolenceDisabled, CasterRestricted, InvalidTarget, AutomaticCastDenied, AbilityNotReady
}
```

Call `AbilityCasting.Check(verb, target, CastMode.Manual)` or `CastMode.Automatic` with the actual RWoM casting `Verb`. Only `Allowed` is positive. `UnsupportedAbility` means a foreign or unsupported verb—leave its decision to its owner. `ProviderUnavailable` indicates missing host integration.

The query does not create a job, pay costs, start a cast, or alter the queue. It consults the owning ability's eligibility and targeting checks; custom implementations must keep those checks safe for previews. Automatic checks include RWoM combat policy and `CastOwnership.IsCasting`. Always recheck at the actual execution point; a positive preview is not a reservation.

---

## 6. External cast ownership (`CastOwnership`, Core-only)

Namespace: `TorannMagic.Core`

Allows third-party mods and adapters (such as VEF / VPE in `RWoM Integrations`) to prevent RWoM's automatic casting from interrupting an active external cast, without Core depending on vendor assemblies.

| Member | Behavior |
| --- | --- |
| `bool Register(string id, Func<Pawn, bool> provider)` | Installs a read-only ownership probe under a unique ID (e.g. `myaddon.cast-owner`). Returns `false` for invalid arguments or an already-registered ID; never overwrites another provider. |
| `bool Unregister(string id, Func<Pawn, bool> provider)` | Removes only the matching callback delegate. Keep the delegate reference if you need to unregister. |
| `bool IsCasting(Pawn pawn)` | Returns `true` if any registered provider owns the pawn's active cast; `false` for `null` pawn or no providers. |

All calls are game-thread-only. Probes must be fast, side-effect-free, inspect the actual active job/stance (not a stale flag), never retain pawn/map references globally, and never call `Register`/`Unregister` during a query. If a provider throws, Core logs once and returns `true` (busy) so automatic casting will not interrupt an uncertain owner. Works with Core alone.

---

## 7. Lifecycle event bus (`RWoMEvents`)

Namespace: `TorannMagic.Core`

Exception-isolated static events raised by the main mod (and optional integrations). Every subscriber in `GetInvocationList()` is invoked inside its own `try/catch`; a failing listener logs once (`Log.ErrorOnce`) without blocking other listeners.

### Event payloads

```csharp
public readonly record struct SpellCastEvent(
    Pawn Caster,
    Def AbilityDef,
    LocalTargetInfo Target,
    string ResourceId,
    float ResourceCost);

public readonly record struct ClassChangedEvent(
    Pawn Pawn,
    string ClassId,
    DisciplineKind Kind,
    DisciplineStage OldStage,
    DisciplineStage NewStage);

public readonly record struct AtlasNodeChangedEvent(
    string NodeId,
    int OldLevel,
    int NewLevel,
    int EssenceSpent);

public readonly record struct AetherSilenceDetonatedEvent(
    Map Map,
    IntVec3 Center,
    bool IsVoidCollapse,
    float Radius,
    float MuteSeverity,
    float ManaBurnFraction,
    int SilencedCount,
    IReadOnlyList<Pawn> AffectedPawns);
```

### Events and raise helpers

| Event | Raise method | Host source & validation |
| --- | --- | --- |
| `SpellCast` | `RaiseSpellCast(Pawn caster, Def abilityDef, LocalTargetInfo target, string resourceId, float resourceCost)` | Raised from `MagicAbility` and `MightAbility` via `CoreBridge`. Ignores null `caster`/`abilityDef`. Normalizes null `resourceId` to `""` and non-finite `resourceCost` to `0f`. |
| `ClassChanged` | `RaiseClassChanged(Pawn pawn, string classId, int kind, int oldStage, int newStage)` | Raised from `CompClassProgression` via `CoreBridge`. Ignores null `pawn` or empty `classId`. Masks `kind` to `Magic \| Might` and defaults unknown stages to `Classic`. |
| `AtlasNodeChanged` | `RaiseAtlasNodeChanged(string nodeId, int oldLevel, int newLevel, int essenceSpent)` | Raised from `GameComponent_ColonyAtlas` via `CoreBridge` on unlock/upgrade. Ignores empty `nodeId`. |
| `AetherSilenceDetonated` | `RaiseAetherSilenceDetonated(Map map, IntVec3 center, bool isVoidCollapse, float radius, float muteSeverity, float manaBurnFraction, int silencedCount, IReadOnlyList<Pawn> affectedPawns)` | Raised directly from `AetherTacticalCombatSystem` whenever an Aether Silence or Void Collapse grenade detonates. Ignores null `map`. Normalizes non-finite floats to `0f` and null `affectedPawns` to `Array.Empty<Pawn>()`. |

```csharp
using TorannMagic.Core;
using Verse;

public static class SilenceTracker
{
    public static void Init()
    {
        RWoMEvents.AetherSilenceDetonated += OnSilenceDetonated;
    }

    private static void OnSilenceDetonated(AetherSilenceDetonatedEvent ev)
    {
        if (ev.Map == null || ev.SilencedCount == 0) return;
        // Read ev.Center, ev.IsVoidCollapse, ev.Radius, ev.MuteSeverity,
        // ev.ManaBurnFraction, and ev.AffectedPawns (do not retain Pawn/Map refs globally).
    }
}
```

Keep listeners fast, non-reentrant, and safe against unloading/reloading. Do not cache `Pawn` or `Map` instances in static fields.

---

## 8. Aether pipe consumer contract (`IAetherPipeConsumer`)

Namespace: `TorannMagic.AetherFlow`

`IAetherPipeConsumer` lives in `TorannMagic.Core.dll` so add-ons can build pipe-powered buildings while depending on Core only. `TorannMagic.dll` forwards the type via `[TypeForwardedTo]` for backward compatibility with previously compiled add-ons.

```csharp
namespace TorannMagic.AetherFlow
{
    public interface IAetherPipeConsumer
    {
        bool CanAcceptFromPipe { get; }
        float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits);
    }
}
```

### Impurity slot values

| `impuritySlot` | Fluid | Default Def name |
| --- | --- | --- |
| `-1` | Pure Mana | *(none — pure aether)* |
| `0` | Necrotic Miasma | `TM_Impurity_NecroticMiasma` |
| `1` | Wild Aether | `TM_Impurity_WildSurge` |
| `2` | Anima Grace | `TM_Impurity_AnimaGrace` |
| `3` | Void Haze | `TM_Impurity_VoidHaze` |

### Host integration & contract

- Implement `IAetherPipeConsumer` on a `ThingComp` attached to your building. `MapComponent_AetherFlow` automatically scans `building.AllComps` when buildings spawn/despawn and registers them into the pipe network graph.
- When an `AetherPipeNetwork` pushes pressurized fluid, delivery priority is:
  **Turrets → Colony Hearts (Pure Mana only) → Crystallizers → External `IAetherPipeConsumer`s → Reservoirs → open Pump Outlets**.
- Return the **exact** number of pipe units accepted (clamped to `[0, offeredPipeUnits]`). Return `0f` if the consumer cannot accept that `impuritySlot` or its buffer is full.
- `CanAcceptFromPipe` should be cheap and side-effect-free (check `parent.Spawned`, `!parent.IsBrokenDown()`, buffer space, enabled state, etc.).
- Because `MapComponent_AetherFlow` skips the sender itself via `(ext as ThingComp)?.parent == sender`, implement the interface directly on a `ThingComp` subclass.

```csharp
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

public sealed class CompMyAetherLamp : ThingComp, IAetherPipeConsumer
{
    private float storedUnits;
    private const float Capacity = 40f;

    public bool CanAcceptFromPipe =>
        parent != null && parent.Spawned && !parent.IsBrokenDown() && storedUnits < Capacity - 0.01f;

    public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
    {
        if (!CanAcceptFromPipe || impuritySlot != -1 || offeredPipeUnits <= 0.0001f)
            return 0f;

        float taken = Mathf.Min(offeredPipeUnits, Capacity - storedUnits);
        storedUnits += taken;
        return taken;
    }
}
```

---

## 9. Colony Atlas satellite clusters (`TorannMagic.Core.Atlas`)

Namespace: `TorannMagic.Core.Atlas`

Allows third-party mods and `RWoM Integrations` to register satellite sub-constellations on the outer rim of the Colony Atlas and query unlock/bonus state using only `TorannMagic.Core.dll`.

### Enums

| Enum | Values |
| --- | --- |
| `AtlasAnchorBranch` | `Warfare = 0`, `Craft = 1`, `Arcane = 2`, `Vitality = 3`, `Nature = 4`, `Medicine = 5` |
| `AtlasClusterNodeTier` | `Minor = 1`, `Notable = 2`, `Keystone = 3` |
| `AtlasClusterAccessMode` | `AnchoredToBranch = 0` (tethered to parent branch rim), `Standalone = 1` (independent neighboring core; optionally gated by `CanAccess`) |
| `AtlasExternalStatMode` | `FactorAdd = 0` (`*= 1 + v`), `FactorInverse = 1` (`/= 1 + v`), `OffsetAdd = 2` (`+= v`), `OffsetSubtract = 3` (`-= v`) |
| `AtlasExternalStatTarget` | `Colonists = 0`, `TamedAnimals = 1`, `ColonistsAndTamedAnimals = 2` |

### Data types

- `AtlasExternalStatMod(string statDefName, float value, AtlasExternalStatMode mode = FactorAdd, AtlasExternalStatTarget target = Colonists, string labelKey = null, string fallbackLabel = null, bool isFlat = false)`
- `AtlasCustomEffectMod(string effectId, float value, string labelKey = null, string fallbackLabel = null, bool isFlat = false)`
- `AtlasClusterNodeSpec`: `LocalId`, `Tier`, `LabelKey`, `FallbackLabel`, `LocalOffset` (`Vector2(radialOut, tangential)`, automatically rotated to the cluster's orbital angle), `Cost` (`>= 1`), `StatModifiers`, `CustomModifiers`.
- `AtlasClusterSpec`: `Id`, `LabelKey`, `FallbackLabel`, `SourceModName`, `AnchorBranch`, `AccentColor`, `AccessMode`, `CanAccess`, `LockedReasonKey`, `LockedReasonFallback`, `EntryLocalId`, `Nodes`, `Links`, `FullNodeId(localId)` (`$"ext_{Id}_{localId}"`), `IsAccessAllowed()`.

### `AtlasClusterBuilder` (fluent builder)

- `AtlasClusterBuilder.Create(id, labelKey, fallbackLabel, sourceModName, anchorBranch, accentColor)`
- `.SetEntry(localId)`
- `.WithAccessMode(AtlasClusterAccessMode mode)`
- `.AsStandalone(Func<bool> canAccess = null, string lockedReasonKey = null, string lockedReasonFallback = null)`
- `.AddNode(localId, tier, labelKey, fallbackLabel, radialOut, tangential, cost, statMods = null, customMods = null)` — first added node becomes `EntryLocalId` unless set explicitly.
- `.Link(fromLocalId, toLocalId)`
- `.Build()` — returns `AtlasClusterSpec` without registering.
- `.Register()` — registers into `AtlasClusterRegistry` and returns `AtlasClusterSpec`.

### `AtlasClusterRegistry`

| Member | Behavior |
| --- | --- |
| `int Version` | Incremented on every register/unregister. |
| `IReadOnlyList<AtlasClusterSpec> Clusters` | Registered satellite clusters. |
| `event Action OnClustersChanged` | Fired on register/unregister (exception-logged). |
| `event Action OnAtlasStateChanged` | Fired when host calls `NotifyAtlasStateChanged()` (new/loaded game, node unlock/upgrade/reset, etc.). |
| `Func<string, bool> NodeUnlockedProvider` | Wired by `GameComponent_ColonyAtlas`; respects Heart System dormancy when enforced. |
| `Func<string, float> CustomBonusProvider` | Wired by `GameComponent_ColonyAtlas` (`GetCustomBonus(effectId)`). |
| `void RegisterCluster(AtlasClusterSpec spec)` | Registers or replaces a cluster with matching `Id` (ignores null spec, blank `Id`, or empty `Nodes`). |
| `bool UnregisterCluster(string clusterId)` | Removes a cluster by `Id`. |
| `AtlasClusterSpec GetCluster(string clusterId)` | Lookup by `Id`, or `null`. |
| `bool IsNodeUnlocked(string fullNodeId)` | Queries `NodeUnlockedProvider` (false if unset). |
| `bool IsClusterNodeUnlocked(string clusterId, string localId)` | Helper calling `IsNodeUnlocked($"ext_{clusterId}_{localId}")`. |
| `float GetCustomBonus(string effectId)` | Queries `CustomBonusProvider` (`0f` if unset). |
| `void NotifyAtlasStateChanged()` | Invokes `OnAtlasStateChanged` (exception-logged). |

```csharp
using TorannMagic.Core.Atlas;
using UnityEngine;

AtlasClusterBuilder.Create(
        id: "myaddon_star",
        labelKey: "MyAddon_Atlas_Title",
        fallbackLabel: "Glass Star",
        sourceModName: "My Add-on",
        anchorBranch: AtlasAnchorBranch.Arcane,
        accentColor: new Color(0.45f, 0.85f, 1f))
    .AsStandalone()
    .AddNode("gate", AtlasClusterNodeTier.Minor, "MyAddon_Atlas_Gate", "Shard Gate", 0f, 0f, 1,
        statMods: new[] { new AtlasExternalStatMod("ResearchSpeed", 0.05f, AtlasExternalStatMode.FactorAdd) })
    .AddNode("key", AtlasClusterNodeTier.Keystone, "MyAddon_Atlas_Key", "Prism Core", 140f, 0f, 4,
        customMods: new[] { new AtlasCustomEffectMod("myaddon.prism_bonus", 0.15f, fallbackLabel: "Prism power") })
    .Link("gate", "key")
    .Register();

// Later at runtime:
bool unlocked = AtlasClusterRegistry.IsClusterNodeUnlocked("myaddon_star", "key");
float bonus = AtlasClusterRegistry.GetCustomBonus("myaddon.prism_bonus");
```

Use a unique, stable cluster `id` and `localId` values—full node IDs (`ext_{clusterId}_{localId}`) are persisted in the player's save. Do not overwrite `NodeUnlockedProvider` or `CustomBonusProvider`; those hooks belong to `GameComponent_ColonyAtlas`.

---

## Build the included example

`Examples/AddonExample.csproj` is a small consumer you can build outside the game directory. Copy the `Examples` folder to a working directory, set both paths to your installation, and run in PowerShell:

```powershell
dotnet build ./AddonExample.csproj -c Release `
  "-p:GameDir=C:/Program Files (x86)/Steam/steamapps/common/RimWorld" `
  "-p:RWoMCoreDir=C:/Program Files (x86)/Steam/steamapps/common/RimWorld/Mods/RWoM Core"
```

The output is an example client library. To exercise `GlassWard` in your own mod, call it from your UI/ability code after the Def database has loaded and supply your own gameplay ability with the example ID. Compiling the sample does not register a spell.

---

## Choosing required or optional Core support

If the add-on requires Core to work, use the `modDependencies` snippet at the top of this page. If the add-on still works independently, keep Core-specific C# types out of the assembly that loads unconditionally. In an optional XML integration, place `MayRequire="huginn.rwom.core"` on the extension's `<li>` element. Test a cold game start both with and without Core.

---

## Boundaries & compatibility

* Core does **not** expose class enrollment, spell-learning mutation, specialization/chaos-anchor writers, save repair, or cast-execution APIs. The main mod owns pawn progression and Scribe data.
* Keep durable IDs (`spellId`, Atlas `clusterId`/`localId`, custom `resourceId`) in save data and resolve them on demand. Preserve unresolved IDs across save/load so disabling and restoring an optional add-on does not erase player data.
* **Def renamed, same gameplay spell:** keep its explicit `spellId` unchanged (case-sensitive). Test with a save made before the rename.
* **Two spells sharing visuals/labels:** assign a distinct `spellId` to each gameplay Def.
* **Resource cost UI:** compute in the same native units as payment and recheck at commit time.
* **Binary compatibility:** confirm new types/members (`RWoMEvents`, `AetherSilenceDetonated`, `IAetherPipeConsumer`, `AtlasClusterBuilder`, `TMResource.RegisterProvider`, etc.) exist in the minimum Core version your add-on requires. Core maintainers must extend the public surface additively and keep existing entry points intact.
