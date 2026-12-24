# AGENTS.md — RWoM Core: Aetheric (`RWOM-Core`)

Contributor and AI-agent guide for maintaining **RWoM Core (`TorannMagic.Core.dll`)** on **RimWorld 1.7 (.NET 10)**.

> Looking to build a **third-party add-on** that consumes Core instead of modifying Core itself? Read [`Docs/AGENTS.md`](Docs/AGENTS.md) and [`Docs/API.md`](Docs/API.md).

## 1. Architecture & strict boundaries

`TorannMagic.Core` is a small, vendor-neutral contract library (`Source/TorannMagic.Core.csproj`, `net10.0`).

- **Allowed references:** `Assembly-CSharp.dll` and `UnityStubs.dll` only (`Private="false"`).
- **Forbidden references:** never reference `TorannMagic.dll`, `0Harmony.dll`, `AbilityUser.dll`, or any third-party mod assembly.
- **Public namespaces (keep exact names):**
  - `TorannMagic.Core`: `AbilityCore`, `SpellIdentityExtension`, `TMResource`, `PawnSpellKnowledge`, `PawnDisciplines`, `AbilityCasting`, `CastOwnership`, `RWoMEvents`
  - `TorannMagic.AetherFlow`: `IAetherPipeConsumer` (type-forwarded from `TorannMagic.dll` for backward compatibility)
  - `TorannMagic.Core.Atlas`: `AtlasClusterBuilder`, `AtlasClusterRegistry`, specs, structs, and enums
- Host hook properties (`HostReader`, `HostQuery`, `HostMutate`) must remain `internal` so external consumers cannot hijack host bindings.

## 2. Binary compatibility rules

Every compiled add-on links against `TorannMagic.Core.dll` directly:

- Extend APIs **additively** (new types, optional parameters with caution — prefer overloads for compiled binary safety!).
- Do not rename, remove, or change signatures of existing public types, methods, events, `record struct` fields, or XML fields on `SpellIdentityExtension`.
- Never silently change `ext_{clusterId}_{localId}` node ID formatting in `AtlasClusterApi.cs`; those IDs are persisted in player saves.
- When changing any public API, update [`Docs/API.md`](Docs/API.md), [`Docs/README.md`](Docs/README.md), [`Docs/README.ru.md`](Docs/README.ru.md), [`Docs/AGENTS.md`](Docs/AGENTS.md), and root `README.md` / `README.ru.md` in the same change.

## 3. Performance & thread-safety rules

Core APIs are called inside hot gameplay loops (AI autocast checks, pipe networks, HUD resource bars, spell casts):

- **Copy-on-write snapshots:** follow the existing pattern in `CastOwnership` and `TMResource` — mutate a private dictionary on register/unregister and publish an immutable `T[]` snapshot for lock-free, allocation-free iteration during queries.
- **Exception isolation:** invoke external listeners (`RWoMEvents`, `AtlasClusterRegistry` events) and providers (`TMResource`, `CastOwnership`) inside per-handler `try/catch` and log once via `Log.ErrorOnce(..., GenText.StableStringHash(...))`.
- **Fail-safe ownership:** if a `CastOwnership` provider throws, return `true` (busy) so automatic casting never interrupts an uncertain owner.
- **No retained game references:** never store `Pawn` or `Map` instances in static fields or caches.
- **Reload safety:** `AbilityCore` stores aliases by `(Type, defName)` rather than `Def` instances so `Invalidate()` works cleanly across `DefDatabase` rebuilds.

## 4. Building & headless testing

Build Core externally (do not dirty tracked `Assemblies/` during experiments):

```powershell
dotnet build Source/TorannMagic.Core.csproj -c Release `
  "-p:GameDir=<RimWorldDir>" `
  "-p:OutputPath=<OutDir>/core/out/" `
  "-p:BaseIntermediateOutputPath=<OutDir>/core/obj/" `
  -p:NuGetAudit=false
```

**Verify as a Core-only consumer** (proves no accidental leak of main-mod or Harmony types):

```powershell
dotnet build Docs/Examples/AddonExample.csproj -c Release `
  "-p:GameDir=<RimWorldDir>" `
  "-p:RWoMCoreDir=<CoreModDirOrOutDir>"
```

**Full headless runtime test:** run the main repository's harness (`tests/run-regression-tests.ps1` in `kelnmaari/RWoM`) both **with** your Core DLL and with **`-WithoutCore`**:

```powershell
pwsh -File <RWoMRepo>/tests/run-regression-tests.ps1 `
  -CoreAssembly "<OutDir>/core/out/TorannMagic.Core.dll" `
  -ArtifactsDir "<OutDir>/rwom-core-test" `
  -Filter "Core|MegaUpdateBlock2"

pwsh -File <RWoMRepo>/tests/run-regression-tests.ps1 `
  -WithoutCore `
  -ArtifactsDir "<OutDir>/rwom-nocore-test"
```

## 5. Repository hygiene

- `TorannMagic.Core` is tracked both as its own repo (`kelnmaari/RWOM-Core`) and mirrored as ordinary files inside `kelnmaari/RWoM` (`docs/releases/repositories.json`).
- Keep `Source/obj/` and `Source/bin/` untracked (`.gitignore`).
- Never delete or overwrite `About/PublishedFileId.txt` (ASCII, no BOM).
- Only bump `modVersion` in `About/About.xml` when preparing a release.
