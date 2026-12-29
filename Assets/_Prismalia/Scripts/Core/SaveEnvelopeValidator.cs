// Copyright (c) 2026 omotimo. Licensed under the MIT License (see LICENSE-FRAMEWORK-MIT).
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Prismalia.Core.Numerics;

namespace Prismalia.Core.Persistence
{
    public readonly struct ValidatedSaveData
    {
        public int SchemaVersion { get; }
        public BigDouble AetherCrystals { get; }
        public BigDouble PrismCores { get; }
        public int WeaponLevel { get; }
        public int ForgeCount { get; }
        public int SpireCount { get; }
        public int AltarCount { get; }
        public int TurretCount { get; }

        public ValidatedSaveData(
            int schemaVersion,
            BigDouble aetherCrystals,
            BigDouble prismCores,
            int weaponLevel,
            int forgeCount,
            int spireCount,
            int altarCount,
            int turretCount)
        {
            SchemaVersion = schemaVersion;
            AetherCrystals = aetherCrystals;
            PrismCores = prismCores;
            WeaponLevel = weaponLevel;
            ForgeCount = forgeCount;
            SpireCount = spireCount;
            AltarCount = altarCount;
            TurretCount = turretCount;
        }
    }

    /// <summary>
    /// Security-hardened persistence boundary (CWE-22 path traversal &amp; CWE-502 deserialization safe).
    /// Uses deterministic flat record serialization + SHA-256 structural integrity digest.
    /// </summary>
    public static class SaveEnvelopeValidator
    {
        public const int CurrentSchemaVersion = 1;
        private const string DomainSalt = "PRISMALIA_SAVE_V1";

        /// <summary>
        /// Resolves a save slot filename strictly inside <paramref name="rootSaveDirectory"/>
        /// and rejects directory traversal, rooted paths, or unexpected extensions.
        /// </summary>
        public static string ResolveSafeSavePath(string rootSaveDirectory, string slotFileName)
        {
            if (string.IsNullOrWhiteSpace(rootSaveDirectory))
                throw new ArgumentException("Root save directory is required.", nameof(rootSaveDirectory));
            if (string.IsNullOrWhiteSpace(slotFileName))
                throw new ArgumentException("Slot filename is required.", nameof(slotFileName));

            if (slotFileName.IndexOf('\0') >= 0 ||
                slotFileName.Contains("..", StringComparison.Ordinal) ||
                slotFileName.IndexOf('/') >= 0 ||
                slotFileName.IndexOf('\\') >= 0 ||
                Path.IsPathRooted(slotFileName))
            {
                throw new SecurityExceptionPathTraversal("Rejected unsafe save slot filename.");
            }

            if (!slotFileName.EndsWith(".psav", StringComparison.Ordinal))
            {
                throw new SecurityExceptionPathTraversal("Save slot must use the .psav extension.");
            }

            string canonicalRoot = Path.GetFullPath(rootSaveDirectory);
            if (!canonicalRoot.EndsWith(Path.DirectorySeparatorChar))
            {
                canonicalRoot += Path.DirectorySeparatorChar;
            }

            string combined = Path.GetFullPath(Path.Combine(canonicalRoot, slotFileName));
            if (!combined.StartsWith(canonicalRoot, StringComparison.Ordinal))
            {
                throw new SecurityExceptionPathTraversal("Resolved save path escaped root directory.");
            }

            return combined;
        }

        public static string SerializeEnvelope(in ValidatedSaveData data)
        {
            string payload = string.Format(
                CultureInfo.InvariantCulture,
                "v={0};am={1:R};ae={2};pm={3:R};pe={4};wl={5};fg={6};sp={7};al={8};tr={9}",
                CurrentSchemaVersion,
                data.AetherCrystals.Mantissa,
                data.AetherCrystals.Exponent,
                data.PrismCores.Mantissa,
                data.PrismCores.Exponent,
                Math.Clamp(data.WeaponLevel, 1, 10000),
                Math.Clamp(data.ForgeCount, 0, 5000),
                Math.Clamp(data.SpireCount, 0, 5000),
                Math.Clamp(data.AltarCount, 0, 5000),
                Math.Clamp(data.TurretCount, 0, 5000));

            string digest = ComputeSha256Hex(payload);
            return payload + "|sha256=" + digest;
        }

        public static bool TryDeserializeEnvelope(string rawEnvelope, out ValidatedSaveData result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(rawEnvelope) || rawEnvelope.Length > 4096)
                return false;

            int sep = rawEnvelope.LastIndexOf("|sha256=", StringComparison.Ordinal);
            if (sep <= 0) return false;

            string payload = rawEnvelope.Substring(0, sep);
            string providedHex = rawEnvelope.Substring(sep + "|sha256=".Length).Trim();
            if (providedHex.Length != 64) return false;

            string expectedHex = ComputeSha256Hex(payload);
            if (!FixedTimeHexEquals(providedHex, expectedHex))
                return false;

            int version = 0, wl = 1, fg = 0, sp = 0, al = 0, tr = 0;
            double am = 0.0, pm = 0.0;
            long ae = 0, pe = 0;

            string[] pairs = payload.Split(';');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq <= 0) return false;
                string key = pairs[i].Substring(0, eq);
                string val = pairs[i].Substring(eq + 1);

                switch (key)
                {
                    case "v":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out version)) return false;
                        break;
                    case "am":
                        if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out am)) return false;
                        break;
                    case "ae":
                        if (!long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out ae)) return false;
                        break;
                    case "pm":
                        if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out pm)) return false;
                        break;
                    case "pe":
                        if (!long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out pe)) return false;
                        break;
                    case "wl":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out wl)) return false;
                        break;
                    case "fg":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out fg)) return false;
                        break;
                    case "sp":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out sp)) return false;
                        break;
                    case "al":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out al)) return false;
                        break;
                    case "tr":
                        if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out tr)) return false;
                        break;
                }
            }

            if (version != CurrentSchemaVersion) return false;
            if (!BigDouble.TryCreate(am, ae, out BigDouble aether) || aether < BigDouble.Zero) return false;
            if (!BigDouble.TryCreate(pm, pe, out BigDouble cores) || cores < BigDouble.Zero) return false;
            if (wl < 1 || wl > 10000 || fg < 0 || fg > 5000 || sp < 0 || sp > 5000 || al < 0 || al > 5000 || tr < 0 || tr > 5000)
                return false;

            result = new ValidatedSaveData(version, aether, cores, wl, fg, sp, al, tr);
            return true;
        }

        public static string ComputeSha256Hex(string payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(DomainSalt + ":" + payload);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                char[] hex = new char[hash.Length * 2];
                const string digits = "0123456789ABCDEF";
                for (int i = 0; i < hash.Length; i++)
                {
                    byte b = hash[i];
                    hex[i * 2] = digits[b >> 4];
                    hex[i * 2 + 1] = digits[b & 0x0F];
                }
                return new string(hex);
            }
        }

        private static bool FixedTimeHexEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= char.ToUpperInvariant(a[i]) ^ char.ToUpperInvariant(b[i]);
            }
            return diff == 0;
        }
    }

    public sealed class SecurityExceptionPathTraversal : Exception
    {
        public SecurityExceptionPathTraversal(string message) : base(message) { }
    }
}
