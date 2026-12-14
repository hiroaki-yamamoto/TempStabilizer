---
id: spec
title: Detailed Specification Document
type: specification
status: draft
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
│   ├── Buildings/                      # RimWorld Thing/Building/Comp implementations
│   ├── PlaceWorkers/                   # Placement validation and room overlay rendering
│   ├── UI/                             # Set Room Temperature dialog
│   ├── Patches/                        # Harmony patches for temperature uniformity & room transitions
│   └── TempStabilizerMod.cs            # Mod entry point & Harmony initialization
└── TempStabilizer.Tests/               # Unit test project (xUnit/NUnit) executed by CI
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
- **Placement Failure Messages:** Indoor-only placement error, duplicate-in-cell placement error.
- **Gizmo Labels & Descriptions:** `Set room temperature`, `Room temperature stabilization`, disabled reason (`Requires research: Temperature Stabilization`).
- **Dialog UI Labels (`Set Temperature`):** Title (`Set Temperature`), `<Close>`, `<Reset>`.
- **Inspect Pane Status Strings:** Current target temperature, stabilization mode (`ON` / `OFF`), disabled state reason (e.g., outdoors / unpowered).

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
- `comps`:
  - `CompProperties_Power`:
    - `compClass`: `CompPowerTrader`
    - `basePowerConsumption`: `50`
  - `TempStabilizer.Buildings.CompProperties_TempStabilizer`:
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
   - Wall-mounted and Floor-mounted (`isEdifice = false`) must still reject placing another `TempStabilizer` of the same variant (or overlapping wall-mounted/floor-mounted unit in the same cell with the same layer) so identical units cannot be stacked invisibly on one tile.
5. **Wall-Side Requirement for Wall-Mounted (`TempStabilizer_Wall`):**
   - In addition to the common indoor-only and duplicate-cell rules enforced by `PlaceWorker_TempStabilizer`, `TempStabilizer_Wall` sets `<isAttachment>true</isAttachment>` and attaches RimWorld's built-in `Placeworker_AttachedToWall`.
   - Placement is allowed only when `loc + rot.FacingCell` contains a supporting wall or natural rock (`supportsWallAttachments == true` and `Fillage == FillCategory.Full`) and no other wall attachment occupies the same `(loc, rot)` face.
   - `Designator_Place` automatically snaps `rot` toward an adjacent wall during placement, `TempStabilizer_Wall` directional textures (`_north`, `_east`, `_south`, `_west`) align against the corresponding wall side (`loc + rot.FacingCell`), and wall power conduits connect through the attached wall.

### 5.2 Region / Room Overlay (`DrawGhost`)
- Implemented in `PlaceWorker_TempStabilizer.DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing? thing = null)`:
  - Retrieve `Room? room = center.GetRoom(Find.CurrentMap);` (or `thing?.Map ?? Find.CurrentMap`).
  - If `room != null && !room.UsesOutdoorTemperature`, render the room boundary highlight using `GenDraw.DrawFieldEdges(room.Cells.ToList(), ...)` (matching vanilla `PlaceWorker_Heater` / `PlaceWorker_Cooler` behavior, e.g., white/blue-tinted edges for enclosed rooms, or omitting/graying when outdoors).
  - Because `<drawPlaceWorkersWhileSelected>true</drawPlaceWorkersWhileSelected>` is set on `TempStabilizer_Base`, selecting an already-built `TempStabilizer` automatically invokes `DrawGhost` to display the containing region/room overlay.

---

## 6. Runtime Architecture & Temperature Stabilization Logic

### 6.1 Architectural Separation (SOLID & Testability)
To adhere to SOLID principles and enable automated CI testing (`dotnet test`) without requiring a live RimWorld game loop:

1. **Pure Domain Layer (`TempStabilizer.Core`):**
   - `TemperatureControlModel`: Holds `TargetTemperature` (`[-273, 2000]`, default `21`), `StabilizationEnabled` (`bool`), `HasUserSetStabilization` (`bool`), `IsIndoors` (`bool`), `IsPowered` (`bool`).
   - `StabilizationCalculator`: Pure, deterministic, stateless/thread-safe functions for:
     - Clamping and validating temperature inputs (`ClampTemperature(double value) -> [-273, 2000]`).
     - Computing power draw (`50W` when operational and stabilization OFF; `1500W` when operational and stabilization ON; `0W` when disabled/outdoors or unpowered).
     - Computing vanilla-equivalent heating/cooling temperature delta (`ComputeVanillaTempDelta(ambientTemp, targetTemp, roomCellCount, energyPerSecond)`) when stabilization is OFF.
     - Resolving multi-stabilizer conflict in a single room (see Section 6.5).
