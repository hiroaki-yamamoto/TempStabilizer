---
id: spec
title: Detailed Specification Document
type: specification
status: implemented
related:
  - req
tags:
  - rimworld
  - rimworld-1.7
  - temp-stabilizer
  - specification
---

# Detailed Specification Document

Derived from [[req]] ([req.md](file:///d:/SteamLibrary/steamapps/common/RimWorld/Mods/TempStabilizer/.agents/memories/req.md)).

## 1. Overview and Scope

This document defines the detailed technical specification for **TempStabilizer**, a RimWorld 1.7 building mod that provides indoor heating and cooling and achieves temporal uniformity of room temperature at a user-specified target temperature.

### 1.1 Target Platform & Toolchain
Verified against [TempStabilizer.csproj](file:///d:/SteamLibrary/steamapps/common/RimWorld/Mods/TempStabilizer/TempStabilizer/TempStabilizer.csproj) and [test.yml](file:///d:/SteamLibrary/steamapps/common/RimWorld/Mods/TempStabilizer/.github/workflows/test.yml):
- **Game Version:** RimWorld `1.7` (`Krafs.Rimworld.Ref` `1.7.5028`, Waylith Engine)
- **Target Framework:** `.NET 10.0` (`net10.0`, `<ImplicitUsings>enable</ImplicitUsings>`, `<Nullable>enable</Nullable>`)
- **Patching Library:** `Lib.Harmony` `3.0.0-rc.11` (`ExcludeAssets="runtime"` — supplied at runtime via the Harmony mod dependency)
- **CI Build & Test:** `dotnet test --no-restore -c Debug`
- **Release Assembly Output:** `..\1.7\Assemblies\TempStabilizer.dll` (resolved relative to `TempStabilizer/TempStabilizer.csproj`)

---

## 2. Mod Package & Repository Structure

The repository root serves as the RimWorld mod root directory:

```text
TempStabilizer/ (repo root)
├── About/
│   ├── About.xml                       # Mod metadata, supportedVersions (1.7), Harmony dependency
│   └── Preview.png                     # Workshop / Mod list preview image
├── LoadFolders.xml                     # Maps v1.7 (and future versions) to root (/) + version folder
├── Languages/                          # Version-agnostic language definitions at mod root
│   ├── English/                        # Default / fallback language
│   │   └── Keyed/
│   │       └── TempStabilizer_Keys.xml
│   ├── ChineseTraditional/             # Taiwanese (Traditional Chinese)
│   │   ├── DefInjected/
│   │   │   ├── ResearchProjectDef/
│   │   │   │   └── ResearchProjects_TempStabilizer.xml
│   │   │   └── ThingDef/
│   │   │       └── Buildings_TempStabilizer.xml
│   │   └── Keyed/
│   │       └── TempStabilizer_Keys.xml
│   └── Japanese/                       # Japanese
│       ├── DefInjected/
│       │   ├── ResearchProjectDef/
│       │   │   └── ResearchProjects_TempStabilizer.xml
│       │   └── ThingDef/
│       │       └── Buildings_TempStabilizer.xml
│       └── Keyed/
│           └── TempStabilizer_Keys.xml
├── Textures/                           # Version-agnostic building & UI textures at mod root
│   ├── Things/
│   │   └── Building/
│   │       └── TempStabilizer/         # Building & disabled-state textures
│   └── UI/
│       └── Commands/                   # Gizmo icon textures
├── 1.7/                                # RimWorld 1.7 version-specific binaries and Defs
│   ├── Assemblies/
│   │   └── TempStabilizer.dll          # Compiled Release assembly
│   └── Defs/
│       ├── ResearchProjectDefs/
│       │   └── ResearchProjects_TempStabilizer.xml
│       └── ThingDefs_Buildings/
│           └── Buildings_TempStabilizer.xml
├── TempStabilizer/                     # C# runtime project (.csproj)
│   ├── Core/                           # Pure domain logic (unit-testable without RimWorld runtime)
│   │   ├── RegionTemperatureCoordinator.cs
│   │   ├── RoomStabilizationIndex.cs
│   │   ├── SetTemperatureDialogModel.cs
│   │   ├── StabilizationCalculator.cs
│   │   ├── StabilizationConflictResolver.cs
│   │   ├── TemperatureControlConstants.cs
│   │   └── TemperatureControlModel.cs
│   ├── Buildings/                      # RimWorld Thing/Building/Comp/MapComponent implementations
│   │   ├── Building_TempStabilizer.cs
│   │   ├── CompProperties_TempStabilizer.cs
│   │   ├── CompTempStabilizer.cs
│   │   ├── RoomStabilizationTracker.cs
│   │   └── TemperatureResetNotifier.cs
│   ├── PlaceWorkers/                   # Placement validation and room overlay rendering
│   │   └── PlaceWorker_TempStabilizer.cs
│   ├── UI/                             # Set Room Temperature dialog
│   │   └── Dialog_SetRoomTemperature.cs
│   ├── Patches/                        # Harmony patches for temperature uniformity, room & research events
│   │   └── TemperaturePatches.cs
│   ├── TempStabilizerDefOf.cs          # DefOf bindings for research and building ThingDefs
│   └── TempStabilizerMod.cs            # Mod entry point & Harmony initialization
└── TempStabilizer.Tests/               # xUnit test project executed by CI
    ├── BuildingDefinitionsTests.cs
    ├── RegionTemperatureCoordinatorTests.cs
    ├── RoomStabilizationIndexTests.cs
    ├── StabilizationCalculatorTests.cs
    ├── StabilizationConflictResolverTests.cs
    └── TemperatureControlModelTests.cs
```

### 2.1 Version-Shared Asset Strategy & `About/About.xml` Requirements
- **Root Shared Assets (`Languages/` & `Textures/`) & `LoadFolders.xml`:**
  - All textures (`Textures/`) and language definitions (`Languages/`) MUST reside directly under the mod root directory rather than inside `Common/` or versioned subdirectories (`1.7/`), so they are shared uniformly across RimWorld versions.
  - Provide `LoadFolders.xml` at the mod root explicitly mapping each supported version (e.g., `<v1.7><li>/</li><li>1.7</li></v1.7>`) so RimWorld always loads the mod root (`/`) for `Textures/` and `Languages/` alongside the version-specific `1.7/` folder (`Assemblies/` and `Defs/`).
- **`About/About.xml` Requirements:**
  - `packageId`: Unique reverse-DNS identifier (e.g., `hiroakiyamamoto.tempstabilizer`).
  - `supportedVersions`: `<li>1.7</li>`.
  - `modDependencies`: Require `brrainz.harmony` (Harmony) so `Lib.Harmony` is loaded before `TempStabilizer.dll`.
  - `loadAfter`: `<li>brrainz.harmony</li>`.

---

## 3. Assets Specification

### 3.1 Building Textures
Three distinct building variants must each provide **Normal** and **Disabled** texture sets, supporting all 4 cardinal rotations (`_north`, `_east`, `_south`, `_west` via `Graphic_Multi`):

| Variant | `texPath` (Normal) | `texPath` (Disabled) | Visual Design Requirements |
| :--- | :--- | :--- | :--- |
| **Stand-mounted** | `Things/Building/TempStabilizer/TempStabilizer_Stand` | `Things/Building/TempStabilizer/TempStabilizer_Stand_Disabled` | Upright freestanding HVAC unit inspired by vanilla Heater/Cooler aesthetics; clearly depicts dual cooling (blue/cyan indicator or vent) and heating (red/orange indicator or coil) capability. |
| **Wall-mounted** | `Things/Building/TempStabilizer/TempStabilizer_Wall` | `Things/Building/TempStabilizer/TempStabilizer_Wall_Disabled` | Compact wall-affixed HVAC module inspired by vanilla Cooler/Vent styling; clearly displays bidirectional cool/heat iconography and aligns flush against a wall surface according to rotation. |
| **Floor-mounted** | `Things/Building/TempStabilizer/TempStabilizer_Floor` | `Things/Building/TempStabilizer/TempStabilizer_Floor_Disabled` | Flush floor-grille / recessed thermal plate design inspired by vanilla HVAC vents; clearly displays cool/heat indicators while visually communicating passability. |

- **Disabled Texture Visuals:** Same silhouette and orientation as the normal texture, rendered with muted/desaturated colors, powered-down indicators (darkened LEDs/coils), and/or a clear inactive/warning indicator so the player can immediately distinguish an invalidated state (e.g., room exposed to outdoors due to wall destruction) from an active unit.
- **Mask/Coloring:** Use `ShaderTypeDef` supporting `Graphic_Multi` and stuff coloring (`CutoutComplex` with `_m` mask textures) so the housing reflects the chosen stone block or metal construction material (`Stuff`), while the HVAC cooling/heating accents and disabled state remain visually distinct.

### 3.2 Gizmo Icons
Two dedicated command icon textures are required under `Textures/UI/Commands/` at the mod root (shared across versions):
1. **Set Room Temperature (`SetRoomTemp`):** Thermometer / temperature dial icon communicating target temperature configuration.
2. **Room Temperature Stabilization (`StabilizeRoomTemp`):** Thermometer with lock/waveform stabilization icon communicating temporal temperature locking.

### 3.3 Localization & Language Definitions (`Languages/`)
Language files reside under `Languages/` at the mod root so translations are shared across all supported RimWorld versions.

#### Supported Languages
1. **English (`English`) — Default / Fallback Language:**
   - All `Def` baseline `label` and `description` values in `1.7/Defs/` are authored in English.
   - All runtime UI, Gizmo, inspect string, and placement error texts use `TranslatorFormattedStringExtensions.Translate()` with keys defined in `Languages/English/Keyed/TempStabilizer_Keys.xml`.
   - RimWorld automatically falls back to `English` when the active game language has no matching translation entry.
2. **Taiwanese / Traditional Chinese (`ChineseTraditional`):**
   - Uses RimWorld's standard `ChineseTraditional` folder name.
   - Provides `Keyed/TempStabilizer_Keys.xml` and `DefInjected/` translations (`ThingDef` and `ResearchProjectDef` labels and descriptions) written in Traditional Chinese (Taiwanese locale).
3. **Japanese (`Japanese`):**
   - Uses RimWorld's standard `Japanese` folder name.
   - Provides `Keyed/TempStabilizer_Keys.xml` and `DefInjected/` translations (`ThingDef` and `ResearchProjectDef` labels and descriptions) written in Japanese.

#### Required Keyed Translation Coverage (`TempStabilizer_Keys.xml`)
All files must be UTF-8 encoded XML (`<?xml version="1.0" encoding="utf-8"?>` with `<LanguageData>` root):
- **Placement Failure Messages:** Indoor-only placement error (`TempStabilizer_MustBeIndoors`), same-layer duplicate-in-cell placement error (`TempStabilizer_AlreadyInCell`).
- **Gizmo Labels & Descriptions:** `Set room temperature`, `Room temperature stabilization`, disabled reason (`Requires research: Temperature Stabilization`).
- **Dialog UI Labels (`Set Temperature`):** Title (`Set Temperature`), `<Apply>`, `<Reset>`.
- **Inspect Pane Status Strings:** Current target temperature (`F0`), stabilization mode (`ON` / `OFF`), and outdoor disabled notice (`Disabled: Room is exposed to outdoors`); unpowered status is reported by vanilla `CompPowerTrader`.
- **Region Change Reset Letter:** Alert title (`TempStabilizer_ResetLetterLabel`), body explaining the room-change reset to `{0}` (`TempStabilizer_ResetLetterText`), and per-building entry formatting label and coordinates (`TempStabilizer_ResetLetterBuildingEntry`).

---

## 4. XML Definitions (`Defs`)

### 4.1 Research Definition (`ResearchProjectDef`)
1. **Building Unlock (Vanilla):**
   - Uses vanilla `AirConditioning` ("Air conditioning") in `<researchPrerequisites>` for all three buildings.
2. **Feature Unlock (`TempStabilizer_TemperatureStabilization`):**
   - `defName`: `TempStabilizer_TemperatureStabilization`
   - `label`: `temperature stabilization`
   - `description`: Explains that it unlocks the Room Temperature Stabilization mode on Temperature Stabilizer units, allowing instant transition and temporal stabilization of indoor temperatures.
   - `baseCost`: `800`
   - `techLevel`: `Spacer`
   - `prerequisites`: `<li>AirConditioning</li>`
   - `researchViewX`: `10.50`, `researchViewY`: `4.40`

### 4.2 Building Definitions (`ThingDef`)
All three buildings inherit from a shared abstract base `ThingDef` (`TempStabilizer_Base`, `ParentName="BuildingBase"`).

#### Common Properties (`TempStabilizer_Base`)
- `thingClass`: `TempStabilizer.Buildings.Building_TempStabilizer`
- `category`: `Building`
- `size`: `(1, 1)`
- `rotatable`: `true`
- `designationCategory`: `Temperature`
- `stuffCategories`:
  - `<li>Stony</li>`
  - `<li>Metallic</li>`
- `costStuffCount`: `50` (consistent base cost across variants, adjustable via balance constants; all variants share the exact same stuff eligibility)
- `costList`:
  - `<ComponentSpacer>1</ComponentSpacer>` (1 Advanced Component required for all types)
- `terrainAffordanceNeeded`: Explicitly cleared (`<terrainAffordanceNeeded Inherit="False" />`) so that **the presence or type of floor foundation (terrain) and flooring are ignored** as long as the cell is indoors.
- `researchPrerequisites`:
  - `<li>AirConditioning</li>`
- `placeWorkers`:
  - `<li>TempStabilizer.PlaceWorkers.PlaceWorker_TempStabilizer</li>`
- `drawPlaceWorkersWhileSelected`: `true` (renders the containing room/region overlay when selected, matching vanilla heating/cooling devices)
- `statBases`:
  - `MaxHitPoints`: `100`, `WorkToBuild`: `1200`, `Flammability`: `0.2`, `Mass`: `12`, `Beauty`: `-2`
- `building`:
  - `canPlaceOverWall`: `false`, `ai_chillDestination`: `false`
- `comps`:
  - `CompProperties_Power`:
    - `compClass`: `CompPowerTrader`
    - `basePowerConsumption`: `50`
    - `shortCircuitInRain`: `false`
  - `CompProperties_Flickable` (provides standard power switch toggle)
  - `TempStabilizer.Buildings.CompProperties_TempStabilizer` (declared on each concrete variant with its variant-specific `disabledTexPath`, converted to an immutable `TemperatureControlConfig` at component initialization):
    - `defaultTargetTemperature`: `21`
    - `minTargetTemperature`: `-273`
    - `maxTargetTemperature`: `2000`
    - `basePowerConsumption`: `50`
    - `stabilizationPowerConsumption`: `1500`
    - `energyPerSecond`: `21` (matches vanilla `CompProperties_TempControl` heater/cooler thermal output when stabilization is OFF)
    - `disabledTexPath`: Variant-specific disabled texture path
- `tickerType`: `Normal` (required for immediate region/outdoor transition checks and continuous stabilization support alongside `TickRare`-equivalent fallback; see Section 6 for O(1) optimization)

> [!IMPORTANT]
> Do **not** attach vanilla `CompTempControl` (or ensure `CompGetGizmosExtra` does not invoke `CompTempControl.CompGetGizmosExtra`), because vanilla `-10°C`, `-1°C`, `+1°C`, and `+10°C` Gizmos must **not** appear on these buildings.

#### Variant-Specific Properties

| Property | Stand-Mounted (`TempStabilizer_Stand`) | Wall-Mounted (`TempStabilizer_Wall`) | Floor-Mounted (`TempStabilizer_Floor`) |
| :--- | :--- | :--- | :--- |
| **`passability`** | `PassThroughOnly` | `Standable` | `Standable` |
| **`pathCost`** | `30` (same path cost as walking through a normal passable building such as vanilla `Heater`) | `0` | `0` |
| **`building.isEdifice`** | `true` | `false` | `false` |
| **`building.isAttachment`** | `false` | `true` | `false` |
| **`placeWorkers`** | `PlaceWorker_TempStabilizer` | `PlaceWorker_TempStabilizer`, `Placeworker_AttachedToWall` | `PlaceWorker_TempStabilizer` |
| **`altitudeLayer`** | `Building` | `BuildingOnTop` | `FloorEmplacement` |
| **`fillPercent`** | `0.40` | `0.15` | `0.0` |
| **`clearBuildingArea`** | `true` | `false` | `false` |
| **`graphicData.texPath`** | `.../TempStabilizer_Stand` | `.../TempStabilizer_Wall` | `.../TempStabilizer_Floor` |
| **`disabledTexPath`** | `.../TempStabilizer_Stand_Disabled` | `.../TempStabilizer_Wall_Disabled` | `.../TempStabilizer_Floor_Disabled` |

> [!NOTE]
> For **Wall-mounted** (`TempStabilizer_Wall`), `isEdifice = false`, `isAttachment = true`, and `passability = Standable` (`pathCost = 0`) allow placement on an indoor cell attached against an adjacent supporting wall (`loc + rot.FacingCell`), overlapping non-edifice space without blocking pawn movement. See Section 5 for placement validation rules.

---

## 5. Placement & Overlay Rules (`PlaceWorker_TempStabilizer`)

### 5.1 Placement Validation (`AllowsPlacing`)
When placing any of the three building variants at `(loc, rot)` on `map`:
1. **Bounds Check:** `loc.InBounds(map)` must be `true`.
2. **Indoor Check:**
   - Retrieve `Room? room = loc.GetRoom(map);`.
   - Placement is allowed **only** if `room != null && !room.UsesOutdoorTemperature` (i.e., the cell belongs to an enclosed indoor room/region).
   - If `room == null || room.UsesOutdoorTemperature`, return a localized `AcceptanceReport` failure (e.g., `"Must be placed indoors."`).
3. **Terrain & Flooring Ignored:**
   - Do **not** reject placement based on `loc.GetTerrain(map)` (e.g., water, marsh, rough stone, soil) or absence/type of floor (`TerrainDef`).
   - Note: Because `terrainAffordanceNeeded` is cleared in XML (`<terrainAffordanceNeeded Inherit="False" />`), RimWorld's default terrain affordance check will not block indoor placement regardless of underlying terrain.
4. **Duplicate Stabilizer / Edifice Collision:**
   - Stand-mounted follows standard edifice occupancy (`isEdifice = true`).
   - All variants inspect existing things, blueprints, and frames (`(existing.def.entityDefToBuild as ThingDef) ?? existing.def`) in the target cell and reject placement with `TempStabilizer_AlreadyInCell` if an identical `ThingDef` or another `Building_TempStabilizer` sharing the same `altitudeLayer` already exists there.
5. **Wall-Side Requirement for Wall-Mounted (`TempStabilizer_Wall`):**
   - In addition to the common indoor-only and duplicate-cell rules enforced by `PlaceWorker_TempStabilizer`, `TempStabilizer_Wall` sets `<isAttachment>true</isAttachment>` and attaches RimWorld's built-in `Placeworker_AttachedToWall`.
   - Placement is allowed only when `loc + rot.FacingCell` contains a supporting wall or natural rock (`supportsWallAttachments == true` and `Fillage == FillCategory.Full`) and no other wall attachment occupies the same `(loc, rot)` face.
   - `Designator_Place` automatically snaps `rot` toward an adjacent wall during placement, `TempStabilizer_Wall` directional textures (`_north`, `_east`, `_south`, `_west`) align against the corresponding wall side (`loc + rot.FacingCell`), and wall power conduits connect through the attached wall.

### 5.2 Region / Room Overlay (`DrawGhost`)
- Implemented in `PlaceWorker_TempStabilizer.DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing? thing = null)`:
  - Retrieve `Room? room = center.GetRoom(thing?.Map ?? Find.CurrentMap);`.
  - If `room != null && !room.UsesOutdoorTemperature`, populate a thread-safe reusable `List<IntVec3>` buffer from `room.Cells` and render the room boundary highlight via `GenDraw.DrawFieldEdges` (matching vanilla `PlaceWorker_Heater` / `PlaceWorker_Cooler` behavior while avoiding per-frame list allocations).
  - Because `<drawPlaceWorkersWhileSelected>true</drawPlaceWorkersWhileSelected>` is set on `TempStabilizer_Base`, selecting an already-built `TempStabilizer` automatically invokes `DrawGhost` to display the containing region/room overlay.

---

## 6. Runtime Architecture & Temperature Stabilization Logic

### 6.1 Architectural Separation (SOLID & Testability)
To adhere to SOLID principles and enable automated CI testing (`dotnet test`) without requiring a live RimWorld game loop:

1. **Pure Domain Layer (`TempStabilizer.Core`):**
   - `TemperatureControlConstants`: Centralizes default/min/max temperatures, power draw constants, vanilla efficiency curve parameters, and rare-tick timing (`250` ticks = `250/60` seconds).
   - `TemperatureControlConfig`: Immutable record struct carrying per-variant bounds and power profile converted from `CompProperties_TempStabilizer`.
   - `StabilizationSequence`: Lock-free monotonic `long` sequence generator (`Interlocked.Increment` / `CompareExchange` on `Observe`) for deterministic conflict resolution across saves.
   - `TemperatureControlModel` & `StabilizerStateSnapshot`: Thread-safe state model holding `TargetTemperature` (`[-273, 2000]`, default `21`), `StabilizationEnabled`, `HasUserSetStabilization`, `IsIndoors`, `IsPowered`, `SequenceNumber`, and `Config`; emits atomic snapshots with `IsStabilizationActive(researchFinished)`.
   - `StabilizationCalculator`: Pure, deterministic, thread-safe functions for temperature clamping, numeric input sanitization/validation, dialog stepping, power draw calculation, vanilla heater/cooler efficiency curves, rare-tick energy limit computation, and pure thermal delta estimation.
   - `StabilizationConflictResolver`: Deterministic conflict resolver selecting the highest `SequenceNumber` (with `IEnumerable`, zero-allocation `ReadOnlySpan`, and incremental `IsPreferredCandidate` helpers).
   - `RegionTemperatureCoordinator`: Pure logic for adopting an existing room's target temperature on new placement (`ResolveTemperatureForNewPlacement`) and detecting room-change merges/mismatches requiring a reset (`ShouldResetRoomOnRegionChange`).
   - `RoomStabilizationIndex<T>`: Thread-safe bidirectional room index using synchronized writes and lock-free copy-on-write snapshot arrays (`ConcurrentDictionary<int, T[]>`) for zero-allocation O(1) room lookups.
   - `SetTemperatureDialogModel`: Thread-safe UI state model for numeric input buffering, step adjustments, reset, and clamped confirmation.
2. **RimWorld Integration Layer (`TempStabilizer.Buildings`, `TempStabilizer.Patches`, `TempStabilizer.UI`, `TempStabilizer.PlaceWorkers`):**
   - `Building_TempStabilizer` (inherits `Building`): Thread-safely manages normal vs. disabled graphic switching (`Notify_ColorChanged`, `SetDisabledVisual`), `SpawnSetup`, and both `Tick()` and RimWorld 1.7's `TickInterval(int delta)` guarded by an atomic single-tick deduplicator (`Interlocked.Exchange`).
   - `CompTempStabilizer` (inherits `ThingComp`): Owns `TemperatureControlModel`, caches `CompPowerTrader` and `RoomStabilizationTracker`, updates power consumption, exposes Gizmos and inspect text, and executes room temperature control.
   - `RoomStabilizationTracker` (`MapComponent`): Provides O(1) `ForMap(Map?)` lookup via `ConditionalWeakTable<Map, RoomStabilizationTracker>`, maintains two `RoomStabilizationIndex<CompTempStabilizer>` indexes (`_allByRoom` and `_activeByRoom`), coordinates same-room temperature synchronization, enforces stabilized room temperatures with zero heap allocation, and handles room topology updates (`OnRoomsUpdated`) with atomic re-entrancy protection.
   - `TemperatureResetNotifier`: Formats and sends localized `LetterDefOf.ThreatSmall` alerts with deterministically sorted building coordinates and `LookTargets`.
   - `TemperaturePatches`: Harmony patches preserving constant room temperature and reacting immediately to room topology changes and research completions.

### 6.2 Operational States & Transitions

```mermaid
stateDiagram-v2
    [*] --> Outdoors_Disabled : Spawned Outdoors (Edge Case)
    [*] --> Indoors_Active : Spawned Indoors

    Indoors_Active --> Outdoors_Disabled : Room becomes outdoors\n(e.g. wall destroyed / >25% unroofed)
    Outdoors_Disabled --> Indoors_Active : Room becomes indoors\n(e.g. wall rebuilt / roofed)

    Indoors_Active --> Indoors_Active : Room ID changed (wall change)\n=> Re-run initial placement logic
```

#### Operational Rules
- **IsIndoors Check:** `Room? room = Position.GetRoom(Map); bool indoors = room != null && !room.UsesOutdoorTemperature;`
- **When `indoors == false` (Outdoors / Disabled State):**
  1. Immediately stop all thermal operation (neither stabilize nor push/pull heat).
  2. Switch building appearance to the **disabled texture** (`disabledTexPath` graphic) and mark the map mesh dirty (`Map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things)`).
  3. Set `CompPowerTrader.PowerOutput = 0f` (no active load while disabled; or standby `0W`).
- **When `indoors == true` (Normal State):**
  1. Ensure appearance uses the **normal texture** (`def.graphicData` graphic) and refresh map mesh on transition.
  2. Sync stabilization research state: if `TemperatureStabilization` research is finished and `!HasUserSetStabilization`, default `StabilizationEnabled = true` (see Section 7.2).
  3. Update `CompPowerTrader.PowerOutput`: `-1500f` if `StabilizationEnabled` is `true`, otherwise `-50f`.
  4. If `CompPowerTrader.PowerOn` is `true`, execute thermal behavior according to mode (Section 6.3 / 6.4).

### 6.3 Mode A: Room Temperature Stabilization = OFF (`50W`)
When `StabilizationEnabled == false` (or stabilization research is incomplete) and the building is indoors and powered:
- Acts as a **bidirectional** indoor HVAC device (capable of both cooling and heating toward `TargetTemperature`), executing once per rare-tick interval (`250` game ticks = `250/60` seconds).
- Rate of temperature change and thermal output match **vanilla coolers and heaters**:
  - **Heating (`room.Temperature < targetTemperature`):**
    - Uses vanilla `Building_Heater` energy characteristics (`energyPerSecond = 21f`, efficiency `1.0` below `20°C`, linearly decaying to `0.0` over `100°C` up to `120°C`, converted via `GenTemperature.ControlTemperatureTempChange(Position, Map, energyLimit, targetTemperature)`).
    - Adds the resulting temperature delta to `room.Temperature`, clamped so it does not exceed `targetTemperature`.
  - **Cooling (`room.Temperature > targetTemperature`):**
    - Uses vanilla `Building_Cooler` energy characteristics (`energyPerSecond = -21f` scaled by vanilla cooler efficiency `max(0, 1 - max(0, sinkTemp - roomTemp) * 0.0076923077)` using `map.mapTemperature.OutdoorTemp` as `sinkTemp`, without requiring an exterior exhaust side since the unit operates purely indoors).
    - Applies the resulting negative temperature delta via `GenTemperature.ControlTemperatureTempChange`, clamped so it does not drop below `targetTemperature`.
  - **At Target (`room.Temperature == targetTemperature`):** No thermal change applied.
- Power consumption remains **`50W`** (`PowerOutput = -50f`).

### 6.4 Mode B: Room Temperature Stabilization = ON (`1500W`)
Requires `TempStabilizer_TemperatureStabilization` research completed. When `StabilizationEnabled == true`, indoors, and powered:
1. **Immediate Transition:**
   - Immediately upon placement, enabling stabilization, changing `targetTemperature`, transitioning to a new indoor `Room` ID, or recovering from outdoors to indoors:
     - Set `room.Temperature = targetTemperature` immediately (no gradual ramp-up).
2. **Temporal Uniformity (Constant Temperature Lock):**
   - As long as the building is not destroyed, remains indoors, and remains powered (`CompPowerTrader.PowerOn`), the room temperature **must not change** (immune to ambient outdoor swings, heat waves/cold snaps, wall bleed, adjacent open doors/vents, pawns, fires, or other thermal emitters).
   - **Implementation via Harmony (`TemperaturePatches`):**
     - `RoomStabilizationTracker` maintains a lock-free O(1) `RoomStabilizationIndex<CompTempStabilizer>` (`_activeByRoom`) keyed by `Room.ID` and resolves map trackers in O(1) via `RoomStabilizationTracker.ForMap(map)`.
     - **Harmony Patches Applied:**
       1. `RoomTempTracker.EqualizeTemperature` (`Postfix`): Enforces stabilized room temperature immediately after room temperature equalization.
       2. `Room.PushHeat` (`Prefix`): If the room is actively stabilized, enforces `room.Temperature = target` and returns `false` to skip heat accumulation entirely.
       3. `GenTemperature.EqualizeTemperaturesThroughBuilding` (`Postfix`): When any active stabilizers exist on the map, enforces stabilized temperatures on the rooms occupied by and cardinally adjacent to the equalizing building (supporting both 1x1 and multi-tile buildings while deduplicating `Room.ID` on the stack with zero heap allocation).
       4. `RegionAndRoomUpdater.CreateOrUpdateRooms` (`Postfix`): Invokes `RoomStabilizationTracker.OnRoomsUpdated()` immediately after room topology rebuilds.
       5. `ResearchManager.FinishProject` (`Postfix`): Notifies all maps via `OnResearchUpdated()` when `TempStabilizer_TemperatureStabilization` completes.
       6. `ResearchManager.DebugSetAllProjectsFinished` (`Postfix`): Notifies all maps via `OnResearchUpdated()` when debug research completion is triggered.
     - Additionally, `CompTempStabilizer.OnBuildingTick` enforces `room.Temperature` each tick as an invariant guard.
3. **Power Outage Handling:**
   - `CompTempStabilizer.ReceiveCompSignal` reacts immediately to `PowerTurnedOnSignal` and `PowerTurnedOffSignal`.
   - If `CompPowerTrader.PowerOn == false` (e.g., grid blackout, flicked off, insufficient power), stabilization stops until power is restored; normal thermodynamics resume for the room. When power returns, the room immediately transitions back to `targetTemperature`.

### 6.5 Region / Room Change Detection, Same-Room Synchronization & Reset Notification
- **Same-Room Target Temperature Synchronization:**
  - **New Placement (`SyncNewPlacementInRoom`):** When a new stabilizer spawns into an indoor room that already contains one or more stabilizers, `RegionTemperatureCoordinator.ResolveTemperatureForNewPlacement` resolves the existing room's target temperature (via highest `SequenceNumber`) and synchronizes both the new unit and any existing units in that room to that temperature.
  - **UI Temperature Change (`ApplyTargetTemperatureToRoom`):** When a user confirms a new target temperature via the dialog on any indoor stabilizer, all stabilizers currently sharing that indoor room are synchronized to the confirmed temperature and re-evaluated immediately.
- **Detecting Region/Room Changes (`OnRoomsUpdated` & `EvaluateEnvironment`):**
  - Each `CompTempStabilizer` tracks `_lastRoomId`, `_lastIndoorRoomId`, `_lastIsIndoors`, `_awaitingInitialRoomAfterLoad`, and `_isSpawnInitialized`.
  - When `RegionAndRoomUpdater.CreateOrUpdateRooms` completes, `RoomStabilizationTracker.OnRoomsUpdated()` groups all spawned, initialized indoor stabilizers by their current `Room.ID`:
    - While `Current.ProgramState != ProgramState.Playing` (e.g., during map load/generation) or while a loaded unit has `AwaitingInitialRoomAfterLoad == true`, units simply adopt their current indoor `Room.ID` without triggering a reset.
    - During active gameplay (`ProgramState.Playing`), each indoor room group is evaluated by `RegionTemperatureCoordinator.ShouldResetRoomOnRegionChange`:
      - If the room has `< 2` units, or all units previously belonged to the same known indoor room (`PreviousIndoorRoomId >= 0`) and had matching target temperatures (within `0.001°C` tolerance), **no reset occurs**; each unit re-evaluates its environment and enforces stabilization if ON and powered.
      - If the room has `>= 2` units and they came from different previous indoor rooms, an outdoors unit became indoors alongside another unit, or their target temperatures differ:
        1. Reset every stabilizer in that room to `Props.defaultTargetTemperature` (`21°C`).
        2. Re-evaluate every unit with `forceImmediate: true` (immediately updating stabilized room temperature if active).
        3. Send a `LetterDefOf.ThreatSmall` notification via `TemperatureResetNotifier.SendTemperatureResetLetter` listing all affected buildings (sorted deterministically by `Position.x`, `Position.z`, `thingIDNumber`) with their coordinates `(x, z)` and `LookTargets`.
  - If a unit's cell becomes outdoors (`room == null || room.UsesOutdoorTemperature`), it transitions immediately to the **Outdoors / Disabled** state (`0W`, thermal halt, disabled texture). Returning indoors restores normal texture, power draw, and thermal operation.
- **Fallback Multi-Unit Conflict Resolution (`StabilizationConflictResolver`):**
  - If multiple active Stabilization-ON units in the same room transiently hold differing `targetTemperature` values (e.g., before synchronization or from legacy saves), `TryGetStabilizedTargetTemperature` resolves deterministically by selecting the active unit with the highest monotonic `SequenceNumber` (`StabilizationSequence`), preventing oscillation.

### 6.6 Persistence (`ExposeData`)
`CompTempStabilizer.PostExposeData()` serializes via `Scribe_Values.Look`:
- `targetTemperature` (`float`, default `Props.defaultTargetTemperature` = `21f`)
- `stabilizationEnabled` (`bool`, default `false`)
- `hasUserSetStabilization` (`bool`, default `false`)
- `stabilizationSequence` (`long`, default `0L`; on load, values `<= 0` receive `StabilizationSequence.Next()`, and `StabilizationSequence.Observe(sequence)` advances the global sequence counter)

---

## 7. Building Gizmos Specification

In addition to standard vanilla building Gizmos (e.g., Deconstruct, Build Copy, Power/Flick if applicable), the building exposes **only** the following two custom Gizmos:

> [!IMPORTANT]
> Vanilla `-10°C`, `-1°C`, `+1°C`, and `+10°C` target-temperature Gizmos from `CompTempControl` MUST NOT be present.

### 7.1 Set Room Temperature (`Command_Action`)
- **Type:** Standard action Gizmo (`Command_Action`)
- **Label:** `Set room temperature` (localized via Keyed XML)
- **Description:** Explains opening the Set Temperature dialog to configure the target room temperature.
- **Icon:** `UI/Commands/SetRoomTemp`
- **Action:** Opens `Dialog_SetRoomTemperature` (`onlyOneOfTypeAllowed = true`) bound to the inspected building and all currently selected `CompTempStabilizer` instances; confirming on `<Apply>` updates all selected stabilizers and synchronizes every stabilizer sharing each target's indoor room (deduplicating repeated room IDs), while dismissing via the top-right `X` button or `Esc` closes without applying changes.

### 7.2 Room Temperature Stabilization (`Command_Toggle`)
- **Type:** Toggle Gizmo (`Command_Toggle`)
- **Label:** `Room temperature stabilization` (localized via Keyed XML)
- **Description:** Explains toggling immediate & constant room temperature stabilization (`1500W` when ON, `50W` vanilla-rate operation when OFF).
- **Icon:** `UI/Commands/StabilizeRoomTemp`
- **State Machine by Research:**
  1. **Before `"Temperature Stabilization"` (`TempStabilizer_TemperatureStabilization`) research is completed:**
     - `isActive`: Always returns `false` (`OFF`).
     - `Disabled`: `true` (`command.Disable(reason)` — grayed out with tooltip stating `"Requires research: Temperature Stabilization"`).
     - `toggleAction`: No-op while disabled.
  2. **Once `"Temperature Stabilization"` research is completed:**
     - `Disabled`: `false` (enabled).
     - **Default Value:** `ON` (`true`).
       - Buildings constructed after research completion initialize with `stabilizationEnabled = true`.
       - Buildings constructed prior to research completion automatically default to `stabilizationEnabled = true` upon research completion if `!hasUserSetStabilization`.
     - **Toggling:** Sets `stabilizationEnabled = !stabilizationEnabled`, sets `hasUserSetStabilization = true`, updates `CompPowerTrader.PowerOutput` (`-1500f` vs `-50f`), and if turned `ON` while indoors and powered, immediately transitions `room.Temperature = targetTemperature`.

---

## 8. Set Room Temperature Dialog UI (`Dialog_SetRoomTemperature`)

### 8.1 Visual Layout
Exact component layout matching `req.md`:

```text
Set Temperature                   [X]

[-10][-1] |21| [+1][+10]
    <Apply> <Reset>
```

- Title header: `Set Temperature` (with top-right `[X]` close button)
- Middle row (horizontally aligned):
  - Button `[-10]`
  - Button `[-1]`
  - Editable numeric input field `|21|` (displays current buffered temperature)
  - Button `[+1]`
  - Button `[+10]`
- Bottom row (horizontally centered):
  - Button `<Apply>`
  - Button `<Reset>`

### 8.2 Behavioral Rules & Window Flags
1. **Forced Pause Invariant & Window Configuration:**
   - Fixed initial size `360 x 168`, `draggable = true`, `onlyOneOfTypeAllowed = true`, `doCloseButton = false`.
   - While the dialog is open, the game **must remain forcibly paused** until `<Apply>` is clicked or the dialog is cancelled via `Esc` or the top-right `X` button:
     - `forcePause = true;`
     - `absorbInputAroundWindow = true;`
     - `closeOnClickedOutside = false;`
     - `closeOnCancel = true;` (allows `Esc` to close the dialog without applying changes)
     - `closeOnAccept = false;` plus empty `OnAcceptKeyPressed()` override (prevents `Enter` from closing without explicit `<Apply>`)
     - `doCloseX = true;` (shows the top-right `X` button, which closes the dialog without applying changes)
2. **Numeric Input Field:**
   - Rendered via `Widgets.TextField` backed by `SetTemperatureDialogModel`, initialized with the primary building's `TemperatureControlConfig`.
   - Accepts **only integer numeric characters** (ASCII digits `0-9` and optional leading `-`); non-numeric characters are filtered out immediately via `StabilizationCalculator.SanitizeNumericInput`.
   - **Bounds:** Minimum `-273`, Maximum `2000`.
   - **Default Value:** `21` (matching vanilla `CompProperties_TempControl.defaultTargetTemperature`).
   - Direct typing updates the dialog buffer and records valid parsed values as fallback; out-of-range values are clamped to `[-273, 2000]` on step button clicks and on `<Apply>`. Empty or `"-"` input falls back to the last valid temperature.
3. **Adjustment Buttons (`-10`, `-1`, `+1`, `+10`):**
   - Clicking a button parses the current buffer (falling back to the last valid temperature if temporarily empty or `"-"`), adds the button delta (`-10`, `-1`, `+1`, `+10`), clamps to `[-273, 2000]`, and updates both the fallback value and text buffer string.
4. **`<Reset>` Button:**
   - Resets the dialog's fallback value and text buffer to the configured default temperature (`21`).
   - **Must NOT close the dialog.**
   - Does not unpause the game.
5. **`<Apply>` Button:**
   - Validates and clamps the input field value to `[-273, 2000]`.
   - Commits the confirmed temperature to all selected building(s) and synchronizes all other stabilizers sharing the same indoor room(s) (skipping duplicate room updates).
   - If Stabilization is `ON`, indoors, and powered, immediately sets `room.Temperature = targetTemperature`.
   - Closes the dialog (`Close()`), releasing `forcePause`.
6. **Cancel Actions (`X` Button / `Esc` Key):**
   - Clicking the top-right `X` button or pressing `Esc` closes the dialog (`Close()`), releasing `forcePause`, **without** committing or applying any changes to the target stabilizers.

---

## 9. Performance, Concurrency, and Testing Requirements

### 9.1 Performance & Complexity
- **Avoid per-tick full-map scans:** Never iterate over all map cells or all buildings inside `Tick()` or `EqualizeTemperature`.
- **O(1) Map Tracker Cache:** `RoomStabilizationTracker.ForMap(Map?)` uses a thread-safe `ConditionalWeakTable<Map, RoomStabilizationTracker>` and `CompTempStabilizer` caches its tracker reference on spawn to eliminate per-tick linear scans of `Map.components`.
- **Lock-Free Zero-Allocation Room Lookup:** `RoomStabilizationIndex<T>` publishes immutable per-room snapshot arrays (`T[]`) on write so `TryGetStabilizedTargetTemperature` resolves active rooms in O(1) time with zero heap allocations and no lock contention on hot paths.
- **Zero-Allocation Thermal Patches & Reusable UI Buffers:** `EqualizeTemperaturesThroughBuilding` deduplicates adjacent room IDs on the stack (`stackalloc`), `SanitizeNumericInput` avoids heap allocation for already-valid inputs and guards `stackalloc` length against stack overflow, and `PlaceWorker_TempStabilizer.DrawGhost` reuses a synchronized `List<IntVec3>` buffer.
- **Graphic Caching:** Cache resolved disabled `Graphic_Multi` instances per building instance (invalidated on `Notify_ColorChanged`) to avoid per-frame database lookups.

### 9.2 Thread Safety
Per project coding rules (`general/SKILL.md` and `refactoring/SKILL.md`):
- Pure core models (`TemperatureControlModel`, `SetTemperatureDialogModel`, `StabilizationSequence`, `RoomStabilizationIndex<T>`) synchronize mutable state via `lock`, `Interlocked`, or copy-on-write snapshots so concurrent reads/updates cannot race or corrupt state.
- RimWorld integration classes (`Building_TempStabilizer`, `CompTempStabilizer`, `RoomStabilizationTracker`, `PlaceWorker_TempStabilizer`) synchronize shared visual/runtime/index state and use atomic `Interlocked` guards for single-tick deduplication and room-update re-entrancy.
- `TryGetStabilizedTargetTemperature` evaluates each stabilizer from a single atomic `StabilizerStateSnapshot`, eliminating TOCTOU races between activity checks and target reads.

### 9.3 Testing Strategy
- **Unit Tests (`TempStabilizer.Tests`, xUnit):**
  - Executed via `dotnet test --no-restore -c Debug` in CI ([test.yml](file:///d:/SteamLibrary/steamapps/common/RimWorld/Mods/TempStabilizer/.github/workflows/test.yml)).
  - Test suites covering `TempStabilizer.Core` and XML/asset integrity:
    - `StabilizationCalculatorTests`: Temperature clamping (standard & custom bounds, NaN/Infinity), partial numeric validation, zero-allocation & long-input sanitization, dialog stepping, power calculation, and vanilla heater/cooler efficiency & delta computation.
    - `TemperatureControlModelTests`: Research-gated stabilization defaults, `TemperatureControlConfig` overrides, snapshot activity checks, `LoadState` sequence advancement, and parallel thread-safety stress tests.
    - `StabilizationConflictResolverTests` & `SetTemperatureDialogModelTests`: Enumerable and `ReadOnlySpan` conflict resolution, dialog step/reset/confirm flows, custom config bounds, and parallel dialog concurrency tests.
    - `RegionTemperatureCoordinatorTests`: New-placement room temperature adoption and region-change reset detection across merges, outdoor transitions, and temperature mismatches.
    - `RoomStabilizationIndexTests`: Room registration, room transfer, empty-room cleanup, snapshot immutability, and high-concurrency read/write/remove stress tests.
    - `BuildingDefinitionsTests`: XML inheritance/properties verification for all three variants, directional texture & mask presence for wall-mounted units, and required `Keyed` localization keys (including region-change reset letter keys) across all 3 languages.
- **In-Game Integration Verification (RimWorld 1.7):**
  - Placement allowed indoors on raw rock, soil, water, and constructed floors; rejected outdoors or when overlapping the same variant/altitude layer.
  - Wall-mounted placement allowed only indoors against a supporting wall side (`loc + rot.FacingCell`); rejected away from walls or against non-supporting objects (doors/furniture).
  - Region/room overlay visible during placement and selection.
  - Passability & pathCost verification across all 3 variants (`Stand` incurs path cost; `Wall` and `Floor` have zero path cost).
  - Wall destruction causing outdoor exposure -> immediate operation stop (`0W`) & disabled texture switch; wall reconstruction -> operation resume, normal texture switch, immediate temperature transition.
  - Same-room placement and UI temperature updates synchronize all stabilizers in the same indoor room.
  - Wall destruction/construction merging rooms with multiple stabilizers -> target temperatures reset to `21°C` and `ThreatSmall` letter sent with affected building coordinates and jump-to targets.
  - Absence of vanilla `-10/-1/+1/+10` Gizmos; forced pause during dialog open until `<Apply>`, `Esc`, or `X`, with `Esc` and `X` discarding edits.

---

## 10. Acceptance Criteria Summary

1. All 3 variants (`Stand`, `Wall`, `Floor`) are `1x1`, rotatable, passable (only `Stand` incurs normal building path cost), stuffable (`Stony` & `Metallic`), require `1` Advanced Component, unlocked by `Air conditioning`, categorized under `Temperature`, and placeable anywhere indoors regardless of terrain or flooring (with `Wall` additionally restricted to mounting against a supporting wall side, and duplicate same-layer stabilizers rejected).
2. Selecting or placing any variant highlights its containing room/region just like vanilla HVAC devices.
3. Only the two custom Gizmos (`Set room temperature`, `Room temperature stabilization`) appear alongside standard non-temperature building Gizmos (including flickable power toggle); vanilla `±1°C` / `±10°C` Gizmos are excluded.
4. `Temperature Stabilization` research (`Spacer`, cost `800`, prerequisite `Air conditioning`) unlocks the stabilization toggle, which defaults to `OFF` & disabled beforehand and `ON` & enabled afterward.
5. Stabilization `OFF` consumes `50W` and heats/cools at vanilla heater/cooler rates; stabilization `ON` consumes `1500W`, transitions room temperature immediately, and holds it constant while operational.
6. Room exposure to outdoors halts operation (`0W`) and switches to the disabled texture; returning indoors resumes operation and restores the normal texture.
7. Multiple stabilizers in the same indoor room stay synchronized on new placement and UI edits; if a region/room topology change brings multiple stabilizers together from different rooms, from outdoors into an occupied room, or with mismatched targets, all units in that room reset to `21°C` and the player receives a `ThreatSmall` letter listing the affected buildings and coordinates.
8. `Set Temperature` dialog enforces forced pause until `<Apply>`, `Esc`, or `X`, validates integer numeric input in `[-273, 2000]` (default `21`), supports `[-10]`, `[-1]`, `[+1]`, `[+10]`, `<Reset>` (without closing), `<Apply>` (confirming and synchronizing temperature across the room), and `X` / `Esc` (closing without applying changes).
9. Textures and language definitions are stored under `Textures/` and `Languages/` at the mod root (loaded via `LoadFolders.xml` with `<li>/</li>`) and shared across versions; English (`English`, default), Taiwanese Traditional Chinese (`ChineseTraditional`), and Japanese (`Japanese`) translations are fully provided via `Keyed` and `DefInjected` XML files.
