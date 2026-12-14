using System;
using System.Globalization;
using System.IO;

namespace SnowSweep
{
    static class Fmt
    {
        static readonly CultureInfo RoC = Make("ro-RO"), EnC = Make("en-US");
        public static CultureInfo C => L.Ro ? RoC : EnC;

        static CultureInfo Make(string n)
        {
            try { return new CultureInfo(n); } catch { return CultureInfo.InvariantCulture; }
        }

        public static string Size(long bytes)
        {
            if (bytes < 0) bytes = 0;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes; int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            string num = i == 0 ? v.ToString("0", C)
                : v < 10 ? v.ToString("0.00", C)
                : v < 100 ? v.ToString("0.0", C)
                : v.ToString("0", C);
            return num + " " + u[i];
        }

        public static string Size(ulong bytes) => Size((long)Math.Min(bytes, long.MaxValue));

        public static string Num(long n) => n.ToString("N0", C);

        public static string Pct(double v)
        {
            if (double.IsNaN(v) || v <= 0) return "0%";
            if (v < 0.001) return "<0.1%".Replace(".", C.NumberFormat.NumberDecimalSeparator);
            return (v * 100).ToString(v < 0.1 ? "0.0" : "0", C) + "%";
        }

        /// <summary>Number + noun with the correct plural for the current language (Romanian: 1 fișier, 5 fișiere, 20 de fișiere).</summary>
        public static string Count(long n, string en1, string enN, string ro1, string roN)
        {
            if (!L.Ro) return n == 1 ? "1 " + en1 : Num(n) + " " + enN;
            if (n == 1) return "1 " + ro1;
            long r = n % 100;
            bool de = n >= 20 && (r >= 20 || r == 0);
            return Num(n) + (de ? " de " : " ") + roN;
        }

        public static string Files(long n) => Count(n, "file", "files", "fișier", "fișiere");

        public static string Date(DateTime d) => d.ToString("dd MMM yyyy", C);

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
