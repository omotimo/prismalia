# Asset Provenance & IP Clean-Room Ledger (`ASSET_PROVENANCE.md`)

To maintain **AAA commercial legal compliance** in a **Public GitHub Repository**, every non-code asset committed to `prismalia` must have verifiable commercial and public-redistribution rights recorded in this ledger.

## 1. Mandatory Clean-Room & Redistribution Rules

1. **Strict Ban on Unity Asset Store Standard-EULA Commits**:
   * Assets governed by the standard Unity Asset Store EULA (paid or free) prohibit public source redistribution on GitHub.
   * Any non-redistributable local packages used during R&D must be placed strictly inside `Assets/Vendor_NonRedist/` (blocked by `.gitignore` and `pre-commit-gate.sh`).
2. **Clean-Room Prompting Standard (Zero Third-Party IP)**:
   * Any AI-assisted concept image, texture, audio clip, or 3D mesh committed to this repository must be created using **100% clean-room prompts** describing only physical, optical, musical, or historical architectural characteristics.
   * Referencing third-party game titles, copyrighted characters, studio names, trademarks, or living artists in prompts or code comments is strictly prohibited.
3. **Permitted Open Licenses**:
   * Third-party assets committed to the public repository are restricted to `CC0-1.0`, `MIT`, `Apache-2.0`, or `BSD-3-Clause`, with full attribution recorded in `THIRD_PARTY_NOTICES.md`. Copyleft licenses incompatible with commercial console/PC distribution (`GPL`, `AGPL`) and non-commercial licenses (`CC-BY-NC`) are prohibited.

---

## 2. Provenance Ledger

| Asset Path | Category | Creation Method / Origin | Clean-Room & Commercial Rights Status | Recorded Date |
| :--- | :--- | :--- | :--- | :--- |
| `docs/media/prismalia_hero_banner.jpg` | Documentation Art | Original generation via Gemini Nano Banana (`image-generator`) using strictly clean-room optical & architectural descriptors (zero third-party titles/names) | Clean-room verified; original project concept art | 2026-12-29 |
| `docs/media/ingame_*.png` | In-Engine Captures | Direct 1080p renders from `ConfluenceValley.unity` & streamed chunks in Unity 6000.7.1f1 URP | 100% original in-engine output (`© 2026 omotimo`) | 2026-12-31 |
| `Assets/_Prismalia/Shaders/*` | Shaders / HLSL | 100% original HLSL & URP Shader Graph authored in-house (`TranslucentStylizedLit`, `IridescentCrystal`, `WindFoliageLit`, `CrystalWaterCaustics`) | Proprietary original work (`© 2026 omotimo`) | 2026-12-31 |
| `Assets/_Prismalia/Scripts/*` | C# Source Code | 100% original C# authored in-house (`Core/` dual-licensed MIT) | Clean-room verified (`© 2026 omotimo`) | 2026-12-29 |
| `Assets/_Prismalia/Art/Procedural/*` | 3D Meshes / Materials | 100% original clean-room procedural 3D meshes (`Mesh_WaCurvedKasagi`, `Mesh_WaCurvedPagodaRoof`, `Mesh_GothicPointedArch`, `Mesh_GothicSpireCone`, `Mesh_HexPrismCrystal`, `Mesh_FeatheredPrismWing`, `Mesh_LeviathanSculptedHead`, `Mesh_GrassBladeCluster`) | Clean-room verified (`© 2026 omotimo`) | 2026-12-31 |
| `Assets/_Prismalia/Art/Blender/*` | 3D Architectural Hero FBX Assets | 100% original clean-room geometry authored in Blender 5.2.0 LTS via procedural `bmesh` modeling (`Prismalia_TriRealmSanctuary.fbx`, `Prismalia_YouGrandCathedral.fbx`, `Prismalia_ChuuKarstArchBridge.fbx`, `Prismalia_ModularOutpostTower.fbx`), remapped to Prismalia custom URP shaders in Unity 6000.7.1f1 | Clean-room verified (`© 2026 omotimo`) | 2026-12-31 |
| `docs/media/p3_*.png` | In-Engine Captures | Direct 1080p Play Mode renders from `ConfluenceValley.unity` featuring the 4 integrated Blender 5.2 hero FBX assets | 100% original in-engine output (`© 2026 omotimo`) | 2026-12-31 |
| `docs/media/p4_*.png` | In-Engine Captures | Direct 1080p Play Mode renders showcasing the decoupled mouse-orbit camera (`ThirdPersonOrbitCamera`) and frosted-glass UI/UX overhaul | 100% original in-engine output (`© 2026 omotimo`) | 2026-12-31 |
