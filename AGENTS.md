# Prismalia — Project Constitution & Agent Guidelines (`AGENTS.md`)

When building gameplay, feel, audio, shell, or live features, load the `craft-game-floors` skill; if it isn't installed, ask the user whether to run `unity skill install <client>` (ask: never run it without a yes).

## 1. Legal, IP Clean-Room & Security Mandates (Public Commercial Portfolio)

1. **Zero Asset Store Redistribution**: Never commit Unity Asset Store standard-EULA packages to this public repository. Only original code/shaders/Blender meshes, documented `CC0`/`MIT`/`Apache-2.0` assets (`THIRD_PARTY_NOTICES.md`), and clean-room generated assets logged in `ASSET_PROVENANCE.md` may be tracked.
2. **Clean-Room Prompting & Naming**: Never include third-party game titles, copyrighted character names, trademarks, or living artist names in prompts, comments, identifiers, or documentation.
3. **Zero Secrets & Privacy**: Never write API keys, tokens, personal email addresses, or Unity Cloud IDs (`cloudProjectId` / `organizationId`) into tracked files. Keep Git author email set to `241403648+omotimo@users.noreply.github.com`.
4. **Secure Serialization**: Never use `BinaryFormatter` or untyped polymorphic deserializers. Always validate numeric ranges (`!double.IsNaN`, `!double.IsInfinity`, domain min/max) and canonicalize file paths on load.

## 2. Art Bible (`Palette.cs` Single Source of Truth)

* **Style**: Luminous translucent painterly fantasy fusing Japanese (`Wa`), Chinese (`Chuu`), and Western (`You`) architectural silhouettes under celadon aerial perspective and colored indigo shadows (`#3D4675` — pure black shadows `#000000` are forbidden).
* **Master Palette**:
  * `CeladonMist` (`#BCE7F5`) — Sky horizon & aerial distance fog
  * `TranslucentJade` (`#3FB89B`) — Foliage, karst moss, Chuu glazed tiles, updraft streams
  * `ToriiCinnabar` (`#E85A4F`) — Wa vermilion timber, torii gates, fire resonance
  * `AlabasterIvory` (`#F6F1E7`) — You Gothic stonework, arches, cloud highlights
  * `PrismCyan` (`#5CE1E6`) & `AuroraRose` (`#FF9CEE`) — Glider wings, aether conduits, monster weak-point crystals, HDR bloom accents
  * `TwilightIndigo` (`#3D4675`) — Universal shadow tint
  * `MorningGold` (`#FFF4DC`) — Warm directional sunlight (`intensity ~1.25`, `elevation ~42°`)
* All runtime materials, UI styles, particles, and lighting scripts MUST reference `Prismalia.Rendering.PrismaliaPalette` rather than hardcoded `Color.*` literals.

## 3. AAA Engineering & Performance Standards

* **Strict Assembly Boundaries (`.asmdef`)**:
  * `Prismalia.Core` (`noEngineReferences: true`): Pure C# incremental math (`BigDouble`), deterministic economy/forge graph, event bus, and save-envelope integrity. Zero `UnityEngine` dependency.
  * `Prismalia.Rendering`: `PrismaliaPalette`, cached `Shader.PropertyToID` constants, URP Volume & material controllers.
  * `Prismalia.Traversal`: Hierarchical state machine for Grounded, WallClimb, Gliding, DiveBoost, and Updraft physics.
  * `Prismalia.Outpost`: 4m×3m modular architectural snap grid, aether conduit network, automated forge production, artificial updraft spires, and resonance turrets.
  * `Prismalia.Combat`: Multi-part giant monster weak-point crystals, aerial plunge/resonance attacks, tiered projectile escalation, and pooled compact damage numbers (`12.4M`).
  * `Prismalia.UI`: UI Toolkit HUD & Outpost/Upgrade presentation.
* **Zero Hot-Path GC Allocations**: Inside `Update`, `FixedUpdate`, and `LateUpdate`, forbid `LINQ`, string concatenation/interpolation, boxing, `GetComponent`, `FindObjectsByType`, and uncached shader property strings.
* **Verification Gate**: Every feature pass must compile cleanly (`unity command console status` = 0 errors), pass EditMode/PlayMode unit tests, and pass the 6-axis `Visual Scorecard` (`>= 3/5` on all axes, targeting `4-5/5`).
