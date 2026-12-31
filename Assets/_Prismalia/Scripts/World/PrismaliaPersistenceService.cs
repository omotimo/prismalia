// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System.IO;
using System.Text;
using Prismalia.Core.Persistence;
using Prismalia.Core.Simulation;
using UnityEngine;

namespace Prismalia.World
{
    /// <summary>
    /// Security-hardened runtime persistence service wrapping SaveEnvelopeValidator.
    /// Uses atomic temp-write + backup rotation, SHA-256 tamper detection, and CWE-22 safe paths.
    /// </summary>
    public sealed class PrismaliaPersistenceService : MonoBehaviour
    {
        public const string DefaultSlotFileName = "prismalia_slot0.psav";

        public string GetSaveRoot()
        {
            string dir = Path.Combine(Application.persistentDataPath, "PrismaliaSaves");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        public bool SaveEconomy(FrontierEconomySimulation economy, string slotFileName = DefaultSlotFileName)
        {
            if (economy == null) return false;

            string safePath = SaveEnvelopeValidator.ResolveSafeSavePath(GetSaveRoot(), slotFileName);
            string tmpPath = safePath + ".tmp";
            string bakPath = safePath + ".bak";

            var dto = new ValidatedSaveData(
                SaveEnvelopeValidator.CurrentSchemaVersion,
                economy.AetherCrystals,
                economy.PrismCores,
                economy.WeaponLevel,
                economy.AetherForgeCount,
                economy.UpdraftSpireCount,
                economy.ResonanceAltarCount,
                economy.DefenseTurretCount);

            string envelope = SaveEnvelopeValidator.SerializeEnvelope(in dto);
            File.WriteAllText(tmpPath, envelope, Encoding.UTF8);

            if (File.Exists(safePath))
            {
                File.Copy(safePath, bakPath, overwrite: true);
                File.Delete(safePath);
            }
            File.Move(tmpPath, safePath);
            return true;
        }

        public bool TryLoadEconomy(FrontierEconomySimulation economy, string slotFileName = DefaultSlotFileName)
        {
            if (economy == null) return false;

            string safePath = SaveEnvelopeValidator.ResolveSafeSavePath(GetSaveRoot(), slotFileName);
            if (TryReadAndApply(safePath, economy))
            {
                return true;
            }

            // Fall back cleanly to backup slot if primary is missing or failed integrity validation
            string bakPath = safePath + ".bak";
            return TryReadAndApply(bakPath, economy);
        }

        public void DeleteSlot(string slotFileName = DefaultSlotFileName)
        {
            string safePath = SaveEnvelopeValidator.ResolveSafeSavePath(GetSaveRoot(), slotFileName);
            if (File.Exists(safePath)) File.Delete(safePath);
            string bakPath = safePath + ".bak";
            if (File.Exists(bakPath)) File.Delete(bakPath);
            string tmpPath = safePath + ".tmp";
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }

        private static bool TryReadAndApply(string path, FrontierEconomySimulation economy)
        {
            if (!File.Exists(path)) return false;

            string raw = File.ReadAllText(path, Encoding.UTF8);
            if (!SaveEnvelopeValidator.TryDeserializeEnvelope(raw, out ValidatedSaveData data))
            {
                return false;
            }

            economy.RestoreValidatedState(
                data.AetherCrystals,
                data.PrismCores,
                data.WeaponLevel,
                data.ForgeCount,
                data.SpireCount,
                data.AltarCount,
                data.TurretCount);
            return true;
        }
    }
}
