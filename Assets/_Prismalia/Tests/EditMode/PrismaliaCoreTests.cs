// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using NUnit.Framework;
using Prismalia.Core.Numerics;
using Prismalia.Core.Persistence;
using Prismalia.Core.Simulation;

namespace Prismalia.Tests.EditMode
{
    public sealed class PrismaliaCoreTests
    {
        [Test]
        public void BigDouble_RejectsNaNAndInfinity()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BigDouble(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BigDouble(double.PositiveInfinity));
            Assert.IsFalse(BigDouble.TryCreate(double.NaN, 0, out _));
        }

        [Test]
        public void BigDouble_FormatsCompactSuffixesAccuratelyWithoutOverflow()
        {
            Assert.AreEqual("0", BigDouble.Zero.ToCompactString());
            Assert.AreEqual("845", new BigDouble(845).ToCompactString());
            Assert.AreEqual("12.4K", new BigDouble(12400).ToCompactString());
            Assert.AreEqual("48.2M", new BigDouble(48200000).ToCompactString());

            var astronomical = new BigDouble(3.5, 420);
            var doubled = astronomical + astronomical;
            Assert.AreEqual(420, doubled.Exponent);
            Assert.AreEqual(7.0, doubled.Mantissa, 1e-9);
        }

        [Test]
        public void FrontierEconomy_EscalatesAcrossAllThreeTiersAndScalesAerialWeakPointStrikes()
        {
            var sim = new FrontierEconomySimulation(new BigDouble(1.0, 9));
            Assert.AreEqual(EscalationTier.Awakening, sim.CurrentTier);

            StrikeOutcome tier1Strike = sim.EvaluateStrike(comboStep: 1, isAerialPlunge: false, hitWeakPointCrystal: false);
            Assert.AreEqual(0, tier1Strike.BonusProjectileCount);

            for (int i = 0; i < 4; i++) Assert.IsTrue(sim.TryBuildAetherForge());
            for (int i = 0; i < 2; i++) Assert.IsTrue(sim.TryBuildUpdraftSpire());
            Assert.AreEqual(EscalationTier.Resonance, sim.CurrentTier);

            sim.TickProduction(10.0);
            Assert.Greater(sim.GetAetherPerSecond().ToDoubleClamped(), 50.0);

            for (int i = 0; i < 12; i++) Assert.IsTrue(sim.TryUpgradeWeapon());
            Assert.AreEqual(EscalationTier.Transcendence, sim.CurrentTier);

            StrikeOutcome tier3AerialShatter = sim.EvaluateStrike(comboStep: 5, isAerialPlunge: true, hitWeakPointCrystal: true);
            Assert.IsTrue(tier3AerialShatter.TotalDamage > tier1Strike.TotalDamage * 10000.0);
            Assert.GreaterOrEqual(tier3AerialShatter.BonusProjectileCount, 8);
            Assert.IsTrue(tier3AerialShatter.IsWeakPointShatter);
        }

        [Test]
        public void SaveEnvelopeValidator_DetectsTamperingAndBlocksPathTraversal()
        {
            var original = new ValidatedSaveData(
                SaveEnvelopeValidator.CurrentSchemaVersion,
                new BigDouble(2.5, 7),
                new BigDouble(4.0),
                weaponLevel: 8,
                forgeCount: 5,
                spireCount: 3,
                altarCount: 2,
                turretCount: 1);

            string envelope = SaveEnvelopeValidator.SerializeEnvelope(in original);
            Assert.IsTrue(SaveEnvelopeValidator.TryDeserializeEnvelope(envelope, out ValidatedSaveData restored));
            Assert.AreEqual(8, restored.WeaponLevel);
            Assert.AreEqual(original.AetherCrystals, restored.AetherCrystals);

            // Tamper with weapon level without updating SHA-256 digest
            string tampered = envelope.Replace("wl=8", "wl=999");
            Assert.IsFalse(SaveEnvelopeValidator.TryDeserializeEnvelope(tampered, out _));

            // Path traversal attempts must throw SecurityExceptionPathTraversal
            Assert.Throws<SecurityExceptionPathTraversal>(() =>
                SaveEnvelopeValidator.ResolveSafeSavePath("/tmp/prismalia_saves", "../passwd.psav"));
            Assert.Throws<SecurityExceptionPathTraversal>(() =>
                SaveEnvelopeValidator.ResolveSafeSavePath("/tmp/prismalia_saves", "slot1.json"));
        }
    }
}
