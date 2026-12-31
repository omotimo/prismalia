// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System.Collections;
using NUnit.Framework;
using Prismalia.Combat;
using Prismalia.Core.Numerics;
using Prismalia.Outpost;
using Prismalia.Traversal;
using Prismalia.UI;
using Prismalia.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Prismalia.Tests.PlayMode
{
    public sealed class PrismaliaPlayModeTests
    {
        [UnityTest]
        public IEnumerator ConfluenceValley_ExecutesFullCoreLoop_UpdraftGlide_ModularOutpost_AndColossalBeastHunt()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync("Assets/_Prismalia/Scenes/ConfluenceValley.unity", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "ConfluenceValley scene must be registered in Build Settings.");
            while (!loadOp.isDone) yield return null;
            yield return null;

            ConfluenceValleyDirector director = Object.FindAnyObjectByType<ConfluenceValleyDirector>();
            Assert.IsNotNull(director, "ConfluenceValleyDirector missing from scene.");
            Assert.IsNotNull(director.ShellAndHud);
            Assert.IsNotNull(director.Traveler);
            Assert.IsNotNull(director.OutpostManager);
            Assert.IsNotNull(director.CombatDirector);
            Assert.IsNotNull(director.ColossalBeast);

            // 1. Verify Game Shell starts in Title state and transitions cleanly to Playing
            Assert.AreEqual(PrismaliaShellState.Title, director.ShellAndHud.ShellState);
            director.ShellAndHud.StartGameFromTitle();
            yield return null;
            Assert.AreEqual(PrismaliaShellState.Playing, director.ShellAndHud.ShellState);

            // 2. Verify Modular Frontier Construction & Automated Incremental Production
            director.OutpostManager.Economy.GrantReward(new BigDouble(5000.0), BigDouble.Zero);
            bool builtForge = director.OutpostManager.TryConstructNearPosition(
                OutpostStructureKind.AetherForge, director.Traveler.transform.position, out Vector3 forgePos);
            bool builtSpire = director.OutpostManager.TryConstructNearPosition(
                OutpostStructureKind.UpdraftSpire, director.Traveler.transform.position, out Vector3 spirePos);

            Assert.IsTrue(builtForge, "Failed to construct modular Aether Forge on 4m grid.");
            Assert.IsTrue(builtSpire, "Failed to construct modular Updraft Spire on 4m grid.");
            Assert.Greater(director.OutpostManager.Economy.GetAetherPerSecond().ToDoubleClamped(), 10.0);

            // 3. Verify Aerial Gliding + Player-Built Updraft Spire Ascent (frame-rate independent duration)
            director.Traveler.TeleportTo(spirePos + Vector3.up * 2.5f);
            yield return null;
            float startY = director.Traveler.transform.position.y;
            yield return new WaitForSeconds(0.45f);

            Assert.AreEqual(LocomotionState.Gliding, director.Traveler.State, "Traveler should auto-deploy glider wings inside Updraft Spire.");
            Assert.Greater(director.Traveler.transform.position.y, startY + 2.0f, "Updraft Spire must lift gliding traveler upward.");

            // 4. Verify Incremental Escalation & Colossal Beast Weak-Point Shatter
            for (int u = 0; u < 6; u++) director.OutpostManager.Economy.TryUpgradeWeapon();

            ColossalPrismBeast beast = director.ColossalBeast;
            BigDouble initialHp = beast.CurrentHp;
            director.Traveler.TeleportTo(beast.transform.position + Vector3.up * 9.0f);
            yield return null;

            director.CombatDirector.ExecuteMeleeOrResonanceStrike(isAerialPlunge: true);
            yield return null;

            Assert.IsTrue(beast.CurrentHp < initialHp || beast.IsDefeated, "Aerial plunge strike must damage or purify Colossal Prism Beast.");
        }

        [UnityTest]
        public IEnumerator Phase2Systems_PersistenceRoundTrip_AdditiveChunkStreaming_TimeOfDay_AndDynamicAudio()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync("Assets/_Prismalia/Scenes/ConfluenceValley.unity", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp);
            while (!loadOp.isDone) yield return null;
            yield return null;

            ConfluenceValleyDirector director = Object.FindAnyObjectByType<ConfluenceValleyDirector>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(director.PersistenceService);
            Assert.IsNotNull(director.ChunkStreamer);
            Assert.IsNotNull(director.TimeOfDay);
            Assert.IsNotNull(director.AudioDirector);

            // 1. Hardened Save/Load round-trip via SHA-256 SaveEnvelopeValidator
            const string testSlot = "playmode_test_slot.psav";
            director.PersistenceService.DeleteSlot(testSlot);
            director.OutpostManager.Economy.GrantReward(new BigDouble(42000.0), new BigDouble(2.0));
            director.OutpostManager.Economy.TryBuildAetherForge();
            director.OutpostManager.Economy.TryUpgradeWeapon();
            BigDouble savedAether = director.OutpostManager.Economy.AetherCrystals;
            int savedWeaponLv = director.OutpostManager.Economy.WeaponLevel;
            int savedForges = director.OutpostManager.Economy.AetherForgeCount;

            Assert.IsTrue(director.PersistenceService.SaveEconomy(director.OutpostManager.Economy, testSlot));
            director.OutpostManager.Economy.RestoreValidatedState(BigDouble.One, BigDouble.Zero, 1, 0, 0, 0, 0);
            Assert.AreEqual(1, director.OutpostManager.Economy.WeaponLevel);

            Assert.IsTrue(director.PersistenceService.TryLoadEconomy(director.OutpostManager.Economy, testSlot));
            Assert.AreEqual(savedWeaponLv, director.OutpostManager.Economy.WeaponLevel);
            Assert.AreEqual(savedForges, director.OutpostManager.Economy.AetherForgeCount);
            Assert.AreEqual(savedAether, director.OutpostManager.Economy.AetherCrystals);
            director.PersistenceService.DeleteSlot(testSlot);

            // 2. Additive Open-World Chunk Streaming
            Assert.IsTrue(director.ChunkStreamer.RequestLoadChunk("Chunk_N_ChuuCloudKarst"));
            float wait = 0f;
            while (director.ChunkStreamer.LoadedChunkCount < 1 && wait < 5f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.GreaterOrEqual(director.ChunkStreamer.LoadedChunkCount, 1, "Additive biome chunk should load cleanly.");

            // 3. Dynamic Time-of-Day & Multi-Layer Audio Gain
            director.TimeOfDay.SetNormalizedTime(0.74f);
            Assert.AreEqual(Prismalia.Rendering.AtmosphereMood.SakuraSunset, director.TimeOfDay.CurrentMood);
            director.TimeOfDay.SetNormalizedTime(0.94f);
            Assert.AreEqual(Prismalia.Rendering.AtmosphereMood.TwilightStarlight, director.TimeOfDay.CurrentMood);

            float prevVol = director.AudioDirector.MusicVolume;
            director.AudioDirector.SetCombatIntensity(1.0f);
            director.AudioDirector.MusicVolume = 0.0f;
            yield return null;
            Assert.AreEqual(0.0f, director.AudioDirector.MusicVolume, 0.001f);
            director.AudioDirector.MusicVolume = prevVol;
            Assert.IsTrue(director.AudioDirector.IsAmbientPlaying);
        }
    }
}
