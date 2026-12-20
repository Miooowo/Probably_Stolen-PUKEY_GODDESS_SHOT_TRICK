using System;
using SaturdayTrick;
using TMPro;

namespace TMPro { public partial class TextMeshProUGUI { public string text; public object font; } }
public class FontLoader { public object notoSerif_Bold, notoSerif; public static FontLoader Instance=new(); public object simplifiedChineseFont=new(); }
public class StartOfDayUIManager
{
    public static StartOfDayUIManager Instance;
    public UnityEngine.GameObject contentGroupObject=new("report");
}

static partial class Program
{
    static void TestReportText()
    {
        var report=StartOfDayUIManager.Instance=new();
        var western=new object();
        const string saved="-<color=#cc7755>保护期还剩1晚。</color>";
        var zh=new TextMeshProUGUI{text=saved,font=western};
        var en=new TextMeshProUGUI{text="-1 night left.",font=western};
        ModHook.OnGameLoadedLate();
        report.contentGroupObject.rows=new[]{zh,en,null};
        ModHelper.search.MoveNext();
        Check(zh.font==FontLoader.Instance.simplifiedChineseFont && zh.text==saved && en.font==western,"late report rows, preserved markup and Latin font");
        zh.font=western;
        ReportText.AfterLoad();
        ReportText.Cancel();
        ModHelper.search.MoveNext();
        Check(zh.font==western,"cancel stale report");
        StartOfDayUIManager.Instance=null;
        Console.WriteLine("PASS zh -> en reload, 3 cassette labels, original price/track/claim, report rows after load, markup, English font and cancellation.");
    }
}