2. **RimWorld Integration Layer (`TempStabilizer.Buildings`, `TempStabilizer.Patches`, `TempStabilizer.UI`):**
   - `Building_TempStabilizer` (inherits `Building`): Manages graphics switching (normal vs. disabled texture), `SpawnSetup`, `DeSpawn`, `Tick`, and `ExposeData`.
   - `CompTempStabilizer` (inherits `ThingComp`): Owns `TemperatureControlModel`, power consumption updates on `CompPowerTrader`, Gizmos, and room temperature interaction.
   - `RoomStabilizationTracker` (`MapComponent` + Harmony patches): Maintains a thread-safe per-map registry mapping `Room.ID` -> active stabilizers for O(1) lookup during room temperature ticks.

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
When `StabilizationEnabled == false` and the building is indoors and powered:
- Acts as a **bidirectional** indoor HVAC device (capable of both cooling and heating toward `TargetTemperature`).
- Rate of temperature change and thermal output match **vanilla coolers and heaters**:
  - **Heating (`room.Temperature < targetTemperature`):**
    - Uses vanilla `Building_Heater` energy characteristics (`energyPerSecond = 21f`, converted via `GenTemperature.ControlTemperatureTempChange(Position, Map, energyLimit, targetTemperature)`).
    - Adds the resulting temperature delta to `room.Temperature`, clamped so it does not exceed `targetTemperature`.
  - **Cooling (`room.Temperature > targetTemperature`):**
    - Uses vanilla `Building_Cooler` energy characteristics (`energyPerSecond = -21f` scaled by vanilla cooler efficiency curve based on temperature difference, without requiring an exterior exhaust side since the unit operates purely indoors).
    - Applies the resulting negative temperature delta via `GenTemperature.ControlTemperatureTempChange`, clamped so it does not drop below `targetTemperature`.
  - **At Target (`room.Temperature == targetTemperature`):** No thermal change applied.
- Power consumption remains **`50W`** (`PowerOutput = -50f`).

### 6.4 Mode B: Room Temperature Stabilization = ON (`1500W`)
Requires `TempStabilizer_TemperatureStabilization` research completed. When `StabilizationEnabled == true`, indoors, and powered:
1. **Immediate Transition:**
   - Immediately upon placement, enabling stabilization, changing `targetTemperature`, transitioning to a new indoor `Room` ID, or recovering from outdoors to indoors:
     - Set `room.Temperature = targetTemperature` immediately (no gradual ramp-up).
2. **Temporal Uniformity (Constant Temperature Lock):**
   - As long as the building is not destroyed, remains indoors, and remains powered (`CompPowerTrader.PowerOn`), the room temperature **must not change** (immune to ambient outdoor swings, heat waves/cold snaps, wall bleed, adjacent open doors, pawns, fires, or other thermal emitters).
   - **Implementation via Harmony & `RoomTempTracker`:**
     - Maintain an O(1) lookup of active stabilizing rooms in `RoomStabilizationTracker` (`ConcurrentDictionary<int, ...>` keyed by `Room.ID` per `Map`, cleared/rebuilt cleanly on room updates).
     - Patch `RoomTempTracker.RoomTempTrackerTick` (Postfix and/or Prefix) and `Room.PushHeat` (Prefix/Postfix) via Harmony:
       - If the `Room` has at least one active, powered, stabilization-ON `Building_TempStabilizer`, enforce `room.Temperature = resolvedTargetTemperature` after any tick/equalization/heat push so temperature drift never persists for even a single rare tick.
       - Additionally, in `Building_TempStabilizer.Tick()` (or `TickRare()`), verify `room.Temperature` equals `resolvedTargetTemperature` as an invariant guard.
3. **Power Outage Handling:**
   - If `CompPowerTrader.PowerOn == false` (e.g., grid blackout, flicked off, insufficient power), stabilization stops until power is restored; normal thermodynamics resume for the room. When power returns, the room immediately transitions back to `targetTemperature`.

