using System;
using System.Globalization;
using System.IO;

namespace SnowSweep
{
    static class Fmt
    {
        public static readonly CultureInfo Ro = MakeCulture();

        static CultureInfo MakeCulture()
        {
            try { return new CultureInfo("ro-RO"); } catch { return CultureInfo.InvariantCulture; }
        }

        public static string Size(long bytes)
        {
            if (bytes < 0) bytes = 0;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes; int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            string num = i == 0 ? v.ToString("0", Ro)
                : v < 10 ? v.ToString("0.00", Ro)
                : v < 100 ? v.ToString("0.0", Ro)
                : v.ToString("0", Ro);
            return num + " " + u[i];
        }

        public static string Size(ulong bytes) => Size((long)Math.Min(bytes, long.MaxValue));

        public static string Num(long n) => n.ToString("N0", Ro);

        public static string Pct(double v)
        {
            if (double.IsNaN(v) || v <= 0) return "0%";
            if (v < 0.001) return "<0,1%";
            return (v * 100).ToString(v < 0.1 ? "0.0" : "0", Ro) + "%";
        }

        /// <summary>Plural romanesc: 1 fisier, 5 fisiere, 20 de fisiere.</summary>
        public static string Plural(long n, string one, string many)
        {
            if (n == 1) return "1 " + one;
            long r = n % 100;
            bool de = n != 0 && (r >= 20 || r == 0) && n >= 20;
            return Num(n) + (de ? " de " : " ") + many;
        }

        public static string Duration(TimeSpan t)
        {
            if (t.TotalSeconds < 60) return Math.Max(1, (int)t.TotalSeconds) + " s";
            return (int)t.TotalMinutes + " min " + t.Seconds + " s";
        }

        public static string Ext(string name)
        {
            try { return Path.GetExtension(name).ToLowerInvariant(); } catch { return ""; }
        }
    }
}
