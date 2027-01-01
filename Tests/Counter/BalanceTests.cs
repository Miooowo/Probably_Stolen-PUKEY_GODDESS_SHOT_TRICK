using System;
using System.Linq;
using System.Reflection;
using SaturdayTrick;
using UnityEngine;
using UnityEngine.Localization;

static partial class Program
{
    static void TestBalanceRoutes(Action<int> fresh)
    {
        TestFragment(fresh);
        Check(!Settings.casual.Value,"casual off by default");
        fresh(6);
        SoulStore.Write("rank7",0);
        SoulStore.Write("rank"+Souls.Miser,1);
        Store.startingPerks.Add("alcohol_addiction");
        var d=OpenBar(13,true);
        var health=Store.healthData;
        Check(d.PlayerLimit==25 && d.Addicted && health.drinks==1 && health.daysSinceAlcoholConsumption==-1,
            "aperitif uses real trait and native drink route");
        var table=HellBar.Visit.Table;
        var film=new BarPlayback(table,HellBar.Play);
        var board=new BarBoard();
        for(int i=1;i<=2;i++)
        {
            int before=Store.playerCash, priorXP=d.XP;
            PrepareTriple(d,12,true);
            ((CardHand)d.Hand).Add(Card.Drunk);
            ((CardHand)d.Hand).Add(Card.Liver);
            Check(PlayBar(BarMove.Pour),"tie pour");
            Time.frameCount++;
            Check(film.Press(BarMove.Pick,0,Store.playerCash) && d.Phase==Stage.Tie && d.CandlesSpent==0 &&
                d.Guest==78 && d.WinBonus==(d.Player+78)*12 && d.OverkillBonus==0 &&
                Store.playerCash==before+180+d.WinBonus && d.XP==priorXP+17 &&
                d.XPFraction==i*25 && d.Draws.Count==0 && !d.BackRoom && !SoulStore.Waiting,"tie pays once with both buffs");
            Check(health.drinks==2 && health.daysSinceAlcoholConsumption==-4 && SoulStore.Wins==6 &&
                SoulStore.Load().Income==1 && d.Powers.Income==2,"no shortening or replay of one-use perk");
            int paid=Store.playerCash;
            Time.frameCount++;film.Tick(2,paid);
            board.Draw(table,paid,film);
            Check(board.Parts.Any(x=>x.Text==Loc.T("平局 · 免费重赛")) && !film.Press(BarMove.Pick,0,paid),"actual tie panel");
            Time.frameCount++;film.Tick(3,paid);
            Time.frameCount++;film.Tick(1,paid);
            Check(!film.Busy && d.Phase==Stage.Bottles && d.Rematches==i && d.Round==1 && !table.FreeToLeave &&
                !d.CanSip && d.Player==0 && d.Guest==0 && d.Progress==0 && d.Active==null && d.Hand.Count==0 &&
                d.PlayerLimit==24+d.Level && d.GuestLimit==66 && d.ChangePrice==0 &&
                Store.lastAfterhourOutingDay==13 && Store.playerCash==paid && !PlayBar(BarMove.Next),
                "free auto-rematch without extra outing, reset match state");
        }
        PrepareTriple(d,0);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,0) && SoulStore.Wins==7 &&
            d.Wins==1 && PlayBar(BarMove.Return),"a real win after two ties counts once");
        FinishBarReturn();

        Settings.casual.Set(true);
        fresh(6);
        SoulStore.Write("rank7",0);
        d=OpenBar(14);
        Check(!d.Addicted && d.PlayerLimit==15 && d.Casual,"no trait bonus for ordinary players");
        PrepareTriple(d,-1,true);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Loss==LossState.SafeReturn &&
            Store.healthData.drinks==0 && !PlayBar(BarMove.Stay) && !PlayBar(BarMove.InspectMirror),"no forced ending");
        board.Draw(HellBar.Visit.Table,Store.playerCash);
        Check(board.Parts.Any(x=>x.Action==BarMove.Return) && PlayBar(BarMove.Return),"safe exit from bar");
        FinishBarReturn();

        fresh(6);
        SoulStore.Write("rank7",0);
        Store.startingPerks.Add("alcohol_addiction");
        Queue(6);Arrive();ReadHelp();
        d=DuelNow;
        PrepareTriple(d,10,true);
        Choose(0);Choose(1,true);
        int balance=Store.playerCash;
        Check(d.Phase==Stage.Tie && Store.healthData.daysSinceAlcoholConsumption==-4 &&
            !SoulStore.Waiting && d.CandlesSpent==0 && d.XP==17,"Saturday tie, XP and alcohol");
        UI.HasPausedConversation=true; Tick(4);
        Check(d.Phase==Stage.Tie,"pause holds rematch");
        UI.HasPausedConversation=false; Tick(3);
        Check(d.Phase==Stage.Bottles && d.Rematches==1 && UI.currentDialog.choices.Count==2 &&
            Store.playerCash==balance && !d.Leave(),"same Saturday, two legal choices");
        PrepareTriple(d,-1,true);
        Choose(0);Choose(1,true);
        Check(d.Loss==LossState.SafeReturn && d.XP==34 && d.XPFraction==50,"post-tie solo loss");
        End();
        Check(ModHelper.ends==0 && SoulStore.Wins==6,"safe counter return");
        Store.startingPerks.Clear();
        Queue(13);Arrive();
        Check(!DuelNow.Addicted && DuelNow.PlayerLimit==14+DuelNow.Level,"recovered trait removed");
        Choose(2);End();

        fresh(6);
        SoulStore.Write("rank"+Souls.Curse,3);
        d=OpenBar(16);
        PrepareTriple(d,-1,true);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Loss==LossState.Frozen &&
            !PlayBar(BarMove.Return),"casual mode cannot bypass curse III");
        MapUIManager.Instance.Current=null;ModHook.OnGameLoadedInit();
        Settings.casual.Set(false);
        // A tie can cross a candle threshold before the next match of this visit.
        foreach (int unlock in new[]{3,6,10})
        {
            fresh(6);
            SoulStore.Write("rank7",0);
            SoulStore.Write("candles",0);
            var rules=new Progression(Difficulty.Current.id);
            ModHelper.SetModDataInt(ModEntry.Id,"duel.xp."+rules.Mode,rules.Threshold(unlock)-1);
            Queue(6);Arrive();ReadHelp();
            d=DuelNow;
            Check(d.EntryLevel==unlock-1 && d.Candles==0,"pre-tie empty candle balance");
            PrepareTriple(d,0,true);
            Choose(0);Choose(1,true);
            Check(d.Phase==Stage.Tie && d.Level==unlock && d.Candles==0,"tie grants level before rematch");
            Tick(3);
            Check(d.Rematches==1 && d.EntryLevel==unlock && d.Candles==1,"new candle on rematch");
            PrepareTriple(d,-1,true);
            Choose(0);Choose(1,true);
            Check(d.Loss==LossState.Restroom && d.Candles==0 && SoulStore.Read("candlesSpent")==d.CandleLimit,
                "only the following solo loss spends the unlocked candle");
            Choose(0);End();
            Check(ModHelper.ends==0,"return from restroom without an ending");
            Console.WriteLine($"PASS tie to Lv.{unlock}, free rematch, new candle spent once, no ending.");
        }
        Console.WriteLine("PASS Saturday and bar auto rematches, paused replay, persistent multipliers, XP, addiction, safe exit and curse III.");
        TestDrinkCoverage();
    }

    static void TestFragment(Action<int> fresh)
    {
        void Rack(Duel duel,int id) => Array.Fill((Bottle[])typeof(Duel)
            .GetField("rack",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(duel),Bottle.Get(id));
        void Set(Duel duel,string key,int value)=>typeof(Duel).GetProperty(key).SetValue(duel,value);
        fresh(10); // An older save at 138. Rank 2 means the Lust series, not the fragment.
        SoulStore.Write("night",1);
        SoulStore.Write("rank"+Souls.Lust,1);
        Queue(6);Arrive();ReadHelp();
        var d=DuelNow;
        Check(d.Story==3 && d.GuestLimit==78 && d.ChallengeTitle.Contains("呕吐之吻"),"legacy gate at counter");
        Set(d,"Guest",73); Rack(d,20);
        Choose(0);
        ((CardHand)d.Hand).Add(Card.Kiss);
        Choose(1,true);
        Check(d.Phase==Stage.Win && !d.KissUsed && d.NextGuestLimit==78 && SoulStore.Wins==11 &&
            !SoulStore.Load().KissVictory && SoulStore.Slot(0)!=Souls.ThirdKey,"merely holding Kiss cannot unlock");
        SayBye();

        d=OpenBar(7);
        Set(d,"Player",d.PlayerLimit-5);
        Set(d,"Guest",74);
        Rack(d,70);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,0) && d.Hand.Count==2 &&
            d.Hand[1]==Card.Kiss && !d.KissUsed && PlayBar(BarMove.Next),"drink Amaretto for Kiss");
        Rack(d,10);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Card,1) && d.MustPick &&
            PlayBar(BarMove.Pick,0) && d.Guest==77 && d.Hand.Count==0 && PlayBar(BarMove.Next) &&
            d.KissUsed && !d.Transferred && !SoulStore.Load().KissVictory,"nonlethal Kiss earlier in the duel");
        Rack(d,10);
        Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,0) && d.Phase==Stage.Win &&
            !d.Overkill && d.Guest==78 && d.DropsFragment && SoulStore.Load().KissVictory &&
            SoulStore.Slot(0)==Souls.ThirdKey && SoulStore.Wins==12 && !SoulStore.Award(d,new Roller(99),7,true),
            "ordinary bar win, fragment first, single settlement");
        Check(PlayBar(BarMove.Return),"return for fragment"); FinishBarReturn();

        Queue(13);Arrive();
        d=DuelNow;
        Check(d.Story==3 && d.GuestLimit==78 && d.ChallengeTitle.Contains("女神碎片"),"claim first");
        Set(d,"Guest",73); Rack(d,20); Choose(0);Choose(1,true);
        Check(SoulStore.Slot(0)==Souls.ThirdKey && SoulStore.Read("reserve"+Souls.ThirdKey)==0,
            "unclaimed fragment stays visible without a second copy");
        SayBye();
        int cash=Store.playerCash;
        Check(SoulStore.Buy(0,Souls.ThirdKey,13) && !SoulStore.Buy(0,Souls.ThirdKey,13) &&
            Store.playerCash==cash && SoulStore.Wins==13,"free once, preserves lifetime wins");
        d=OpenBar(14);
        Check(d.Story==4 && d.GuestLimit==108 && PlayBar(BarMove.Return),"no saved-up tier jumps");
        FinishBarReturn();

        foreach(string outcome in new[]{"practice","tie","loss","win"})
        {
            fresh(6);
            SoulStore.Write("rank"+Souls.Lust,1);
            d=new Duel(new Roller(99),20,new Progression("normal"),0,6,SoulStore.Load());
            d.Practice=outcome=="practice";
            ((CardHand)d.Hand).Add(Card.Kiss);
            Set(d,"Player",d.PlayerLimit-1);
            Set(d,"Guest",d.GuestLimit-(outcome=="loss"?20:outcome=="tie"?15:10));
            Check(d.Lock(out _) && d.Use(0,0,0,out _) && d.Drink(0,out _) && d.KissUsed,"Kiss then "+outcome);
            if(outcome=="tie" || outcome=="loss")
                Check(d.Next() && d.Lock(out _) && d.Drink(0,out _) &&
                    d.Phase==(outcome=="tie"?Stage.Tie:Stage.Perdition),"finish "+outcome);
            Check(SoulStore.Award(d,new Roller(99),6)==(outcome=="win") &&
                (SoulStore.Slot(0)==Souls.ThirdKey)==(outcome=="win"),"qualifying win only "+outcome);
            if(outcome=="tie")
            {
                Check(d.Rematch() && !d.KissUsed,"rematch starts a new duel");
                Set(d,"Guest",d.GuestLimit-5);
                Check(d.Lock(out _) && d.Drink(1,out _) && SoulStore.Award(d,new Roller(99),6) &&
                    !SoulStore.Load().KissVictory,"a different duel cannot complete the requirement");
            }
        }
        Console.WriteLine("PASS 138 -> 78, holding vs using Pukey Kiss, ordinary win a round later, free fragment, next 108, no practice/tie/loss carryover.");
    }

    static void TestDrinkCoverage()
    {
        Store.startingPerks.Add("alcohol_addiction");
        var health=Store.healthData;
        Duel TestDrink(int id,Card card=Card.None,int second=0,bool demo=false)
        {
            var d=new Duel(new RouteRandom(),20,new Progression("normal"),0,6);
            d.Practice=demo;d.EnableAddiction(0);
            if(card!=Card.None)((CardHand)d.Hand).Add(card);
            typeof(Duel).GetProperty("Player").SetValue(d,21);
            d.Powers.Rank[2]=d.Powers.Rank[3]=d.Powers.Rank[4]=1;
            d.Lock(out _);
            var cups=(Bottle[])typeof(Duel).GetField("cups",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
            cups[0]=Bottle.Get(id); cups[1]=Bottle.Get(second>0?second:40); cups[2]=Bottle.Get(40);
            if(card!=Card.None)Check(d.Use(0,0,0,out _),"test drink card "+card);
            Check(d.Drink(0,out _),"first glass");
            if(second>0)Check(d.Drink(1,out _),"second glass");
            ModEntry.RecordDrink(d);
            return d;
        }
        TestDrink(30);TestDrink(40,Card.Smash);TestDrink(40,Card.Kiss);TestDrink(40,demo:true);
        Check(health.drinks==0,"water, smashed, transferred, opponent and demo give no relief");
        TestDrink(10,Card.Bless);
        Check(health.daysSinceAlcoholConsumption==-1,"blessed mild bottle retains base relief");
        TestDrink(20,Card.Pair,40);TestDrink(20);
        Check(health.drinks==2 && health.daysSinceAlcoholConsumption==-6,"strongest cover persists");
        var d=new Duel(new RouteRandom(),20,new Progression("normal"),0,6);
        var rack=(Bottle[])typeof(Duel).GetField("rack",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
        Array.Fill(rack,Bottle.Get(90));
        var state=new BarDuel(d);
        var board=new BarBoard();
        foreach(string locale in new[]{"zh-CN","zh-Hant","en"})
        {
            Locale.current=locale;
            board.Draw(state,0,null,BarMove.BottleInfo,1);
            Check(board.Parts.Any(x=>x.Text==d.GiftPreview(1) && x.Text.Contains(Tricks.Name(Card.Bless))) &&
                board.Hover(960,521)==(BarMove.BottleInfo,1) && !state.Choose(BarMove.BottleInfo,1,0,out _),"preview only");
        }
        Locale.current="zh-CN";
        Check(d.Lock(out _) && d.GiftPreview(1)=="" && d.Drink(0,out _) && d.Draws[1]==Card.Bless,
            "end preview and grant gift");
        Console.WriteLine("PASS 3-language bottle preview and no hidden info, sip/1/5/9, strongest pair, F9 demo, water, smash and transfer.");
    }
}
