# RWoM Core · RimWorld 1.7

[Русское руководство](README.ru.md) · [Developer API](API.md) · [Integration checklist for AI agents](AGENTS.md)

## Installing and playing

Enable Harmony, **RWoM Core: Aetheric**, then **A RimWorld of Magic: Aetheric** and your add-ons. The Core package ID is `huginn.rwom.core`. Core supplies shared APIs and contracts; the main mod supplies classes, the grimoire, aether networks, the Colony Atlas, and gameplay. Core alone does not give a pawn mana or a class.

The main mod can run without Core. An add-on that directly references `TorannMagic.Core.dll` or uses its XML extension needs Core enabled. Install only one copy of Core, and restart RimWorld after changing the load order or replacing an assembly.

## Available APIs

See [API.md](API.md) for complete signatures, contracts, and C# examples.

| API | Namespace | Summary |
| --- | --- | --- |
| `AbilityCore`, `SpellIdentityExtension` | `TorannMagic.Core` | Stable XML spell IDs and `Def` lookup across renames/reloads |
| `TMResource` | `TorannMagic.Core` | Unified access to mana, stamina, spirit, hediff energies (`Chi`, `Blood`, `Psionic`, `Hate`, `Light`, `Herbs`), and custom providers |
| `PawnSpellKnowledge` | `TorannMagic.Core` | Read-only learned spell ranks, upgrades, and saved autocast flags |
| `PawnDisciplines` | `TorannMagic.Core` | Read-only discipline paths, hybrids, classic/Kure classes, and stages |
| `AbilityCasting` | `TorannMagic.Core` | Read-only manual/automatic cast eligibility checks |
| `CastOwnership` | `TorannMagic.Core` | Core-only external cast ownership guard for automatic casting |
| `RWoMEvents` | `TorannMagic.Core` | Exception-isolated events: `SpellCast`, `ClassChanged`, `AtlasNodeChanged`, `AetherSilenceDetonated` |
| `IAetherPipeConsumer` | `TorannMagic.AetherFlow` | Interface for add-on buildings consuming fluid from aether pipes (type-forwarded from `TorannMagic.dll`) |
| `AtlasClusterBuilder`, `AtlasClusterRegistry` | `TorannMagic.Core.Atlas` | Register satellite Colony Atlas sub-constellations and query node/bonus state |

## Adding a spell

1. Define the ability in the mod that implements its gameplay.
2. Give it a permanent, namespaced ID, for example `myaddon.glassward`. Add the [XML fragment](Examples/SpellIdentity.xml.txt) inside the existing ability Def. If it already has `modExtensions`, append the `<li>` to that list.
3. Declare the Core dependency (`huginn.rwom.core`) in your add-on's `About.xml`. Use [API.md](API.md) for the project reference and dependency snippet.
4. After Def loading, resolve that ID and compare the returned Def to the one you authored. A missing Def should disable just that feature.
5. Keep the ID when renaming the Def. Test loading a copy of an existing save. Changing the ID is a data migration.

## Troubleshooting

* **XML cannot find `SpellIdentityExtension`.** Check that Core is active and loaded before the add-on, and compare the full class name against [Examples/SpellIdentity.xml.txt](Examples/SpellIdentity.xml.txt).
* **Lookup returns `false`.** Check capitalization, active expansions, the add-on's own load errors, and whether Def loading finished. The grimoire may still hold a saved record of an absent spell.
* **Duplicate spell ID warning.** The warning names the competing Defs. Give unrelated abilities distinct IDs before releasing.
* **Pawn has no resource.** Check the pawn actually has the corresponding need or hediff (or a registered custom provider). `TMResource` does not create needs/hediffs or initialize classes.
* **`IAetherPipeConsumer` not receiving fluid.** Confirm it is implemented directly on a `ThingComp` on a spawned, non-broken building connected to a pipe network with matching `impuritySlot` (`-1` for Pure Mana, `0..3` for impurities).
* **Atlas satellite cluster missing or dormant.** Confirm `Nodes` is non-empty, `Id` is unique, and remember `IsNodeUnlocked` returns `false` when the Heart System marks the node dormant.

When reporting an integration issue, include the game build, Core and add-on versions, load order, relevant ID (`spellId` / `clusterId` / `resourceId`), Def name, whether it occurred on a new game or existing save, and the first related `Player.log` message.
