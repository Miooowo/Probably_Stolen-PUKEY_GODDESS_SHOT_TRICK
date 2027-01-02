using System;
using UnityEngine;
using SaturdayTrick;

namespace SaturdayTrick
{
    static partial class Afterglow {public static void Ensure(){} public static void Stop(){}}
}
public class DelegateAfterhourLocation
{
    public string Id;
    public GameObject panelObject;
    public Action enter,leave;
    public Action<CustomUIBuilder> build;
    public Func<bool> available,discovered;
    public bool usesAfterhourBag;
    public Func<string> panelTitle;
}
public class CustomUIBuilder
{
    public void AddLabel(string s){}
}
static partial class Program
{
    sealed class Roller:Random
    {
        readonly int roll,pick;
        public Roller(int n,int pick=0){roll=n;this.pick=pick;}
        public override int Next(int limit)=>limit==100?roll:Math.Min(pick,limit-1);
    }
    static void TestStore()
    {
        var uiManager=StoreUIManager.Instance;
        var menu=new GameObject("Pause");
        uiManager.escapeUIManager=new StoreUIManager{menuPanel=menu};
        uiManager.gameOptionUIManager=new StoreUIManager();
        ForAll("ui.escape-priority",(i,r)=>{
            KeyBindHelper.back=r.Next(2)==0;
            menu.activeSelf=r.Next(2)==0;
            uiManager.gameOptionUIManager.IsOpen=r.Next(2)==0;
            Check(SoulInput.YieldToMenu()==(menu.activeSelf || KeyBindHelper.back || uiManager.gameOptionUIManager.IsOpen),"menu priority");
            menu.activeSelf=KeyBindHelper.back=uiManager.gameOptionUIManager.IsOpen=false;
            Check(!SoulInput.YieldToMenu(),"shop interactive");
            KeyBindHelper.back=true;
            Check(SoulInput.YieldToMenu() && KeyBindHelper.GetBackDown(),"Back remains available to vanilla");
            KeyBindHelper.back=false;
            menu.activeSelf=true;
            Check(SoulInput.YieldToMenu(),"opening");
            menu.SetActive(true);
            Check(SoulInput.YieldToMenu(),"pause");
            menu.SetActive(false);
            uiManager.gameOptionUIManager.IsOpen=true;
            Check(SoulInput.YieldToMenu(),"options");
            uiManager.gameOptionUIManager.IsOpen=false;
        },100);
        Check(!SoulInput.YieldToMenu(),"resumed");
        Console.WriteLine("PASS 100 Back, pause, options and resume cycles.");
        var room=ModHelper.room;
        CustomUIManager.Instance=new CustomUIManager();
        var assets=CustomUIManager.Instance.art;
        var px=new Sprite();
        var line=new Sprite{rect=(1312,1199)};
        assets.Add("pgst_defeat",line);
        Check(Settings.pixels.Value && ModEntry.DefeatPortrait()==line && line.texture.filterMode==FilterMode.Bilinear,"old assets fallback");
        assets.Add("pgst_defeat_pixel",px);
        Check(ModEntry.DefeatPortrait()==px && px.texture.filterMode==FilterMode.Point,"pixel default");
        Settings.pixels.Value=false;
        Check(ModEntry.DefeatPortrait()==line,"line option");
        assets.Remove("pgst_defeat");
        Check(ModEntry.DefeatPortrait()==px,"fallback if line missing");
        assets.Add("pgst_defeat",line);
        Settings.pixels.Value=true;
        ForAll("ui.portrait-fallback",(i,r)=>{
            bool pixel=(i&1)!=0,hasPixel=(i&2)!=0,hasLine=(i&4)!=0;
            Settings.pixels.Value=pixel;
            if(hasPixel)assets["pgst_defeat_pixel"]=px;else assets.Remove("pgst_defeat_pixel");
            if(hasLine)assets["pgst_defeat"]=line;else assets.Remove("pgst_defeat");
            Check(ModEntry.DefeatPortrait()==(hasPixel&&(pixel||!hasLine)?px:hasLine?line:null),"portrait preference");
        },8);
        TestPreview(room);
        TestFilm(room);
        TestSequence(room);
        var d=new Duel(new Roller(99),20,new Progression("normal"),0,6);
        typeof(Duel).GetProperty("Guest").SetValue(d,d.GuestLimit+5);
        d.Lock(out _);d.Drink(0,out _);
        Check(d.BackRoom && d.Guest-d.GuestLimit==10,"back room");
        PlayerStore.Instance=new PlayerStore();
        SoulStore.Write("wins",6);
        SoulStore.Award(d,new Roller(0),48);
        SoulStore.Write("host0",42);
        Check(!SoulStore.Decline(-1,0) && !SoulStore.Decline(0,1),"ignore invalid and stale offers");
        Check(SoulStore.Decline(0,Souls.Silver) && SoulStore.Load().HandSize==2 &&
            SoulStore.Read("host0")==-1 && SoulStore.Slot(1)==0 && SoulStore.Slot(2)==1,"decline free key only");
        Check(!SoulStore.Decline(0,Souls.Silver) && !SoulStore.Decline(0,-1) &&
            !SoulStore.Buy(0,Souls.Silver,48),"cannot reuse dismissed offer");
        Check(SoulStore.Decline(1,0) && Store.playerCash==50 && SoulStore.Load().Wines==0,"no cost or unlock");
        Store.playerCash=0;
        Check(SoulStore.Decline(2,1) && Store.playerCash==0 && SoulStore.Load().Wines==0 &&
            SoulStore.Waiting && SoulStore.Collect() && !SoulStore.Waiting,"zero balance, rabbit independent");
        Console.WriteLine("PASS decline free and paid souls, empty slots, zero balance, rabbit unaffected.");
        int bunnies=0;
        for(int n=0;n<100;n++){
            PlayerStore.Instance=new PlayerStore();
            StoreStation.day=48;Store.data[ModEntry.Id+"duel.guestStep"]=6;
            Check(SoulStore.Wins==6&&!room.discovered(),"migrate");
            SoulStore.Award(d,new Roller(n),48);
            Check(SoulStore.Wins==7 && SoulStore.Slot(0)==Souls.Silver && SoulStore.Slot(1)==0 && SoulStore.Slot(2)==1,"three slots");
            SoulStore.Award(d,new Random(),48);
            Check(SoulStore.Wins==7 && SoulStore.Buy(0,Souls.Silver,48) && Store.playerCash==50,"free key");
            Check(!SoulStore.Buy(0,Souls.Silver,48) && SoulStore.Buy(1,0,48) && Store.playerCash==0 &&
                !SoulStore.Buy(2,1,48) && SoulStore.Slot(2)==1 && SoulStore.Load().Rank[0]==1,"purchase once");
            if(SoulStore.Collect())bunnies++;
            Check(!SoulStore.Collect() && Store.playerCash==(n<85?50:0),"plush once");
            Check(room.discovered() && room.available() && !room.usesAfterhourBag,"night destination");
            StoreStation.day=49;Check(!room.available(),"not tomorrow");
            StoreStation.day=48;
            Settings.pixels.Value=n%2==0;
            EnterNight(room);
            Check(ModEntry.DefeatPortrait()==(Settings.pixels.Value?px:line) && NightScreen.View.cut.ArtKey=="pgst_night_01","CG independent of counter portrait");
            Frame();NightRoom.Skip();
            Check(SoulStore.Load().Night==0,"skip alone cannot finish the night");
            Frame(space:true);
            Check(NightRoom.Phase==NightPhase.Unlock && !room.available() && !SoulStore.VisitRoom(48),"one night only");
            ReturnAndRead(room);
            Check(SoulStore.Load().Available(Souls.Lust,7,55) && !SoulStore.Load().Available(Souls.Lust,7,48),"lust next visit");
            if(n==0){
                StoreStation.day=55;
                // Pride is owned and Sloth is still on the counter. Lust is first among the lowest ranks.
                SoulStore.Award(d,new Roller(99),55);
                Check(SoulStore.Slot(0)==Souls.Gold && SoulStore.Slot(1)==Souls.Lust && SoulStore.Waiting,
                    "next victory can spawn lust among normal shop offers");
                Check(SoulStore.Buy(1,Souls.Lust,55) && SoulStore.Load().Rank[Souls.Lust]==1 &&
                    Store.playerCash==0 && SoulStore.CompletedNights==1,"buy lust without another unlock");
            }
        }
        Settings.pixels.Value=true;
        Console.WriteLine("PASS both portrait fallbacks and 100 independent visits with pixel CG.");
        Check(bunnies==85,"exactly 85/100");
        PlayerStore.Instance=new PlayerStore{playerCash=30};
        SoulStore.Write("candles",3);
        for(int i=0;i<4;i++)
        {
            var loss=new Duel(new Random(i),20,new Progression("normal"),new Progression("normal").Threshold(10),0,SoulStore.Load());
            SoulStore.RestoreCandles(loss);
            typeof(Duel).GetProperty("Phase").SetValue(loss,Stage.Perdition);
            loss.Practice=true;
            SoulStore.ResolveLoss(loss);
            Check(loss.Candles==3-i && loss.Loss==LossState.Pending,"practice cannot spend candles");
            loss.Practice=false;
            SoulStore.ResolveLoss(loss);
            SoulStore.ResolveLoss(loss);
            Check(loss.Candles==Math.Max(0,2-i) && !SoulStore.Bargain(loss),"one candle per loss");
            if(i<3) Check(loss.VisitMirror(true) && SoulStore.Bargain(loss) && !SoulStore.Bargain(loss) &&
                !loss.VisitMirror(true) && loss.CanExitRestroom,"one deal per visit");
            else Check(loss.Loss==LossState.Frozen && !loss.VisitMirror(true),"curse cap");
        }
        Check(Store.playerCash==0 && SoulStore.Load().Capacity==25,"mirror");
        SoulStore.Write("rank0",5);SoulStore.Write("rank18",1);
        var snapshot=SoulStore.Load();SoulStore.Commit();
        Check(snapshot.Income==2 && SoulStore.Load().Income==1 && SoulStore.Load().Rank[0]==4,"one visit buffs");
        Console.WriteLine("PASS exact 85/100, one-shot rewards, shop, migration, night map and encounter.");
    }
    static void TestPreview(DelegateAfterhourLocation room)
    {
        PlayerStore.Instance=new PlayerStore();
        StoreStation.day=2;
        Check(!room.available() && ModHelper.overkill!=null && ModHelper.demo!=null,"F9 entries");
        ModHelper.overkill();ModHook.OnShutterClosedEarly();
        Check(room.discovered() && room.available(),"preview survives closing");
        StoreStation.day=3;
        Check(!room.available(),"day rollover");
        ModHelper.overkill();ModHook.OnGameLoadedInit();
        Check(!room.available(),"no preview after reload");
        TransitUI.IsOpen=true;
        ModHelper.overkill();
        TransitUI.IsOpen=false;
        Check(TransitUI.refresh==1 && room.available(),"refresh open map");
        Store.lastAfterhourOutingDay=3;
        EnterNight(room);
        Check(room.panelTitle().Contains("测试"),"preview after outing recorded");
        Frame();NightRoom.Skip();Frame(space:true);
        Check(NightRoom.Phase==NightPhase.Unlock && NightScreen.View.test,"preview shows unlock");
        ReturnAndRead(room);
        Check(Store.data.Count==0 && Store.playerCash==50,"preview no mod progress");
        Check(!room.available() && Store.lastAfterhourOutingDay==3 && StoreStation.day==4,"no extra outing");
        StoreStation.day=4;
        ModHelper.overkill();
        SoulStore.Write("room",4);
        EnterNight(room);Frame();NightRoom.Skip();ClickNext();
        Check(!room.panelTitle().Contains("测试") && SoulStore.Load().Night==4,"formal win priority");
        ReturnAndRead(room);
        Console.WriteLine("PASS F9 Overkill map, closing, preview, reset, real win priority.");
    }
    static void TestSequence(DelegateAfterhourLocation room)
    {
        PlayerStore.Instance=new PlayerStore();
        Store.data[ModEntry.Id+"duel.guestStep"]=6;
        SoulStore.Write("rank7",1);
        SoulStore.Write("rank18",1);
        SoulStore.Write("rank20",1);
        SoulStore.Write("rank21",1);
        Difficulty.Current.id="normal";
        Queue(48);Arrive();ReadHelp();
        var d=DuelNow;
        Check(d.GuestLimit==66 && d.Story==3 && !room.discovered(),"enter level three");
        // A 15-point last glass from five below the cap is exactly +10.
        typeof(Duel).GetProperty("Active").SetValue(d,Array.Find(Proposal.List,p=>p.Kind==Trick.Triple));
        typeof(Duel).GetProperty("Guest").SetValue(d,61);
        var rack=(Bottle[])typeof(Duel).GetField("rack",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(d);
        Array.Fill(rack,Bottle.Get(20));
        Choose(0);Choose(1,true);
        Check(d.Guest==76 && d.BackRoom && d.Player==15 && SoulStore.Wins==7 && room.available(),"formal overkill");
        Check(d.Powers.Income==2 && SoulStore.Load().Income==1,"consumed once on pour");
        Check(d.WinBonus==1092 && d.OverkillBonus==300 && CounterView.receipt.Contains("+1092") &&
            CounterView.receipt.Contains("+300"),"triple and miser stack once on both win components");
        UI.ContinueConversation();Tick();
        Check(UI.currentDialog.plainText.Contains("后屋") && UI.currentDialog.choices.Count==1,"room invitation");
        Choose(0);End();
        Queue(48);Check(Store.storeClientManager.clientStack.Count==0,"no return after overkill");
        EnterNight(room);Frame();NightRoom.Skip();room.leave();MapUIManager.Instance.Current=null;
        Check(SoulStore.Read("memoDay",-1)==-1 && !SoulStore.Load().Available(2,7,55) && !room.available(),"early exit does not unlock lust");
        SoulStore.Write("rank0",1);
        Queue(55);Arrive();
        d=DuelNow;
        Check(d.Player==0 && d.Guest==0 && d.GuestLimit==72 && d.ChangePrice==0 && !room.available(),"following Saturday");
        typeof(Duel).GetProperty("Player").SetValue(d,2);
        var hand=(CardHand)d.Hand;
        hand.Clear();
        d.Powers.Rank[Souls.Silver]=d.Powers.Rank[Souls.Gold]=1;
        foreach(var c in new[]{Card.Inspect,Card.Cool,Card.Heaven,Card.Pair})hand.Add(c);
        Choose(0);Choose(3);Check(UI.currentDialog.choices.Count==5,"page one");
        Choose(3);Check(d.HandPage==3 && UI.currentDialog.choices.Count==3,"page two");
        Choose(1);Check(d.HandPage==0,"return to first page");
        Choose(2);Choose(2,true);
        Check(d.CoinPending && !CounterView.clickable && UI.currentDialog.choices.Count==1,"coin");
        Choose(0);Check(!d.CoinPending && d.Visible(2),"coin stopped");
        Choose(3);Choose(2);int cash=Store.playerCash;
        Choose(0,true);
        Check(!UI.currentDialog.choices[0].enabled() && Store.playerCash==cash && d.FirstCup==0 && d.Phase==Stage.Cups,"pair first");
        CounterView.pick(0);
        Choose(1,true);Check(d.HerCup==2 && d.Progress==1 && d.Phase==Stage.Reveal,"pair second");
        ModHook.OnShutterClosedEarly();Store.DismissCurrentClient();Restored();
        PlayerStore.Instance=new PlayerStore();
        ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(3));
        SoulStore.Write("rank0",1);Queue(6);Arrive();ReadHelp();Choose(0);
        typeof(Duel).GetProperty("Player").SetValue(DuelNow,DuelNow.PlayerLimit-1);
        Choose(2);cash=Store.playerCash;
        Check(DuelNow.Phase==Stage.Perdition && DuelNow.Loss==LossState.Restroom && DuelNow.Candles==0 &&
            UI.currentDialog.choices.Count==2,"old save has a candle");
        Choose(1);Choose(0);Check(Store.playerCash==cash && SoulStore.Load().Rank[15]==0,"back without bargain");
        Choose(1);Choose(1);
        Check(UI.currentDialog.plainText==Duel.Tainted && UI.currentDialog.choices.Count==1,"one purchase and exit");
        Choose(0);End();
        Check(ModHelper.ends==0 && Store.playerCash==cash-10 && SoulStore.Load().Rank[15]==1 && !SoulStore.Waiting,"mirror consequence");
        PlayerStore.Instance=new PlayerStore();
        ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(3));
        Queue(6);Arrive();ReadHelp();
        PrepareTriple(DuelNow,-1,true);
        Choose(0);Choose(1,true);
        Store.playerCash=0;
        Choose(1);
        Check(!UI.currentDialog.choices[1].enabled(),"native mirror cannot overdraw");
        Choose(0);Choose(0);End();
        Check(ModHelper.ends==0 && SoulStore.Read("candlesSpent")==1 && SoulStore.Load().Rank[15]==0 && Store.playerCash==0,
            "can refuse at zero credits and leave without ending");
        Console.WriteLine("PASS native overkill invitation, one night, next Saturday, 4 cards, coin, pair, loss bargain.");
    }
}
