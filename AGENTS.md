# AGENTS.md — A RimWorld of Magic: Aetheric (`RWoM`)

Contributor and AI-agent guide for developing, optimizing, and testing **A RimWorld of Magic: Aetheric** on **RimWorld 1.7 (.NET 10)**.

## 1. Repository layout

This is the main content mod (`TorannMagic.dll`). Keep these layout invariants intact:

- **Main source:** `RimWorldOfMagic/RimWorldOfMagic/RimWorldOfMagic.csproj` (`net10.0`, RimWorld 1.7). Do **not** build or edit `RimWorldOfMagic.net48.csproj` for 1.7 work.
- **Game data:** `v1.7/Defs/`, `v1.7/Patches/`, `Languages/`, `Textures/`, `Sounds/`. (`v1.6/` is kept for backward compatibility.)
- **Nested independent Git repos (mirrored as ordinary files, NOT submodules):**
  - `TorannMagic.Core/` ([`kelnmaari/RWOM-Core`](https://github.com/kelnmaari/RWOM-Core)) — vendor-neutral API & contracts.
  - `TorannMagic.Integrations/` ([`kelnmaari/RWOM-Integrations`](https://github.com/kelnmaari/RWOM-Integrations)) — optional mod/DLC adapters.
  - Commit child repo changes inside the child repo first, then record their HEADs in `docs/releases/repositories.json` and commit the parent snapshot.
- **Git submodules (`.gitmodules`):**
  - `RWOM-Aether-Appliance/`, `RWOM-Aether-Realms/`, `RWOM-Aether-Crystalloid/`, `RWOM-Race-Support/`.
- **Developer docs:**
  - Core API: [`TorannMagic.Core/Docs/API.md`](TorannMagic.Core/Docs/API.md)
  - XML extensions & custom Defs: [`docs/xml-extensions.md`](docs/xml-extensions.md) ([RU](docs/xml-extensions.ru.md))
  - Pure-XML custom classes with progression: [`docs/custom-class-progression.md`](docs/custom-class-progression.md) ([RU](docs/custom-class-progression.ru.md))
  - Release versioning (`gameMajor.gameMinor.modMajor.modRevision`, e.g. `1.7.2.X`): [`docs/releases/VERSIONING.md`](docs/releases/VERSIONING.md)

## 2. Building

Always keep test/experiment outputs **outside** the repository so tracked files stay clean:

```powershell
dotnet build RimWorldOfMagic/RimWorldOfMagic/RimWorldOfMagic.csproj -c Release `
  "-p:GameDir=<RimWorldDir>" `
  "-p:OutputPath=<OutDir>/production/out/" `
  "-p:BaseIntermediateOutputPath=<OutDir>/production/obj/" `
  -p:NuGetAudit=false
```

Never reference `TorannMagic.Core.dll` directly from `TorannMagic.csproj` for optional runtime calls — keep optional Core loading resilient so the main mod can still load if Core is absent or older. (Core bridges live in `CoreBridge.cs` and `CoreKnowledgeProvider.cs`.)

## 3. Testing in headless mode

The primary test suite is the standalone .NET 10 harness in `tests/RWoM.RegressionTests/` driven by [`tests/run-regression-tests.ps1`](tests/run-regression-tests.ps1). It loads RimWorld's `Assembly-CSharp.dll`, `UnityStubs.dll`, `AbilityUser.dll`, and Harmony **without** launching a graphical game window.

```powershell
# Focused run during active development (fast feedback)
pwsh -File tests/run-regression-tests.ps1 `
  -GameDir "<RimWorldDir>" `
  -JecsDir "<AbilityUser17AssembliesDir>" `
  -HarmonyDir "<Harmony17AssembliesDir>" `
  -ArtifactsDir "<ExternalTempDir>/rwom-test" `
  -Filter "AetherFlow"

# Full regression gate before updating shipped DLLs or opening a release PR
pwsh -File tests/run-regression-tests.ps1 `
  -GameDir "<RimWorldDir>" `
  -JecsDir "<AbilityUser17AssembliesDir>" `
  -HarmonyDir "<Harmony17AssembliesDir>" `
  -ArtifactsDir "<ExternalTempDir>/rwom-full"

# Reverse order (catches hidden cross-test state leaks)
pwsh -File tests/run-regression-tests.ps1 -ArtifactsDir "<ExternalTempDir>/rwom-rev" -Reverse

# Verify main mod still behaves cleanly without RWoM Core
pwsh -File tests/run-regression-tests.ps1 -ArtifactsDir "<ExternalTempDir>/rwom-nocore" -WithoutCore
```

**Important runner details:**
- `-ArtifactsDir` **must** be outside the repository (the script rejects paths inside `RWoM/`).
- The script automatically compiles `TorannMagic.Core`, `TorannMagic`, available `TorannMagic.Integrations` adapters, and the harness into `-ArtifactsDir` without overwriting tracked DLLs.
- It sets `COMPlus_JitNoInline=1` and `COMPlus_TieredCompilation=0` **only** inside the harness child process so scoped Harmony test patches aren't bypassed by inlining on .NET 10.
- Optional vendor assemblies (VGE, AbilityAI, Character Editor, Achievements, ModernCC) are auto-detected; missing ones are valid tested states, not failures.
- **Cadence:** run focused `-Filter` checks while iterating; run the full suite once at a completed feature/block gate. Never report a full-suite pass by combining separate filtered runs.
- **Graphical tests (when needed):** run only one graphical RimWorld instance at a time with an isolated profile and muted audio. In automated screenshot probes, set `TorannMagic.ModOptions.Settings.Instance.vfxQualityStartupChoiceDone = true` and close modal popups first.

## 4. Performance rules & tips

RWoM runs complex simulation systems (`AetherFlow`, `ColonyAtlas`, `Golems`, `ClassProgression`, autocast AI) alongside large modded RimWorld colonies. Profile heavy changes in-game with **Dubs Performance Analyzer** on an active stress base (pumps, pipes, active benches, moving golems with energy, casters, dense aether).

- **No reflection on hot paths:** never call `MethodInfo.Invoke` or `GetField`/`GetProperty` inside `Tick`, `TickRare`, `CompTick`, combat hooks, or `StatPart`s. Resolve once and compile `DynamicMethod` / `Delegate.CreateDelegate` delegates.
- **Zero-alloc per-tick loops:** avoid LINQ (`.Where`, `.Select`, `.Any`, `.ToList`), closures, string interpolation, and `new List<T>()` inside ticking, AI scoring, `GetGizmos`, `CompInspectStringExtra`, or `DrawAt`. Prefer `for` loops over indexed lists/arrays and reused buffers.
- **Cache aggressively, invalidate explicitly:** cache `Def` lookups, `ThingDef` flags (`Dictionary<ThingDef, ...>`), and component refs; invalidate on `DefDatabase` reload, game load, or settings change. Never cache `Pawn`/`Map` references in unbounded static collections (use `ConditionalWeakTable` or clear on map/game lifecycle events — see `ClassIdentity.cs`).
- **Safe comp lookup in RimWorld 1.7:** native `GetComp<T>` assumes a non-empty comp list; editor-created and partially initialized pawns can hit hooks with empty/unusual comp lists. Use `ClassIdentity.Component(pawn)` or null-safe scans over `pawn?.AllComps`.
- **Throttle non-urgent work:** push periodic scans to `TickRare` (250 ticks), `TickLong` (2000 ticks), or staggered `Find.TickManager.TicksGame % interval == thing.thingIDNumber % interval` checks.
- **Guard Harmony patches early:** check feature toggles, null refs, and fast-path booleans on the very first line of every `Prefix`/`Postfix`.
- **Use `Log.ErrorOnce` / `Log.WarningOnce`** with `GenText.StableStringHash(...)` inside repeating loops so a fault cannot flood `Player.log` and stall frame times.

## 5. Correctness, saves & packaging

- **Save safety:** preserve existing `Scribe` key names, support missing fields on old saves (`defaultValue`), and keep unresolved optional addon IDs (spells, Atlas nodes, custom classes) dormant rather than deleting them.
- **Ownership & payment:** read-only UI/AI preview checks must **never** spend mana/stamina or mutate state. Charge resources once at the authoritative commit point.
- **Custom classes & progression:** any non-built-in `TM_CustomClass` in `TM_CustomClasses` automatically works with Class Progression via `CustomClassProgression` (`custom.<TraitDef>`). Do not add a bare `ClassDisciplineDef` with the same `legacyTrait` unless implementing full C# book/trial logic.
- **Protect Steam Workshop metadata:** never delete, overwrite, or `robocopy /MIR` any `About/` directory or `About/PublishedFileId.txt` (ASCII, no BOM). Copy `About/About.xml` individually.
- **Versioning:** bump `modVersion` only when preparing a release, never on intermediate commits. Keep `workshop-updates.json` aligned with actual Workshop uploads.
- **Translations:** keep EN/RU keys in sync when adding UI/Def strings.
- **Respect license attribution:** this project builds upon `TorannD/RWoM` (BSD 3-Clause, Copyright © 2019 TorannD; Copyright © 2026 HUGINN). Preserve [`LICENSE`](LICENSE) notices.
