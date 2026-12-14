---
id: req
title: Requirement Definition Document
---

# Overview
This project aims to create a building mod for RimWorld that achieves temporal uniformity of temperature and maintains a specified target temperature.

# Required Assets
- Textures representing the buildings
  - There are three building types: stand-mounted, wall-mounted, and floor-mounted.
  - All building types are rotatable.
  - All building types are passable. However, only the stand-mounted type incurs the same path cost as walking through a normal building.
  - All building types are represented in-game with a size of (WxH) = 1x1 tile.
  - Note that the construction material can be chosen from stone blocks or metals.
  - For all types, design appropriate textures based on the vanilla HVAC/air conditioning designs so that it is visually clear that the building can be used for both indoor cooling and heating.
  - Textures representing the disabled state (hereafter, "disabled textures") are also required for when a building's effect is invalidated, such as due to a destroyed wall.
- Icon files placed on Gizmos
  - Set room temperature button
  - Room temperature stabilization button
- Runtime code to stabilize indoor temperature
- Various Def files
- Language Def files (By default, English is selected):
  - English
  - Taiwanese (Traditional Chinese)
  - Japanese

# Non-Functional Requirements
- Each building is represented in-game with a size of (WxH) = 1x1 tile.
- There are three building types: stand-mounted, wall-mounted, and floor-mounted.
- All building types are rotatable.
- All building types can only be placed indoors.
  - As long as the location is indoors, the presence or type of floor foundation (terrain) and the presence or type of flooring are ignored.
  - In addition, the wall-mounted type can only be placed on the side of a wall.
- The construction material for the buildings can be chosen from stone blocks or metals.
  - However, all types commonly require 1 Advanced Component.
- The buildings are categorized under "Temperature".
- In addition to the vanilla Gizmos, the following Gizmos are placed on the buildings:
  - Set room temperature (standard Gizmo)
  - Room temperature stabilization (ON/OFF Gizmo)
- Do not include the vanilla Gizmos that adjust the target temperature up or down by 1℃ or 10℃.
  - Reason: A separate UI flow is provided for setting the temperature.

## Set Room Temperature Dialog UI

The temperature setting dialog presents the following components to the user. `[]` denotes a button, `||` denotes a text input field, and `<>` denotes a centered button.

```
Set Temperature

[-10][-1] |21| [+1][+10]
    <Close> <Reset>
```

# Functional Requirements

## Required Research
- Constructing the buildings requires the vanilla research "Air conditioning".
- Enabling the room temperature stabilization Gizmo requires "Temperature Stabilization".

### Temperature Stabilization
  - Prerequisite: Air conditioning
  - Tech level: Spacer
  - Required research cost: 800

## Buildings
  - Power consumption: 50W
    - 1500W when room temperature stabilization is enabled
  - When choosing a placement location, display an overlay showing which region the building will be placed in, just like other cooling and heating devices.
  - When a building is selected, display an overlay showing which region the building is placed in, just like other cooling and heating devices.
  - Once placed, the temperature of the room (region) containing the building changes toward the set target temperature.
    - The rate of change and output are as follows:
      - When room temperature stabilization is OFF: Same as vanilla coolers and heaters.
      - When room temperature stabilization is ON: Immediately transitions to the target temperature, and the room temperature does not change as long as the building is not destroyed.
  - If the region changes due to events such as wall destruction, handle it the same way as when a building is newly placed.
  - However, if the region becomes outdoors due to events such as wall destruction, stop the building's operation and switch its appearance to the disabled texture.
    - If the region containing the building becomes indoors again, resume operation and switch its appearance back to the normal texture.

## Building Gizmos
- Set room temperature button
  - Clicking this button opens the set room temperature dialog.
- Room temperature stabilization button
  - When the building is first unlocked, this button is grayed out, set to OFF, and disabled.
  - Once the "Temperature Stabilization" research is completed, this button becomes enabled.
    - In this state, the default value is ON.

## Set Room Temperature Dialog
- While the dialog is open, the game is forcibly paused, and this state is maintained until the Close button is clicked.
- The input field accepts only numeric values and is editable.
  - Minimum value is -273, maximum value is 2,000, and the default value is the default temperature used by vanilla cooling/heating devices.
  - Clicking the buttons on either side increases or decreases the value by the amount displayed on the button.
- Clicking the Close button confirms the target temperature.
- Clicking the Reset button reverts the target temperature to the default value.
  - The Reset button is not a Close button.