### 6.5 Region / Room Change Detection & Multi-Unit Conflict Resolution
- **Detecting Region/Room Changes:**
  - Cache `lastRoomId` and `lastIsIndoors` on `Building_TempStabilizer`.
  - Hook `RegionAndRoomUpdater.CreateOrUpdateRooms` (Harmony Postfix) or check in `Tick()` in O(1) (`Position.GetRoom(Map)`):
    - If `room == null || room.UsesOutdoorTemperature`: transition to **Outdoors / Disabled** state.
    - If `room != null && !room.UsesOutdoorTemperature`:
      - If transitioning from Outdoors -> Indoors, **or** `room.ID != lastRoomId` (e.g., wall destroyed merging two rooms, or wall built splitting a room):
        - Handle identically to a newly placed building: update `RoomStabilizationTracker` index, switch to normal texture if needed, and immediately apply stabilization (`room.Temperature = targetTemperature` if Stabilization ON and powered).
- **Multiple Stabilizers in the Same Room:**
  - If multiple active Stabilization-ON units occupy the same room:
    - If all share the same `targetTemperature`, lock to that temperature.
    - If they have differing `targetTemperature` values, resolve deterministically by taking the **most recently configured/spawned unit's** `targetTemperature` (tracked via a monotonic sequence counter `long lastModifiedTickOrSeq`) so behavior is predictable and never oscillates between units.

### 6.6 Persistence (`ExposeData`)
`CompTempStabilizer.PostExposeData()` must serialize via `Scribe_Values.Look`:
- `targetTemperature` (`float`, default `21f`)
- `stabilizationEnabled` (`bool`, default `false` before research / `true` after research)
- `hasUserSetStabilization` (`bool`, default `false`)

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
- **Action:** Opens `Dialog_SetRoomTemperature` bound to the selected building (if multiple `Building_TempStabilizer` instances are selected, binds to the primary unit and applies the confirmed target temperature to all selected units, or opens for the inspected instance—applying to all selected stabilizers on Close follows standard RimWorld multi-select ergonomics).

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
Set Temperature

[-10][-1] |21| [+1][+10]
    <Close> <Reset>
