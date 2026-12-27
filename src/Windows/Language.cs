using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ClassicChess
{
    internal static class Lang
    {
        public const string Default = "ru";
        public static readonly string[] Codes = { "ru", "en" };
        public static readonly string[] Names = { "Русский", "English" };
        private static readonly string[] Cultures = { "ru-RU", "en-US" };
        private static readonly Lazy<Dictionary<string, string[]>> Catalog = new Lazy<Dictionary<string, string[]>>(Read);
        private static int index;

        public static string Code { get { return Codes[index]; } }
        public static int CurrentIndex { get { return index; } }
        public static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(Cultures[index]); } }
        public static bool IsSupported(string code) { return Array.IndexOf(Codes, code) >= 0; }
        public static void Select(string code) { index = Math.Max(0, Array.IndexOf(Codes, code)); }

        public static string Get(string russian)
        {
            if (index == 0 || string.IsNullOrEmpty(russian)) return russian;
            string[] translations;
            return Catalog.Value.TryGetValue(russian, out translations) ? translations[index] : russian;
        }

        public static string Format(string russian, params object[] arguments)
        { return string.Format(Culture, Get(russian), arguments); }

        public static string Count(int amount, string one, string few, string many)
        {
            if (Code == "en") return Get(amount == 1 ? one : many);
            int last = amount % 10;
            int lastTwo = amount % 100;
            if (lastTwo >= 11 && lastTwo <= 14) return Get(many);
            if (last == 1) return Get(one);
            return Get(last >= 2 && last <= 4 ? few : many);
        }

        // Keep fractional points in run history. Only the displayed sum rounds up.
        public static string Score(decimal points) =>
            decimal.Ceiling(points).ToString("N0",Culture).Replace('\u00a0',' ').Replace('\u202f',' ');

        public static string CoinAmount(int amount)
        { return amount.ToString(Culture) + " " + Count(amount, "монета", "монеты", "монет"); }

        private static Dictionary<string, string[]> Read()
        {
            var catalog = new Dictionary<string, string[]>(StringComparer.Ordinal);
            using (var stream = GameFiles.Open("Languages/localization.tsv"))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var columns = line.Split('\t');
                    if (columns.Length != Codes.Length || Array.Exists(columns, string.IsNullOrWhiteSpace))
                        throw new InvalidDataException("Invalid localization row.");
                    for (int i = 0; i < columns.Length; i++) columns[i] = columns[i].Replace("\\n", "\n").Replace("\\s", " ");
                    catalog.Add(columns[0], columns);
                }
            }
            return catalog;
        }
    }
}
