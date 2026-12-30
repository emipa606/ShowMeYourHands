# GitHub Copilot Instructions for Show Me Your Hands Mod

## Overview and Purpose
Show Me Your Hands is a RimWorld mod that enhances the visual experience of the game by displaying pawns' hands on their weapons when they are drafted. This mod aims to provide a more immersive and realistic gameplay experience, and is compatible with both vanilla and modded weapons.

## Key Features and Systems

- Dynamic hand positioning based on weapon graphics
- Caching of hand position calculations to minimize performance impact
- Hand size follows the pawn's body size (including Big and Small genes); the cached size is refreshed about once a second
- Each enabled race has a hand size multiplier slider (10-300%) in the race settings, for races drawn smaller or larger than their body size
- Melee weapon hands are hidden when Melee Animation or Kindred is loaded, since those mods draw their own. Kindred is only detected by package ID; its author does not allow AI tools to read or use its files
- Hands are hidden for pawns wearing an exosuit from Exosuit Framework (any apparel of type `Exosuit.Exosuit_Core`)



- "Always show hands" follows the body position, facing, angle and altitude of lying pawns; hands are not drawn when the bed hides the sleeper's body (`bed_showSleeperBody`) or the pawn is hidden from the player
- Per-race toggle, on by default for Humanlike races and Fortified framework humanlike mechs; custom hand body parts are recognized through the `Hands` body part group
- Mod-settings for each weapon, which can be exported and included in other mods for native support
- Compatibility with various mods, including Enable Oversized Weapons, Yayo's Combat 3, Yayo's Combat 3 , Yayo's Animation, RunAndGun, Dual Wield, Combat Extended, and Melee Animation

## Coding Patterns and Conventions

- Use of Harmony patching to modify existing RimWorld code
- XML integration to define hand positions and other mod settings
- C# code to handle caching and dynamic calculation of hand positions

## XML Integration

The mod uses XML files to define hand positions for various weapons and mods. These XML files are located in the `Defs\HandPositions` folder and follow a specific structure. Each XML file contains one or more `WHands.ClutterHandsTDef` elements, which define the hand position for a specific weapon or mod.

## Harmony Patching

The mod uses Harmony patching to modify existing RimWorld code. Harmony is a modding framework that allows developers to modify the behavior of existing code without modifying the original codebase. In this mod, Harmony is used to patch methods related to rendering pawns and weapons, in order to display the hands on the weapons.

## Suggestions for Copilot

- Use Harmony patching to modify existing RimWorld code
- Use XML integration to define hand positions and other mod settings
- Use caching and dynamic calculation of hand positions to minimize performance impact
- Ensure compatibility with various mods, including Enable Oversized Weapons, Yayo's Combat 3, Yayo's Combat 3 , Yayo's Animation, RunAndGun, Dual Wield, Combat Extended, and Melee Animation.

## Project Solution Guidelines
- Relevant mod XML files are included as Solution Items under the solution folder named XML, these can be read and modified from within the solution.
- Use these in-solution XML files as the primary files for reference and modification.
- The `.github/copilot-instructions.md` file is included in the solution under the `.github` solution folder, so it should be read/modified from within the solution instead of using paths outside the solution. Update this file once only, as it and the parent-path solution reference point to the same file in this workspace.
- When making functional changes in this mod, ensure the documented features stay in sync with implementation; use the in-solution `.github` copy as the primary file.
- In the solution is also a project called Assembly-CSharp, containing a read-only version of the decompiled game source, for reference and debugging purposes.
- For any new documentation, update this copilot-instructions.md file rather than creating separate documentation files.


## Temporary files

- Do not create temporary files, build output, test artifacts, or Copilot session
  folders inside the mod root.
- Store temporary artifacts under `%USERPROFILE%\CopilotTemp\[modname]`.
- Direct build and test output there as well, without changing project settings.
- Clean up task-specific temporary artifacts when finished.

## Hard rules (must follow)
- Do NOT run commands that modify the repo (no git commit, git apply, dotnet format) unless explicitly asked.
- Prefer minimal reads: read only the smallest code region needed (around the suspicious lines).
- Use SonarQubeMCP to query SonarQube issues and quality gates for this project before addressing SonarQube findings.
- Use RimworldMCP to inspect RimWorld logs, exceptions, loaded mods, and game definitions when relevant.
- Use ModIssuesMCP's `get_mod_issues` tool to retrieve this mod's Trello issues when requested. Pass the absolute mod root containing `About\About.xml` as `mod_path`, not the `Source` folder; if unsure, ask the user. Check the freshness metadata; cached issues may not be current.
- MCP tools may require enabling or approval in Visual Studio. Report unavailable tools or errors rather than guessing results.

