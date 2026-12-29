# Prismalia — Technical Architecture Specification (`docs/ARCHITECTURE.md`)

## 1. Assembly Dependency Graph (`.asmdef` Isolation)

All production code lives under `Assets/_Prismalia/` with strict single-direction assembly references. Cyclic dependencies and direct `Assembly-CSharp` coupling are prohibited.

```mermaid
flowchart TD
    UI["Prismalia.UI (UI Toolkit HUD & Outpost Presenter)"] --> Combat["Prismalia.Combat (Colossal Beast Weak-Points & Tiered Projectiles)"]
    UI --> Outpost["Prismalia.Outpost (4m Modular Grid & Automated Forges)"]
    UI --> Traversal["Prismalia.Traversal (Glide / Climb / Updraft Locomotion FSM)"]
    World["Prismalia.World (Chunk Streaming & Confluence Valley Director)"] --> Combat
    World --> Outpost
    World --> Traversal
    Combat --> Traversal
    Combat --> Outpost
    Combat --> Rendering["Prismalia.Rendering (Master Palette, URP Volume & Custom Shaders)"]
    Outpost --> Rendering
    Traversal --> Rendering
    Combat --> Core["Prismalia.Core (Pure C# | noEngineReferences: true | MIT)"]
    Outpost --> Core
    Traversal --> Core
    Rendering --> Core
```

## 2. Pure-C# Incremental & Persistence Core (`Prismalia.Core`)

* **`BigDouble` Value Type (`readonly struct`)**:
  * Represents values from $0$ up to $10^{308+}$ (and normalized mantissa $\times 10^{\text{exponent}}$ up to $10^{9,000,000,000}$) with zero heap allocations (`IEquatable<BigDouble>`, `IComparable<BigDouble>`, pre-allocated unit suffix table `K`, `M`, `B`, `T`, `Qa`, `Qi`).
  * Rejects `NaN` and `Infinity` at construction boundaries to guarantee deterministic simulation and save-file safety.
* **Escalation Tier Model**:
  * Computes continuous DPS/forge output alongside discrete **Tier Breakthroughs** (`Tier 1: Awakening` ➔ `Tier 2: Resonance` ➔ `Tier 3: Transcendence`) that unlock extra projectile volley counts, updraft lift multipliers, and HDR shader emission intensities.
* **Hardened Save Envelope (`SaveEnvelopeValidator`)**:
  * Wraps serialized JSON DTOs with schema version, UTC timestamp, domain bounds clamping, path-traversal guard, and SHA-256 payload digest verification.

## 3. URP Optical & Shader Architecture (`Prismalia.Rendering`)

To deliver a translucent, vivid, delicate world fusing **Wa** (vermilion shrines), **Chuu** (jade karst spires), and **You** (alabaster stained-glass cathedrals):

1. **Single-Source Palette (`PrismaliaPalette.cs`)**:
   * Centralizes all chromatic constants (`CeladonMist #BCE7F5`, `TranslucentJade #3FB89B`, `ToriiCinnabar #E85A4F`, `AlabasterIvory #F6F1E7`, `PrismCyan #5CE1E6`, `AuroraRose #FF9CEE`, `TwilightIndigo #3D4675`, `MorningGold #FFF4DC`).
2. **Custom URP HLSL Shader (`Prismalia/TranslucentStylizedLit`)**:
   * **Half-Lambert Chromatic Ramp**: Maps shadowed surfaces cleanly into `TwilightIndigo (#3D4675)` rather than muddy black.
   * **View-Light Subsurface Scattering Approximation**: Evaluates $\max(0, \langle V, -L \rangle)^p$ tinted by transmission color so foliage, blossom canopies, glider wings, and thin stonework glow delicately when backlit.
   * **Fresnel Rim & Aerial Perspective Blend**: Adds subtle sky-colored rim separation and distance-based celadon mist integration.
3. **Custom URP HLSL Shader (`Prismalia/IridescentCrystal`)**:
   * Spectral cosine phase shift driven by $\langle N, V \rangle$ + HDR emission for monster weak-point prism cores and aether conduits.

## 4. Open-World Scalability Path

* **Additive Grid Streaming Ready**: Persistent systems (`Player`, `CameraRig`, `GlobalVolume`, `GameDirector`) stay decoupled from chunk geometry so each biome cell (`Chunk_X_Y`) can stream additively and be authored concurrently across Git worktrees without YAML scene conflicts (`UnityYAMLMerge` configured).
