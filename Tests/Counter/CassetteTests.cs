using System;
using System.Collections.Generic;
using System.Linq;
using SaturdayTrick;

public class HealthData
{
    public static bool IsAlcoholAddicted()=>PlayerStore.Instance.startingPerks.Contains("alcohol_addiction");
    public int daysSinceAlcoholConsumption=3, drinks;
    public void ConsumeAlcohol(int level){drinks++;daysSinceAlcoholConsumption=-level;}
    public static int luck,reads;
    public static int GetLuck(){reads++;return luck;}
}
public class EmporiumEntry
{
    public static EmporiumEntry Instance=new();
    public object invElement=new();
    public bool full,counterFull;
    public List<GameItem> items=new(),front=new(),loot=new();
    public List<GameItem> cassettePlayerElement=new();
    public List<GameItem> GetAllItems()=>items.Concat(front).Concat(loot).ToList();
}
public static class GraphUtils { public static void CollectAllChildrenType<T>(List<T> slot,List<T> all)=>all.AddRange(slot); }
public static class HiddenStashHelper { public static List<GameItem> GetParkedItems()=>parked; public static List<GameItem> parked=new(); }
public class GameItem
{
    public string identifier;
    public string name,shortDescription,flavorText,track,sprite,kind;
    public long unitValue;
    public bool owned,sounds;
    public object parentInventory;
    public GameItem SetSpriteAndShapeFromMod(string id,string asset){sprite=id+":"+asset;return this;}
    public void SetGameItemType(string value)=>kind=value;
    public bool IsTag(string tag)=>tag==CassetteHelper.CASSETTE_TAG && track!=null;
    public void Destroy(){if(parentInventory!=null)throw new Exception("destroyed inventory item");}
}
public static class ItemDirectory {public static GameItem CreateEmptyItem(string id)=>new(){identifier=id};}
public class ModItemDirectory
{
    public static Dictionary<string,Func<GameItem>> Entries=new();
    public void Add(string id,Func<GameItem> create)=>Entries.Add(id,create);
}
public static class CassetteHelper
{
    public const string CASSETTE_TAG="CASSETTE_TAG";
    public static void InitCassetteItem(GameItem item,string key)=>item.track=key;
}
public static class AudioHelper {public static void InitCassette(GameItem item)=>item.sounds=true;}

static partial class Program
{
    static void TestTape()
    {
        ModHook.OnModItemDirectoryInit(new ModItemDirectory());
        var inv=EmporiumEntry.Instance;
        var oldSave=PlayerStore.Instance;
        int State()=>ModHelper.GetModDataInt(ModEntry.Id,DemonsShot.Gift,0);
        var audio=AudioManager.Instance;
        AudioManager.Instance=null;
        Check(ModHelper.tapes.Count==3 && ModItemDirectory.Entries.Count==3,"3 F9 choices and 3 items");
        foreach(var grade in new[]{"完好","受损","损坏"})
            ModHelper.tapes["音乐磁带 - DEMON'S SHOT（"+grade+"）"]();
        AudioManager.Instance=audio;
        for(int i=0;i<3;i++){
            var t=inv.items[i];
            string suffix=new[]{"","l","d"}[i];
            Check(t.owned && t.sounds && t.kind==(i==0?"LUXURY_ITEM":"ART") &&
                t.track==ModEntry.Id+":pgst_demons_shot"+suffix && t.sprite==ModEntry.Id+":pgst_demons_shot" &&
                t.unitValue==new[]{150,70,35}[i] && t.track==ModHelper.SpawnItem(DemonsShot.ItemId+suffix).track,
                "playable tape "+suffix);
        }
        Check(State()==0 && Store.data.Count==0 && inv.front.Count==0,"F9 leaves all gifts unclaimed");
        var damaged=inv.items[1];
        var other=new GameItem{identifier=DemonsShot.ItemId+"other",name="Other"};
        inv.front.Add(other);
        inv.cassettePlayerElement.Add(inv.items[0]);
        HiddenStashHelper.parked.Add(inv.items[2]);
        inv.items.RemoveAt(2);
        inv.items.RemoveAt(0);
        Settings.language.Set(Loc.English);
        Check(damaged.name=="Music Cassette - DEMON'S SHOT (Damaged)" &&
            inv.cassettePlayerElement[0].name.EndsWith("(Pristine)") &&
            HiddenStashHelper.parked[0].name.EndsWith("(Corrupted)") && other.name=="Other","refresh only owned mod ids");
        damaged.name="音乐磁带 - DEMON'S SHOT（受损）";
        damaged.flavorText="旧描述";
        damaged.unitValue=67;
        ModHook.OnGameLoadedLate();
        Check(damaged.name.EndsWith("(Damaged)") && damaged.flavorText.Contains("last call") &&
            damaged.unitValue==67 && damaged.track.EndsWith("shotl") && State()==0 && inv.items.Single()==damaged,
            "reload replaces text only");
        Check(ModHelper.tapes.Count==3 && ModHelper.tapes.ContainsKey("Music Cassette - DEMON'S SHOT (Pristine)") &&
            ModHelper.SpawnItem(DemonsShot.ItemId+"d").name=="Music Cassette - DEMON'S SHOT (Corrupted)","English tapes");
        Settings.language.Set(Loc.Traditional);
        Check(damaged.name.Contains("受損") && damaged.flavorText.Contains("打烊了還想聽"),"live traditional tape");
        inv.items.Clear(); inv.front.Clear();inv.cassettePlayerElement.Clear();HiddenStashHelper.parked.Clear();
        TestReportText();
        Check(ModHelper.tapes.Count==3 && ModHelper.tapes.ContainsKey("音樂錄音帶 - DEMON'S SHOT（受損）") &&
            ModHelper.SpawnItem(DemonsShot.ItemId+"l").name=="音樂錄音帶 - DEMON'S SHOT（受損）","Traditional tapes");
        Settings.language.Set(Loc.Auto);
        ModHelper.SetModDataInt(ModEntry.Id,"duel.guestStep",6);
        inv.full=true;
        DemonsShot.OnVictory();
        Check(State()==1 && inv.items.Count==0,"full inventory queues old save reward");
        inv.full=false;
        ModHook.OnShutterOpenedLate();
        DemonsShot.OnVictory();
        ModHook.OnShutterOpenedLate();
        Check(inv.items.Count==1 && State()==2 && inv.items[0].track.EndsWith("shotl"),"deliver pending worn tape once");
        SoulStore.Write("nightCount",2);SoulStore.Write("lastNight",13);
        int day=StoreStation.day;StoreStation.day=14;
        inv.counterFull=true;ModHook.OnShutterOpenedLate();
        Check(inv.front.Count==0 && inv.items.Count==1,"do not silently redirect full front counter");
        inv.counterFull=false;StoreStation.day++;ModHook.OnShutterOpenedLate();ModHook.OnShutterOpenedLate();
        Check(inv.front.Count==1 && inv.front[0].track.EndsWith("shot"),"retry pristine on next opening");
        inv.front.Clear();StoreStation.day=day;
        PlayerStore.Instance=new PlayerStore();
        var incomplete=new LoadedMod();
        incomplete.Sounds.Remove("pgst_demons_shotl");
        ModHook.OnModAssetsLoaded(incomplete);
        DemonsShot.OnVictory();
        Check(State()==1 && inv.items.Count==1,"no reward when MP3 is missing");
        ModHelper.tapes["音乐磁带 - DEMON'S SHOT（完好）"]();
        Check(inv.items.Count==2 && State()==1,"other variants work with one MP3 missing");
        ModHook.OnModAssetsLoaded(new LoadedMod());
        AudioManager.Instance.loaded=false;
        DemonsShot.OnVictory();
        Check(State()==1 && inv.items.Count==2,"no broken item if audio missing");
        AudioManager.Instance.loaded=true;
        DemonsShot.OnVictory();
        Check(State()==2 && inv.items.Count==3 && inv.items[2].unitValue==70,"different save earns its own damaged tape");
        PlayerStore.Instance=oldSave;
        DemonsShot.OnVictory();
        Check(inv.items.Count==3,"no repeat on return to old save");
        PlayerStore.Instance=new PlayerStore();
        inv.items.Clear();
        TestSearch();
        Console.WriteLine("PASS 3 F9 tapes, bilingual labels + Chinese, 150/70/35, legacy save, full bag/counter, missing audio and retries.");
    }

