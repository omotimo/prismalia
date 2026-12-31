# PRISMALIA — 翠晶の交界録

![Prismalia Hero Banner](docs/media/prismalia_hero_banner.jpg)

[![Security, IP Compliance & Architecture Gate](https://github.com/omotimo/prismalia/actions/workflows/ci-quality-gate.yml/badge.svg)](https://github.com/omotimo/prismalia/actions/workflows/ci-quality-gate.yml)
![Unity 6.7 URP](https://img.shields.io/badge/Engine-Unity%206000.7%20URP-000000?logo=unity)
![Architecture](https://img.shields.io/badge/Architecture-Strict%20.asmdef%20%7C%20Zero--GC%20Hot%20Path-3FB89B)
![License](https://img.shields.io/badge/License-Source--Available%20Portfolio%20%2B%20MIT%20Core-5CE1E6)

> **Open-World Aerial Action RPG × Modular Frontier Automation × Incremental Giant-Beast Hunting**  
> Built with **Unity 6 (6000.7 URP)** to commercial AAA engineering, security, and IP clean-room standards.

---

## Overview / プロジェクト概要

**Prismalia（プリズマリア）** は、**和（朱塗りの神域と桜滝）・中（翡翠の雲海奇岩と空中回廊）・洋（白亜の大聖堂とステンドグラス）**の三文明がひとつの空と大地に重なり合った幻想大陸「交界（コンフルエンス）」を舞台とするオープンワールド・アクションRPGです。

1. **Aerial Traversal（立体滑空＆上昇気流）**: 壁登り・壁蹴り跳躍・プリズム翼による滑空・急降下ブースト・上昇気流を組み合わせたシームレスな三次元移動。
2. **Modular Frontier Automation（和中洋モジュラー開拓＆霊脈自動化）**: 景観美を損なわない 4m×3m 共通規格のスナップ建築。自動生産炉（Aether Forge）、プレイヤー自身が空の移動網を創る「人工上昇気流塔（Updraft Spire）」、対巨獣支援を行う「共鳴迎撃塔（Resonance Turret）」を構築。
3. **Incremental Escalation × Colossal Beast Hunting（インクリメンタル進化×巨大獣立体狩猟）**: 開拓と部位結晶破壊によって火力・属性追撃・弾幕手数が `10` ➔ `10K` ➔ `100M+` へと段階突破（Tier Breakthrough）し、大地を徘徊する巨大幻想獣「稜晶獣」の背や頭上の弱点結晶へ気流から飛び乗って討伐する爽快なコアループ。

---

## In-Engine Captures (Unity 6000.7.1f1 URP × Blender 5.2 LTS × Frosted-Glass UX)

| Cinematic Unobstructed Title Screen | Gameplay HUD (Compass × 5 Action Cards × Controls) | Interactive Pause Menu (Sensitivity Slider) |
| :---: | :---: | :---: |
| ![Cinematic Title UI](docs/media/p4_01_cinematic_title_ui.png) | ![Gameplay HUD & Action Cards](docs/media/p4_02_gameplay_hud_cards_compass.png) | ![Pause Menu UX](docs/media/p4_03_pause_menu_ux.png) |

| Blender Tri-Realm Vista (Cathedral × Karst Arch Bridge × Torii Frame) | Blender Modular Outpost Tower (Runtime Build × Custom URP Shaders) |
| :---: | :---: |
| ![Blender Sanctuary Vista](docs/media/p3_01_blender_sanctuary_vista.png) | ![Blender Outpost and Cathedral](docs/media/p3_02_blender_outpost_and_cathedral.png) |

| Morning Vista (Wind Foliage × Water Caustics × Curved Wa/You Architecture) | Sakura Sunset (Tier III Escalation × Shatter VFX × 1.13B Popups) | Twilight Starlight (Streamed Chunks × Symmetrical Prism Wings & Trails) |
| :---: | :---: | :---: |
| ![Confluence Valley Vista](docs/media/ingame_confluence_vista.png) | ![Colossal Beast Escalation](docs/media/ingame_leviathan_escalation.png) | ![Twilight Starlight & Streamed Chunks](docs/media/ingame_twilight_starlight_chunks.png) |

---

## Engineering Highlights / 技術的特徴（ポートフォリオ審査向け）

* **Strict `.asmdef` Clean Architecture**:
  * [`Prismalia.Core`](Assets/_Prismalia/Scripts/Core/) は `noEngineReferences: true`（`UnityEngine` 完全非依存の純粋 C#）として分離。指数インフレ演算 `BigDouble`、開拓生産グラフ、SHA-256 整合性検証付きセーブ基盤をミリ秒単位で単体テスト可能。
* **Custom URP Translucent Stylized Shaders**:
  * 純黒シャドウ（`#000000`）を排除した色彩影（`#3D4675` Twilight Indigo）、擬似 SSS（Subsurface Scattering 透過光）、青磁色の大気遠近法（`#BCE7F5` Celadon Aerial Perspective）、薄膜干渉イリデッセンス結晶シェーダーを実装。
* **Zero-Allocation Hot Path (120 FPS Target)**:
  * `Update` / `FixedUpdate` / `LateUpdate` 内での `LINQ`・文字列補間・ボクシング・未キャッシュ Shader Property アクセスをゼロに統制。高頻度ダメージポップアップ（`12.4M` 表記）や追撃弾幕は事前確保プールで駆動。
* **Commercial IP Clean-Room & Security Governance**:
  * Public リポジトリにおける Asset Store 再配布規約違反を構造的に防ぐクリーンルーム台帳（[`ASSET_PROVENANCE.md`](ASSET_PROVENANCE.md)、[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)）。
  * CWE-502（安全でないデシリアライズ）禁止・シークレット混入阻止・`.meta` 整合性を自動強制する Pre-Commit & GitHub Actions CI ゲート（[`SECURITY.md`](SECURITY.md)）。

詳細なアーキテクチャ設計図は [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) を参照してください。

---

## Repository Structure / ディレクトリ構成

```text
Prismalia/
├── Assets/_Prismalia/
│   ├── Scripts/
│   │   ├── Core/          # Pure C# (noEngineReferences: true, MIT Dual-Licensed)
│   │   ├── Rendering/     # Master Palette, Custom Shader Controllers, URP Volume
│   │   ├── Traversal/     # Gliding, Wall-Climbing, Dive-Boost & Updraft FSM
│   │   ├── Outpost/       # 4m Modular Snap Grid, Aether Forges, Updraft Spires
│   │   ├── Combat/        # Giant Beast Weak-Point Crystals, Tiered Escalation, Pools
│   │   ├── World/         # Vertical Slice Environment & Chunk Streaming Builders
│   │   └── UI/            # UI Toolkit HUD & Progression Telemetry
│   ├── Shaders/           # Custom HLSL URP Translucent Stylized & Crystal Shaders
│   ├── Scenes/            # ConfluenceValley (300m Vertical Slice)
│   └── Tests/             # EditMode & PlayMode Automated Test Suites
├── docs/
│   ├── ARCHITECTURE.md    # Assembly Dependency Graph, Optical & Math Specs
│   └── media/             # Clean-Room Concept Visuals & Captures
├── scripts/security/      # Pre-commit & CI Security / IP / .meta Gate
├── ASSET_PROVENANCE.md    # Clean-Room Asset & Commercial Rights Ledger
├── SECURITY.md            # Security Policy & Save-Data Hardening Spec
├── THIRD_PARTY_NOTICES.md # Open-Source & UPM Attribution
└── LICENSE                # Source-Available Portfolio + MIT Core Dual License
```

---

## Getting Started / ビルド・実行手順

1. **Prerequisites**: Unity `6000.7.1f1` (Apple Silicon `arm64` / Windows `x86_64`) + Git LFS (`git lfs install`).
2. **Clone**:
   ```bash
   git clone https://github.com/omotimo/prismalia.git
   cd prismalia
   ```
3. **Open & Play**: Unity Hub または Unity CLI（`unity open .`）で開き、`Assets/_Prismalia/Scenes/ConfluenceValley.unity` を再生します。

---

## License / ライセンス

本リポジトリはポートフォリオ閲覧・技術審査の公開性と商用IP保護を両立する**二層ライセンス**を採用しています。
* `Assets/_Prismalia/Scripts/Core/` 配下の汎用フレームワークコード：[**MIT License**](LICENSE-FRAMEWORK-MIT)
* ゲーム固有コード・シェーダー・世界観・アセット一式：[**Source-Available Portfolio License (All Commercial Rights Reserved)**](LICENSE)
