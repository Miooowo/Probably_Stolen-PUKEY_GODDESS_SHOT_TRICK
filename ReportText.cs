using System.Collections;
using TMPro;

namespace SaturdayTrick
{
    internal static class ReportText
    {
        static int generation;
        internal static void Cancel() => generation++;

        // EmporiumEntry builds the rows after the load callback returns.
        internal static void AfterLoad()
        {
            int current = ++generation;
            if (StartOfDayUIManager.Instance != null)
                ModHelper.StartCoroutine(ModEntry.Id, OnceBuilt(current));
        }

        static IEnumerator OnceBuilt(int current)
        {
            yield return null;
            if (current == generation) Refresh();
        }

        internal static void Refresh()
        {
            var report = StartOfDayUIManager.Instance;
            var fonts = FontLoader.Instance;
            if (report == null || report.contentGroupObject == null || fonts == null ||
                fonts.simplifiedChineseFont == null) return;
            // nightLogs contains rendered strings, not localization keys. Keep the saved facts.
            foreach (var row in report.contentGroupObject.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (row == null || row.font == fonts.simplifiedChineseFont || string.IsNullOrEmpty(row.text)) continue;
                foreach (char c in row.text)
                {
                    if (c < '\u3400' || c > '\u9fff') continue;
                    row.font = fonts.simplifiedChineseFont;
                    break;
                }
            }
        }
    }
}