    static void TestSearch()
    {
        ForAll("tape.search-threshold",(roll,r)=>Check(DemonsShot.FindsTape(roll)==(roll<666),"fixed odds"),100000);
        Check(Enumerable.Range(0,100000).Count(DemonsShot.FindsTape)==666 &&
              DemonsShot.FindsTape(665) && !DemonsShot.FindsTape(666),"exact 0.666 percent");
        DemonsShot.TestRolls=0;
        var inv=EmporiumEntry.Instance;
        var map=MapUIManager.Instance;
        HealthData.luck=1980;HealthData.reads=0;
        map.Current=new DelegateAfterhourLocation{Id="other"};
        ModHook.OnAfterhourArriveLate("other");
        Store.scavengingAttempts=1;ModHook.RaiseGameSaving();
        Check(inv.loot.Count==0 && HealthData.reads==0,"no effect outside dumping ground");
        map.Current.Id="dumping_ground";
        Store.scavengingAttempts=0;
        ModHook.OnAfterhourArriveLate("dumping_ground");
        var first=ModHelper.search;
        first.MoveNext();first.MoveNext();
        Check(inv.loot.Count==0 && HealthData.reads==0,"no roll on blocked attempt or idle frame");
        Store.scavengingAttempts=3;ModHook.RaiseGameSaving();
#if LEGACY_MODHOOK
        Check(ModHook.SavingListeners==0 && HealthData.reads==0,"no pre-save event in legacy builds");
#else
        Check(ModHook.SavingListeners==1 && DemonsShot.TestRolls==3 && HealthData.reads==0,"save drains all pending searches before the next frame");
#endif
        first.MoveNext();first.MoveNext();ModHook.RaiseGameSaving();
        Check(inv.loot.Count==3 && DemonsShot.TestRolls==3 && HealthData.reads==0 && inv.loot.All(x=>x.track.EndsWith("shotd") && x.unitValue==35),
            "each accepted attempt rolls once, batched and no duplicate on save");
        ModHook.OnGameLoadedInit();ModHook.OnGameLoadedLate();
        first.MoveNext();ModHelper.search.MoveNext();
        Check(inv.loot.Count==3 && DemonsShot.TestRolls==3 && HealthData.reads==0,"restore cannot replay searches");
        Store.scavengingAttempts++;ModHook.OnAfterhourLeaveEarly("dumping_ground");
        map.Current=null;Store.scavengingAttempts++;ModHelper.search.MoveNext();
        Check(inv.loot.Count==4 && DemonsShot.TestRolls==4 && HealthData.reads==0 && Store.data.Count==0 &&
            inv.items.Count==0 && inv.front.Count==0,"flush last attempt and stop before leaving");
        HealthData.luck=0;inv.loot.Clear();PlayerStore.Instance=new PlayerStore();
        Console.WriteLine("PASS scavenging: 666/100000, no luck reads. No idle, other area or reload duplicates.");
    }
}