```

- Title header: `Set Temperature`
- Middle row (horizontally aligned):
  - Button `[-10]`
  - Button `[-1]`
  - Editable numeric input field `|21|` (displays current buffered temperature)
  - Button `[+1]`
  - Button `[+10]`
- Bottom row (horizontally centered):
  - Button `<Close>`
  - Button `<Reset>`

### 8.2 Behavioral Rules & Window Flags
1. **Forced Pause Invariant:**
   - While the dialog is open, the game **must remain forcibly paused** until the `<Close>` button is clicked:
     - `forcePause = true;`
     - `absorbInputAroundWindow = true;`
     - `closeOnClickedOutside = false;`
     - `closeOnCancel = false;` (prevents `Esc` from bypassing `<Close>`)
     - `closeOnAccept = false;` (prevents `Enter` from closing without explicit `<Close>`, or commits only via `<Close>`)
     - `doCloseX = false;` (hide the top-right `X` button so `<Close>` is the sole exit path)
2. **Numeric Input Field:**
   - Accepts **only numeric values** (digits and optional leading `-`, parsed via `Widgets.TextFieldNumeric` / custom validated numeric buffer).
   - **Bounds:** Minimum `-273`, Maximum `2000`.
   - **Default Value:** `21` (matching vanilla `CompProperties_TempControl.defaultTargetTemperature`).
   - Direct typing updates the dialog buffer; out-of-range values are clamped to `[-273, 2000]` on step button clicks and on `<Close>`.
3. **Adjustment Buttons (`-10`, `-1`, `+1`, `+10`):**
   - Clicking a button parses the current buffer (falling back to current saved `targetTemperature` if temporarily empty/`-`), adds the button delta (`-10`, `-1`, `+1`, `+10`), clamps to `[-273, 2000]`, and updates both the numeric value and text buffer string.
4. **`<Reset>` Button:**
   - Resets the dialog's numeric value and text buffer to the default temperature (`21`).
   - **Must NOT close the dialog.**
   - Does not unpause the game.
5. **`<Close>` Button:**
   - Validates and clamps the input field value to `[-273, 2000]`.
   - Commits the confirmed temperature to the target building(s)' `targetTemperature`.
   - If Stabilization is `ON`, indoors, and powered, immediately sets `room.Temperature = targetTemperature`.
   - Closes the dialog (`Close()`), releasing `forcePause`.

---

## 9. Performance, Concurrency, and Testing Requirements

### 9.1 Performance & Complexity
- **Avoid per-tick full-map scans:** Never iterate over all map cells or all buildings inside `Tick()` or `RoomTempTrackerTick`.
- **O(1) Room Lookup:** `RoomStabilizationTracker` indexes active stabilizing buildings by `Room.ID` in a lookup dictionary (`O(1)` lookup during `RoomTempTrackerTick` and `Room.PushHeat`).
- **Graphic Caching:** Pre-resolve and cache normal and disabled `Graphic` instances once per `ThingDef` / `Stuff` combination (or per building instance on `SpawnSetup`) to eliminate per-tick allocations and texture lookups.

### 9.2 Thread Safety
Per project coding rules (`general/SKILL.md`):
- Pure core calculators (`TemperatureControlModel`, `StabilizationCalculator`) must be immutable or synchronize mutable state safely.
- Shared registries/caches (e.g., `RoomStabilizationTracker` room-to-stabilizer mappings and graphic caches) must use thread-safe collections (`System.Collections.Concurrent.ConcurrentDictionary`) or explicit locking (`lock`) so concurrent reads/updates in multi-threaded execution or parallel test runners cannot race or corrupt state.

### 9.3 Testing Strategy
- **Unit Tests (`TempStabilizer.Tests`):**
  - Executed via `dotnet test --no-restore -c Debug` in CI ([test.yml](file:///d:/SteamLibrary/steamapps/common/RimWorld/Mods/TempStabilizer/.github/workflows/test.yml)).
  - Test coverage for `TempStabilizer.Core`:
    - Temperature clamping (`-273`, `2000`, out-of-bounds values, non-numeric input rejection).
    - Dialog state transitions (`-10`, `-1`, `+1`, `+10`, `Reset` preserving open state, `Close` committing).
    - Power consumption calculation (`50W` OFF, `1500W` ON, `0W` disabled/outdoors).
    - Research-gated stabilization default transition (`OFF` & disabled before research -> `ON` & enabled after research).
    - Vanilla-rate HVAC delta computation (both heating and cooling without overshooting `targetTemperature`).
    - Multi-stabilizer room conflict resolution and thread-safety stress tests.
- **In-Game Integration Verification (RimWorld 1.7):**
  - Placement allowed indoors on raw rock, soil, water, and constructed floors; rejected outdoors.
  - Wall-mounted placement allowed only indoors against a supporting wall side (`loc + rot.FacingCell`); rejected away from walls or against non-supporting objects (doors/furniture).
  - Region/room overlay visible during placement and selection.
  - Passability & pathCost verification across all 3 variants (`Stand` incurs path cost; `Wall` and `Floor` have zero path cost).
  - Wall destruction causing outdoor exposure -> immediate operation stop & disabled texture switch; wall reconstruction -> operation resume, normal texture switch, immediate temperature transition.
  - Wall destruction merging two indoor rooms -> immediate temperature stabilization of merged room.
  - Absence of vanilla `-10/-1/+1/+10` Gizmos; forced pause during dialog open until `<Close>`.

---

## 10. Acceptance Criteria Summary

1. All 3 variants (`Stand`, `Wall`, `Floor`) are `1x1`, rotatable, passable (only `Stand` incurs normal building path cost), stuffable (`Stony` & `Metallic`), require `1` Advanced Component, unlocked by `Air conditioning`, categorized under `Temperature`, and placeable anywhere indoors regardless of terrain or flooring (with `Wall` additionally restricted to mounting against a supporting wall side).
2. Selecting or placing any variant highlights its containing room/region just like vanilla HVAC devices.
3. Only the two custom Gizmos (`Set room temperature`, `Room temperature stabilization`) appear alongside standard non-temperature building Gizmos; vanilla `±1°C` / `±10°C` Gizmos are excluded.
4. `Temperature Stabilization` research (`Spacer`, cost `800`, prerequisite `Air conditioning`) unlocks the stabilization toggle, which defaults to `OFF` & disabled beforehand and `ON` & enabled afterward.
5. Stabilization `OFF` consumes `50W` and heats/cools at vanilla heater/cooler rates; stabilization `ON` consumes `1500W`, transitions room temperature immediately, and holds it constant while operational.
6. Room exposure to outdoors halts operation and switches to the disabled texture; returning indoors resumes operation and restores the normal texture; indoor region changes are handled identically to new placement.
7. `Set Temperature` dialog enforces forced pause until `<Close>`, validates numeric input in `[-273, 2000]` (default `21`), supports `[-10]`, `[-1]`, `[+1]`, `[+10]`, `<Reset>` (without closing), and `<Close>` (confirming temperature).
8. Textures and language definitions are stored under `Textures/` and `Languages/` at the mod root (loaded via `LoadFolders.xml` with `<li>/</li>`) and shared across versions; English (`English`, default), Taiwanese Traditional Chinese (`ChineseTraditional`), and Japanese (`Japanese`) translations are fully provided via `Keyed` and `DefInjected` XML files.
