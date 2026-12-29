// Copyright (c) 2026 omotimo. Licensed under the MIT License (see LICENSE-FRAMEWORK-MIT).
using System;
using System.Globalization;

namespace Prismalia.Core.Numerics
{
    /// <summary>
    /// Immutable, zero-allocation large-number value type (Mantissa * 10^Exponent) for
    /// high-frequency incremental combat &amp; automation math without floating-point overflow.
    /// Rejects NaN and Infinity at all boundaries.
    /// </summary>
    public readonly struct BigDouble : IEquatable<BigDouble>, IComparable<BigDouble>
    {
        private static readonly string[] UnitSuffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"
        };

        public static readonly BigDouble Zero = new BigDouble(0.0, 0, skipNormalize: true);
        public static readonly BigDouble One = new BigDouble(1.0, 0, skipNormalize: true);

        /// <summary>Normalized mantissa in [1.0, 10.0), (-10.0, -1.0], or 0.0.</summary>
        public double Mantissa { get; }

        /// <summary>Base-10 exponent (0 when Mantissa == 0).</summary>
        public long Exponent { get; }

        public bool IsZero => Mantissa == 0.0;

        public BigDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "BigDouble rejects NaN and Infinity.");
            }

            if (value == 0.0)
            {
                Mantissa = 0.0;
                Exponent = 0;
                return;
            }

            Normalize(value, 0, out double m, out long e);
            Mantissa = m;
            Exponent = e;
        }

        public BigDouble(double mantissa, long exponent)
        {
            if (double.IsNaN(mantissa) || double.IsInfinity(mantissa))
            {
                throw new ArgumentOutOfRangeException(nameof(mantissa), "BigDouble rejects NaN and Infinity.");
            }

            Normalize(mantissa, exponent, out double m, out long e);
            Mantissa = m;
            Exponent = e;
        }

        private BigDouble(double mantissa, long exponent, bool skipNormalize)
        {
            Mantissa = mantissa;
            Exponent = skipNormalize ? exponent : 0;
        }

        public static bool TryCreate(double mantissa, long exponent, out BigDouble result)
        {
            if (double.IsNaN(mantissa) || double.IsInfinity(mantissa))
            {
                result = Zero;
                return false;
            }

            Normalize(mantissa, exponent, out double m, out long e);
            result = new BigDouble(m, e, skipNormalize: true);
            return true;
        }

        private static void Normalize(double mantissa, long exponent, out double normMantissa, out long normExponent)
        {
            if (mantissa == 0.0 || Math.Abs(mantissa) < 1e-300 && exponent == 0)
            {
                normMantissa = 0.0;
                normExponent = 0;
                return;
            }

            double abs = Math.Abs(mantissa);
            int log10 = (int)Math.Floor(Math.Log10(abs));
            double scaled = mantissa / Math.Pow(10.0, log10);
            long exp = exponent + log10;

            if (Math.Abs(scaled) >= 10.0)
            {
                scaled *= 0.1;
                exp += 1;
            }
            else if (Math.Abs(scaled) < 1.0)
            {
                scaled *= 10.0;
                exp -= 1;
            }

            normMantissa = scaled;
            normExponent = exp;
        }

        public double ToDoubleClamped()
        {
            if (Mantissa == 0.0) return 0.0;
            if (Exponent > 307) return Mantissa > 0 ? double.MaxValue : double.MinValue;
            if (Exponent < -307) return 0.0;
            return Mantissa * Math.Pow(10.0, Exponent);
        }

        public static BigDouble Pow(BigDouble basis, double power)
        {
            if (double.IsNaN(power) || double.IsInfinity(power))
                throw new ArgumentOutOfRangeException(nameof(power));
            if (power == 0.0) return One;
            if (basis.IsZero) return Zero;
            if (basis.Mantissa < 0.0)
                throw new ArgumentOutOfRangeException(nameof(basis), "Fractional power requires non-negative basis.");

            double log10Total = (Math.Log10(basis.Mantissa) + basis.Exponent) * power;
            long newExp = (long)Math.Floor(log10Total);
            double frac = log10Total - newExp;
            return new BigDouble(Math.Pow(10.0, frac), newExp);
        }

        public static BigDouble Max(BigDouble a, BigDouble b) => a.CompareTo(b) >= 0 ? a : b;

        public static BigDouble operator +(BigDouble a, BigDouble b)
        {
            if (a.IsZero) return b;
            if (b.IsZero) return a;

            long diff = a.Exponent - b.Exponent;
            if (diff > 15) return a;
            if (diff < -15) return b;

            if (diff >= 0)
            {
                double combined = a.Mantissa + b.Mantissa * Math.Pow(10.0, -diff);
                return new BigDouble(combined, a.Exponent);
            }
            else
            {
                double combined = a.Mantissa * Math.Pow(10.0, diff) + b.Mantissa;
                return new BigDouble(combined, b.Exponent);
            }
        }

        public static BigDouble operator -(BigDouble a, BigDouble b) => a + new BigDouble(-b.Mantissa, b.Exponent, skipNormalize: true);

        public static BigDouble operator *(BigDouble a, BigDouble b)
        {
            if (a.IsZero || b.IsZero) return Zero;
            return new BigDouble(a.Mantissa * b.Mantissa, a.Exponent + b.Exponent);
        }

        public static BigDouble operator *(BigDouble a, double scalar) => a * new BigDouble(scalar);

        public static BigDouble operator /(BigDouble a, BigDouble b)
        {
            if (b.IsZero) throw new DivideByZeroException();
            if (a.IsZero) return Zero;
            return new BigDouble(a.Mantissa / b.Mantissa, a.Exponent - b.Exponent);
        }

        public static bool operator >(BigDouble a, BigDouble b) => a.CompareTo(b) > 0;
        public static bool operator <(BigDouble a, BigDouble b) => a.CompareTo(b) < 0;
        public static bool operator >=(BigDouble a, BigDouble b) => a.CompareTo(b) >= 0;
        public static bool operator <=(BigDouble a, BigDouble b) => a.CompareTo(b) <= 0;
        public static bool operator ==(BigDouble a, BigDouble b) => a.Equals(b);
        public static bool operator !=(BigDouble a, BigDouble b) => !a.Equals(b);

        public int CompareTo(BigDouble other)
        {
            int signA = Math.Sign(Mantissa);
            int signB = Math.Sign(other.Mantissa);
            if (signA != signB) return signA.CompareTo(signB);
            if (signA == 0) return 0;

            int expCmp = Exponent.CompareTo(other.Exponent);
            if (expCmp != 0) return signA > 0 ? expCmp : -expCmp;
            return Mantissa.CompareTo(other.Mantissa);
        }

        public bool Equals(BigDouble other)
        {
            if (IsZero && other.IsZero) return true;
            return Exponent == other.Exponent && Math.Abs(Mantissa - other.Mantissa) < 1e-11;
        }

        public override bool Equals(object obj) => obj is BigDouble other && Equals(other);

        public override int GetHashCode() => IsZero ? 0 : HashCode.Combine(Math.Round(Mantissa, 9), Exponent);

        /// <summary>
        /// Zero-allocation compact formatter into a caller-owned Span&lt;char&gt; buffer
        /// (e.g. "840", "12.4K", "48.2M", "3.15e42") for hot-path UI / damage popup rendering.
        /// </summary>
        public bool TryFormatCompact(Span<char> destination, out int charsWritten)
        {
            charsWritten = 0;
            if (destination.Length < 12) return false;

            if (IsZero)
            {
                destination[0] = '0';
                charsWritten = 1;
                return true;
            }

            if (Exponent >= 0 && Exponent < 3)
            {
                long integerVal = (long)Math.Round(Mantissa * Math.Pow(10.0, Exponent));
                return integerVal.TryFormat(destination, out charsWritten, provider: CultureInfo.InvariantCulture);
            }

            if (Exponent >= 3)
            {
                long tierIndex = Exponent / 3;
                int remainder = (int)(Exponent % 3);
                double displayVal = Mantissa * (remainder == 0 ? 1.0 : remainder == 1 ? 10.0 : 100.0);

                if (tierIndex < UnitSuffixes.Length)
                {
                    ReadOnlySpan<char> fmt = remainder == 0 ? "F2" : remainder == 1 ? "F1" : "F0";
                    if (!displayVal.TryFormat(destination, out int numLen, fmt, CultureInfo.InvariantCulture))
                        return false;

                    string suffix = UnitSuffixes[tierIndex];
                    if (numLen + suffix.Length > destination.Length) return false;
                    suffix.AsSpan().CopyTo(destination.Slice(numLen));
                    charsWritten = numLen + suffix.Length;
                    return true;
                }
            }

            if (!Mantissa.TryFormat(destination, out int mLen, "F2", CultureInfo.InvariantCulture))
                return false;
            if (mLen + 2 >= destination.Length) return false;
            destination[mLen] = 'e';
            if (!Exponent.TryFormat(destination.Slice(mLen + 1), out int eLen, provider: CultureInfo.InvariantCulture))
                return false;
            charsWritten = mLen + 1 + eLen;
            return true;
        }

        public string ToCompactString()
        {
            Span<char> buffer = stackalloc char[32];
            return TryFormatCompact(buffer, out int len)
                ? new string(buffer.Slice(0, len))
                : "0";
        }

        public override string ToString() => ToCompactString();
    }
}
