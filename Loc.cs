using System;
using System.Globalization;

namespace SaturdayTrick
{
    internal enum Language { Simplified, Traditional, English }

    internal static partial class Loc
    {
        internal const string Auto = "Auto", Simplified = "简体中文", Traditional = "繁體中文", English = "English";
        internal static Language Current { get; private set; }
        internal static bool JapaneseName { get; private set; }

        // Never consult Windows' culture. The player's in-game locale owns Auto.
        internal static bool Select(string preference, string gameCode)
        {
            string code = (gameCode ?? "").Trim().Replace('_','-').ToLowerInvariant();
            var before = Current;
            bool oldName = JapaneseName;
            JapaneseName = false;
            switch (preference)
            {
                case Simplified: Current = Language.Simplified; break;
                case Traditional: Current = Language.Traditional; break;
                case English: Current = Language.English; break;
                default:
                    JapaneseName = code == "ja" || code.StartsWith("ja-", StringComparison.Ordinal);
                    if (code == "" || JapaneseName) Current = Language.Simplified;
                    else if (code == "zh" || code.StartsWith("zh-", StringComparison.Ordinal) ||
                             code == "zhhant" || code == "zhtw" || code == "zhcn" || code == "zhhans")
                    {
                        bool hant = code == "zhhant" || code == "zhtw" || code.Contains("-hant") ||
                            code.Contains("-cht") || (!code.Contains("-hans") &&
                            (code.Contains("-tw") || code.Contains("-hk") || code.Contains("-mo")));
                        Current = hant ? Language.Traditional : Language.Simplified;
                    }
                    else Current = Language.English;
                    break;
            }
            return before != Current || oldName != JapaneseName;
        }

        internal static string T(string key)
        {
            if (Current == Language.Simplified || string.IsNullOrEmpty(key)) return key;
            if (!Catalog.TryGetValue(key, out var item)) return key;
            return Current == Language.Traditional ? item.Traditional : item.English;
        }

        internal static string F(string key, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, T(key), args);
    }
}
