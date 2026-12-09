using System;
using System.Globalization;
using System.IO;

namespace GodhomeMaskScale
{
    public sealed class MultiplierProfile
    {
        internal const string FileName = "Multipliers.txt";
        internal const int Tiers = 9;
        internal static readonly int[] Maxima = { 1600, 200, 200 };
        public int[] Combat = { 6, 12, 25, 50, 100, 200, 400, 800, 1600 };
        public int[] Movement = { 100, 100, 100, 100, 100, 110, 120, 130, 140 };
        public int[] JumpHeight = { 100, 100, 100, 100, 100, 120, 140, 160, 180 };

        internal int[] Row(int category)
        {
            return category == 0 ? Combat : category == 1 ? Movement : JumpHeight;
        }

        internal static bool Valid(int category, int value) { return value >= 1 && value <= Maxima[category]; }

        internal static MultiplierProfile Normalize(MultiplierProfile source)
        {
            var result = new MultiplierProfile();
            if (source == null) return result;
            for (int category = 0; category < Maxima.Length; category++)
            {
                var row = source.Row(category);
                if (row == null) continue;
                for (int tier = 0; tier < Math.Min(row.Length, Tiers); tier++)
                    if (Valid(category, row[tier])) result.Row(category)[tier] = row[tier];
            }
            return result;
        }

        internal static MultiplierProfile Load(string path)
        {
            var profile = new MultiplierProfile();
            if (!File.Exists(path)) return profile;
            string[] lines = File.ReadAllLines(path);
            for (int category = 0; category < Math.Min(lines.Length, Maxima.Length); category++)
            {
                var row = lines[category].Split(',');
                for (int tier = 0; tier < Math.Min(row.Length, Tiers); tier++)
                {
                    int value;
                    if (int.TryParse(row[tier], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && Valid(category, value))
                        profile.Row(category)[tier] = value;
                }
            }
            return profile;
        }

        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path + ".new", new[] { string.Join(",", Combat), string.Join(",", Movement), string.Join(",", JumpHeight) });
            if (File.Exists(path)) File.Replace(path + ".new", path, null);
            else File.Move(path + ".new", path);
        }
    }
}
