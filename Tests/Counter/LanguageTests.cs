using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine.Localization;
using SaturdayTrick;

static partial class Program
{
    static void TestDeferredLocale()
    {
        var old = new UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale>();
        var next = new UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale>();
        var failed = new UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale>();
        var e = new ModEntry();
        var manifest = new ModManifest();
        UnityEngine.Localization.Settings.LocalizationSettings.pending = old;
        e.Init(manifest);
        e.OnEnable();
        Check(Loc.Current == Language.Simplified && !old.IsDone, "startup does not wait for localization");
        Locale.current = "zh-Hant";
        old.Complete(new Locale("en"));
        Check(Loc.Current == Language.Traditional, "stale startup locale cannot override game locale event");
        e.OnDisable();
        UnityEngine.Localization.Settings.LocalizationSettings.pending = next;
        e.OnEnable();
        next.Complete(new Locale("en"));
        Check(Loc.Current == Language.English && ModHelper.specialTitle.Contains("Drunk on You"),
            "deferred locale updates manifest and debug labels");
        e.OnDisable();
        UnityEngine.Localization.Settings.LocalizationSettings.pending = failed;
        e.OnEnable();
        failed.Complete(null, UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Failed);
        Check(Loc.Current == Language.English, "failed locale preserves last known mod language");
        e.OnDisable();
        UnityEngine.Localization.Settings.LocalizationSettings.pending =
            new UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale> { Valid = false };
        e.OnEnable();
        Check(Loc.Current == Language.English, "invalid locale operation preserves last known language");
        e.OnDisable();
        UnityEngine.Localization.Settings.LocalizationSettings.pending = null;
        Console.WriteLine("PASS deferred locale, stale callback, invalid and failed operation.");
    }

    static void TestLanguages(ModManifest manifest)
    {
        static bool Latin(string s) => !string.IsNullOrEmpty(s) && !Regex.IsMatch(s, @"[\u3400-\u9fff]");
        static string Tokens(string s) => string.Join("|",Regex.Matches(s,@"\{\d+\}|<[^>]+>").Select(m=>m.Value).OrderBy(x=>x));
        Check(Settings.language.Value==Loc.Auto && Settings.languages.SequenceEqual(
            new[]{Loc.Auto,Loc.Simplified,Loc.Traditional,Loc.English}),"four language options, Auto by default");
        Check(Loc.Current==Language.English && Settings.languageLabel()=="Language" &&
            Latin(manifest.Name+manifest.Description) && ModHelper.specialTitle.Contains("Drunk on You"),"main menu English at launch");
        foreach(var entry in Loc.Catalog)
        {
            var (tw,en)=entry.Value;
            Check(Latin(en) && !string.IsNullOrWhiteSpace(tw) && Tokens(entry.Key)==Tokens(en) &&
                Tokens(entry.Key)==Tokens(tw),"untranslated or broken placeholders: "+entry.Key);
        }
        foreach(var get in ModHelper.endings.Values){
            var ending=get();
            Check(Latin(ending.title) && Latin(ending.line) && ending.title.Contains("BAD END"),"English ending");
        }
        foreach (var key in FemmeStory.FirstLoss) Check(Latin(Loc.T(key)), "shared defeat scene");
        foreach(var field in typeof(FemmeLines).GetFields(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)){
            foreach(var key in field.GetValue(null) as string[] ?? new[]{(string)field.GetValue(null)})
                Check(Loc.Catalog.ContainsKey(key) && Latin(Loc.T(key)),"dialogue pool entry "+field.Name);
        }
        var book=new Souls();
        for(int i=0;i<book.Rank.Length;i++)
            for(int r=0;r<Souls.Max(i);r++){
                book.Rank[i]=r;
                Check(Latin(book.Name(i)) && Latin(book.Effect(i)),"English shop reward "+i);
            }
        foreach(var rule in Proposal.List)
            Check(Latin(rule.Name) && Latin(rule.Line) && Latin(rule.Effect),"English trick");
        for(int i=10;i<=120;i+=10)Check(Latin(Bottle.Get(i).Name),"English drinks");
        var film=new NightReel(false,true);
        do { Check(Latin(film.Current.Line+"."),"English film"); } while(film.Step(false));
        Check(NightReel.MemoTitle=="Femme's Note" && Latin(NightReel.MemoText+NightReel.UnlockText) &&
            Latin(ModHelper.room.panelTitle()),"English opening, memo and unlock");

        PlayerStore.Instance=new PlayerStore();
        Queue(6);Arrive();
        Check(UI.currentDialog.title=="Femme Soule" && Latin(UI.currentDialog.plainText),"English greeting");
        ReadHelp();
        Check(UI.currentDialog.plainText.Contains("Femme Soule") &&
            UI.currentDialog.choices.All(c=>Latin(c.reply.plainText)) && Latin(CounterView.receipt),"English responses");
        for(Card c=Card.Inspect;c<=Card.Liver;c++)
            Check(Latin(DuelNow.CardLabel(c)) && Latin(DuelNow.DescribeCard(c)),"English card "+c);
        Choose(1);
        Check(UI.currentDialog.choices[1].reply.plainText=="Swap bottles (20 cr)" &&
            Latin(UI.currentDialog.plainText),"English paid swap");
        Choose(2);End();
        foreach(string code in new[]{"zh-Hant","zh_TW","zh-HK","zh-MO","zh-Hant-TW"}){
            Locale.current=code;
            Check(Loc.Current==Language.Traditional && Settings.languageLabel()=="語言" &&
                ModHelper.endings[ModEntry.Intoxicated]()==("為你沉醉  ·  BAD END","“你對我太沉醉了吧？”") &&
                ModHelper.specialTitle.Contains("為你沉醉") && NightReel.MemoTitle=="梵·醺兒的筆記","traditional "+code);
        }
        PlayerStore.Instance=new PlayerStore();Queue(6);Arrive();ReadHelp();
        Check(UI.currentDialog.title=="梵·醺兒" && UI.currentDialog.plainText.Contains("親愛的") &&
            UI.currentDialog.choices[1].reply.plainText.Contains("換幾瓶"),"traditional conversation");
        Choose(2);End();
        Settings.language.Set(Loc.Simplified);
        Locale.current="en-US";
        Check(Loc.Current==Language.Simplified && Settings.languageLabel()=="语言","manual simplified overrides English");
        Settings.language.Set(Loc.Traditional);
        Check(Loc.Current==Language.Traditional && Proposal.List[0].Effect.Contains("信用點"),"manual traditional");
        Settings.language.Set(Loc.English);Locale.current="zh-Hans";
        Check(Loc.Current==Language.English && Loc.T("信用点")=="credits","English manual persists");
        Settings.language.Set(Loc.Auto);
        Check(Loc.Current==Language.Simplified && Proposal.List[0].Effect.Contains("信用点"),"Auto reads current game language immediately");
        Locale.current="en-GB";
        Check(Loc.Current==Language.English && ModHelper.specialTitle.Contains("ends run now"),"English region");
        Locale.current="zh-CN";
        PlayerStore.Instance=new PlayerStore();ModHook.OnGameLoadedInit();
        Console.WriteLine($"PASS {Loc.Catalog.Count} text entries, main menu English, traditional variants, native choices, endings, F9, all overrides and Auto.");
    }
}
