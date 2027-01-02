using System;
using System.Linq;
using System.Reflection;
using SaturdayTrick;
using UnityEngine;
using UnityEngine.Localization;

static partial class Program
{
    // Exercise the real bar, settlement and night callbacks against the game doubles.
    // Only the final-round inputs are staged, never the outcome or the night counters.
    static Duel OpenBar(int day,bool sip=false)
    {
        var bar=ModHelper.bar;
        var map=MapUIManager.Instance;
        StoreStation.day=day;
        Check(bar.available() && !map.IsOutside && !map.IsInTransit,"bar accessible");
        Store.lastAfterhourOutingDay=day;
        map.Current=bar;
        bar.enter();
        bar.panelObject.SetActive(true);
        var actions=sip
            ?new[]{BarAction.Talk,BarAction.Arrive,BarAction.Sip,BarAction.Continue,BarAction.Talk,BarAction.Challenge}
            :new[]{BarAction.Talk,BarAction.Arrive,BarAction.Challenge};
        foreach (var action in actions)
        {
            Time.frameCount++;
            Check(HellBar.Act(action),"open duel "+action);
        }
        return HellBar.Visit.Match;
    }

    static bool PlayBar(BarMove action,int slot=-1)
    {
        Time.frameCount++;
        return HellBar.Play(action,slot);
    }

    static void FinishBarReturn()
    {
        var map=MapUIManager.Instance;
        Check(map.IsInTransit && map.Current==ModHelper.bar,"depart via original location");
        ModHelper.bar.leave();
        map.Current=null;
        map.IsInTransit=false;
        Check(!NightRoom.Active && HellBar.Visit==null && !ModHelper.bar.available() &&
            !ModHelper.room.available() && Store.lastAfterhourOutingDay==StoreStation.day,
            "no refund, extra outing or dangling panel");
    }

    static void PrepareTriple(Duel d,int excess,bool tie=false)
    {
        void Set(string key,object value)=>typeof(Duel).GetProperty(key).SetValue(d,value);
        Set("Active",Proposal.List.Single(p=>p.Kind==Trick.Triple));
        Set("Guest",d.GuestLimit+excess-15);
        Set("Player",tie?d.PlayerLimit-15:0);
        Set("Points",45);
        Set("Matches",3);
        Set("Specials",0);
        var rack=(Bottle[])typeof(Duel).GetField("rack",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
        Array.Fill(rack,Bottle.Get(20));
    }

    static Duel FinalBarRound(int day,int excess,bool tie=false)
    {
        var d=OpenBar(day);
        PrepareTriple(d,excess,tie);
        int initial=Store.playerCash, wins=SoulStore.Wins;
        Check(!PlayBar(BarMove.Follow) && PlayBar(BarMove.Pour) && Store.playerCash==initial+90 &&
            !PlayBar(BarMove.Pour) && Store.playerCash==initial+90, "pay challenge exactly once before picking");
        Check(PlayBar(BarMove.Pick,1), "stage final drink");
        int bonus=3*(2*(d.Player+d.GuestLimit+excess)+(!tie && excess>=10?5*excess:0));
        Check(d.Guest==d.GuestLimit+excess && d.Phase==(tie?Stage.Tie:Stage.Win) &&
              d.Reward==90 && d.LastBonus==bonus && Store.playerCash==initial+90+bonus &&
              SoulStore.Wins==wins+(tie?0:1),"final drink pays once, tie pays base only");
        Check(!HellBar.Play(BarMove.Follow) && !PlayBar(BarMove.Pick,2) && Store.playerCash==initial+90+bonus,
            "no click-through to room or double credit");
        return d;
    }

    // Two strong bottles, middle mild, first legal proposal (Triple at tier 5).
    sealed class RouteRandom : System.Random
    {
        public override int Next(int limit) => limit==100 ? 45 : limit==3 || limit==2 ? 1 : 0;
    }

    // Reproducible run from a level-12 save. Pick the middle glass blindly and
    // accept every proposal. Never modify cards, drinks or totals during play.
    static Duel FullBarRun(ModEntry entry,int day)
    {
        var random=typeof(ModEntry).GetField("random",BindingFlags.NonPublic|BindingFlags.Instance);
        object previous=random.GetValue(entry);
        ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(12));
        SoulStore.Write("rank8",1);
        SoulStore.Write("rank9",1);
        SoulStore.Write("rank"+Souls.Curse,3);
        Store.playerCash=240;
        Duel d;
        try
        {
            random.SetValue(entry,new RouteRandom());
            d=OpenBar(day,sip:true);
        }
        finally { random.SetValue(entry,previous); }
        Check(d.Guest==1 && d.Player==1 && d.Level==12 && d.Story==3 && d.GuestLimit==66 &&
              d.PlayerLimit==66,"real opening drink and save bonuses");
        Console.WriteLine("BEGIN normal, fixed bottle and proposal sequence, six prior wins, level 12, soul ranks 7/8/9=1, curse=3, sip, middle cup, accept all.");
        while(d.Phase==Stage.Bottles && d.Round<=18)
        {
            Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1),"complete round");
            Check(Store.playerCash==240+d.Net,"all credit deltas reach player");
            Console.WriteLine($"  Round {d.Round,2} {d.Current,-9} Femme {d.Guest,2}/{d.GuestLimit} player {d.Player,2}/{d.PlayerLimit} credits {Store.playerCash} -> {d.Phase}");
            if(d.Phase!=Stage.Reveal) break;
            if(d.Excess>0){
                Check(PlayBar(BarMove.Hand),"full hand");
                while(d.Excess>0) Check(PlayBar(BarMove.Discard,0),"discard oldest");
            }
            Check(PlayBar(BarMove.Next),"advance round");
            if(d.Phase==Stage.Rule)Check(PlayBar(BarMove.Agree),"accept rule");
        }
        Check(d.Round==7 && d.Guest==76 && d.Player==16 && d.LastXP==15 && d.BackRoom && SoulStore.Wins==7 &&
              Store.playerCash==1226 && d.WinBonus==552 && d.OverkillBonus==150 && d.Reward==49,"full match to exact +10 invitation");
        Console.WriteLine("PASS 7 rounds, +10 Overkill, 240 -> 1226 credits, +15 XP, one victory.");
        return d;
    }

    static void TestBarStory(ModEntry entry)
    {
        var oldStore=Store;
        var oldFiles=ModHelper.files;
        var oldBag=EmporiumEntry.Instance;
        var map=MapUIManager.Instance;
        int day=StoreStation.day, returns=map.returns, paid=ModHelper.paid, earned=ModHelper.earned;
        var bar=ModHelper.bar;
        void Fresh(int wins)
        {
            PlayerStore.Instance=new PlayerStore();
            EmporiumEntry.Instance=new EmporiumEntry();
            ModHelper.files=new();
            ModHelper.SetModDataInt(ModEntry.Id,"duel.guestStep",wins);
            SoulStore.Write("rank7",1);
        }
        try
        {
            Locale.current="zh-CN";
            Fresh(0);
            CheckVisitProperties(Fresh);
            TestBalanceRoutes(Fresh);
            Fresh(0);
            Check(ModHelper.cards.Count==0,"F9 card list hidden at shop");
            var debug=OpenBar(1);
            var menu=CustomUIManager.Instance;
            CustomUIManager.Instance=new CustomUIManager{debug=true};
            Check(ModHelper.cards.Count==12 && !HellBar.Ready() && !PlayBar(BarMove.Pour),"F9 owns input");
            var old=ModHelper.cards["酒诡 / 天堂地狱"];
            int begin=debug.Hand.Count;
            foreach(Card card in Enum.GetValues<Card>())
            {
                if(card==Card.None) continue;
                ModHelper.cards["酒诡 / "+Tricks.Name(card)]();
                Check(debug.Hand.Last()==card,"exact debug card "+card);
            }
            Check(debug.Hand.Count==begin+12 && debug.Draws.Count==0 && debug.Power(Card.Heaven)==1 &&
                debug.Powers.Unlocked(Card.Heaven)==0 && SoulStore.Load().Rank[0]==0,"F9 only affects this duel");
            CustomUIManager.Instance=menu;
            int balance=Store.playerCash, extra=debug.Excess;
            Check(extra>0 && HellBar.Visit.Table.Cards && !PlayBar(BarMove.Close) && !PlayBar(BarMove.Pour),"cannot bypass overflow");
            while(debug.Excess>0) Check(PlayBar(BarMove.Discard,HellBar.Visit.Table.Start),"debug overflow discard");
            Check(debug.Hand.Count==debug.HandLimit && Store.playerCash==balance+20*extra &&
                !PlayBar(BarMove.Discard,0) && PlayBar(BarMove.Return),"pay each discarded card once");
            FinishBarReturn();
            Check(ModHelper.cards.Count==0 && ModHelper.demo!=null && ModHelper.tapes.Count==3,"debug menu restored");
            Fresh(0);
            var d=OpenBar(1);
            int opening=d.Hand.Count;
            old();
            Check(d.Hand.Count==opening && d.Power(Card.Heaven)==0,"stale button cannot affect next visit");
            Console.WriteLine("PASS F9 bar: 12 cards, input priority, paging, overflow, temporary unlock, stale callback.");
            typeof(Duel).GetProperty("Guest").SetValue(d,d.GuestLimit-1);
            Check(PlayBar(BarMove.Pour),"deal first cups");
            typeof(Duel).GetProperty("Player").SetValue(d,2);
            Locale.current="en";
            Check(ModHelper.cards.Count==12,"F9 survives language change");
            ModHelper.cards["Shot Trick / "+Tricks.Name(Card.Heaven)]();
            Locale.current="zh-Hant";
            ModHelper.cards["酒詭 / "+Tricks.Name(Card.Inspect)]();
            Locale.current="zh-CN";
            Check(d.Hand.Count==2 && d.Excess==0 && !HellBar.Visit.Table.Cards &&
                d.Usable(0,Store.playerCash) && d.Power(Card.Heaven)==1 &&
                PlayBar(BarMove.Card,1),"debug cards usable at limit without forced discard");
            ModHelper.cards["酒诡 / "+Tricks.Name(Card.Kiss)]();
            Check(d.Hand.Count==2 && PlayBar(BarMove.Pick,0) && d.Visible(0),"no injection during target choice");
            Check(PlayBar(BarMove.Pick,0) && d.Phase==Stage.Win,"bar first win");
            int finalCards=d.Hand.Count;
            ModHelper.cards["酒诡 / "+Tricks.Name(Card.Kiss)]();
            Check(finalCards==d.Hand.Count && d.Candles==0,"no injection or free candle on first win");
            Check(!PlayBar(BarMove.Return),"finish first defeat lines before leaving");
            for(int i=0;i<8;i++)
            {
                Check(HellBar.Visit.Table.Speech()==FemmeStory.FirstLoss[i],"first defeat "+i);
                if(i<7)Check(PlayBar(BarMove.Continue) && !HellBar.Play(BarMove.Continue),"one line per click");
            }
            Check(PlayBar(BarMove.Return) && !PlayBar(BarMove.Follow),"first bar farewell");
            FinishBarReturn();
            Check(EmporiumEntry.Instance.items.Single().track.EndsWith("shotl") && SoulStore.Wins==1,
                "first victory from either venue gives the damaged tape");
            Queue(6);Arrive();ReadHelp();
            var sat=DuelNow;
            Check(sat.XP==d.XP && sat.GuestLimit==12 && sat.Player==0 && sat.Guest==0,"bar to Saturday progress");
            typeof(Duel).GetProperty("Guest").SetValue(sat,sat.GuestLimit-1);
            Choose(0);Choose(1,true);
            Check(sat.Phase==Stage.Win && SoulStore.Wins==2 && sat.Candles==0,"Saturday win after bar");
            SayBye();
            Queue(6);Check(Store.storeClientManager.clientStack.Count==0,"no Saturday rematch");
            ModHook.OnShutterClosedEarly();
            d=OpenBar(6);
            Check(d.Candles==0 && d.XP==sat.XP && d.GuestLimit==18 && d.Player==0 && d.Guest==0,"Saturday to bar progress");
            typeof(Duel).GetProperty("Guest").SetValue(d,d.GuestLimit-1);
            Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,2) && SoulStore.Wins==3 && !d.BackRoom,
                "second win same Saturday is credited");
            Check(!ModEntry.Settle(d,bar:true) && SoulStore.Wins==3 && EmporiumEntry.Instance.items.Count==1 &&
                  SoulStore.Read("awardDay")==6 && SoulStore.Read("barAwardDay")==6 &&
                  Store.data[ModEntry.Id+"visit.day"]==6,"two receipts, one tape, no duplicate settlement");
            Check(PlayBar(BarMove.Return),"return after 2nd win");
            FinishBarReturn();
            int xp=d.XP;
            // Simulate persistence of the save-scoped mod dictionary across a reload.
            PlayerStore.Instance=new PlayerStore{data=new(Store.data), lastAfterhourOutingDay=6};
            ModHook.OnGameLoadedInit();ModHook.OnGameLoadedLate();
            Check(!bar.available() && Store.data[ModEntry.Id+"duel.xp.normal"]==xp && SoulStore.Wins==3,
                "same-day reload honors outing and XP");
            int count=0;
            while(Enumerable.Range(0,3).Any(i=>SoulStore.Slot(i)>=0))
            {
                int slot=Enumerable.Range(0,3).First(i=>SoulStore.Slot(i)>=0);
                int id=SoulStore.Slot(slot);
                Check(++count<=9 && SoulStore.Load().Available(id,3,7) && SoulStore.Decline(slot,id),
                    "every saved offer is available once");
            }
            Check(count==9,"three batches preserved across reload");
            Console.WriteLine("PASS first bar win -> Saturday -> same night bar: 3 wins, 9 unclaimed souls after reload, one damaged tape, shared XP, 8 first-defeat lines.");

            Fresh(0);
            Check(SoulStore.Award(d,new Roller(0),6) && SoulStore.Award(d,new Roller(0),6,bar:true) &&
                !SoulStore.Award(d,new Roller(0),6,bar:true),"independent reward rolls");
            Check(SoulStore.Collect() && SoulStore.Collect() && !SoulStore.Collect() && Store.playerCash==150,
                "two rabbits, 50 credits each");
            Fresh(5);
            d=FinalBarRound(10,11);
            Check(!d.BackRoom && !PlayBar(BarMove.Follow) && PlayBar(BarMove.Return),"story level two not eligible");
            FinishBarReturn();
            Fresh(6);
            d=FinalBarRound(11,9);
            Check(!d.BackRoom && !PlayBar(BarMove.Follow) && PlayBar(BarMove.Return),"one below threshold");
            FinishBarReturn();
            d=FinalBarRound(12,10);
            Check(d.BackRoom && PlayBar(BarMove.Return),"choose shop at threshold");
            FinishBarReturn();
            Check(d.Candles==0 && SoulStore.CompletedNights==0 && SoulStore.Read("memoDay",-1)==-1 && SoulStore.Wins==8,
                "decline retains reward, no film or note");
            Fresh(6);
            SoulStore.Write("rank7",0);
            ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(3));
            d=OpenBar(13);
            PrepareTriple(d,-1,true);
            Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Phase==Stage.Perdition &&
                d.Guest<d.GuestLimit && d.Candles==0 && SoulStore.Read("candlesSpent")==1,"single loss spends one candle without souls");
            Store.playerCash=0;
            Check(PlayBar(BarMove.Escape) && !PlayBar(BarMove.Escape) && ModHelper.ends==0 &&
                SoulStore.Load().Rank[Souls.Curse]==0,"free exit, no mirror, no double return");
            FinishBarReturn();
            Fresh(8);
            SoulStore.Write("rank8",1);
            ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(6));
            d=OpenBar(14);
            PrepareTriple(d,-1,true);
            Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Loss==LossState.Restroom &&
                  d.Candles==1 && !PlayBar(BarMove.Help) && !PlayBar(BarMove.Stay),"rescued, no fatal fallback");
            var wcBoard=new BarBoard();
            bool Shows(BarMove move)=>wcBoard.Parts.Any(p=>p.Action==move);
            var t=HellBar.Visit.Table;
            wcBoard.Draw(t,0);
            Check(Shows(BarMove.InspectMirror) && Shows(BarMove.Escape) && !Shows(BarMove.Bargain) &&
                wcBoard.Hover(570,588).move==BarMove.InspectMirror && wcBoard.Hover(1350,670).move==BarMove.Escape,
                "optional mirror and clickable door");
            wcBoard.Draw(t,0,null,BarMove.Escape);
            Check(wcBoard.Parts.Count(p=>p.Art=="pink")==1,"one pink exit");
            Store.playerCash=9;
            Check(PlayBar(BarMove.InspectMirror) && !PlayBar(BarMove.Bargain) && !PlayBar(BarMove.Escape),
                  "insufficient funds and no stale exit");
            wcBoard.Draw(t,9);
            Check(Shows(BarMove.LeaveMirror) && !Shows(BarMove.Bargain) && PlayBar(BarMove.LeaveMirror),"decline");
            Store.playerCash=10;
            int cash=Store.playerCash;
            Check(!d.BackRoom && !PlayBar(BarMove.Follow) && !PlayBar(BarMove.Bargain) &&
                  PlayBar(BarMove.InspectMirror) && PlayBar(BarMove.LeaveMirror) && Store.playerCash==cash &&
                  PlayBar(BarMove.InspectMirror) && PlayBar(BarMove.Bargain) && !PlayBar(BarMove.Bargain) &&
                  d.Loss==LossState.Tainted && !PlayBar(BarMove.InspectMirror) && PlayBar(BarMove.Escape)
                && Store.playerCash==cash-10 && SoulStore.Load().Rank[Souls.Curse]==1 && SoulStore.Wins==8,
                "optional mirror paid once");
            FinishBarReturn();
            Console.WriteLine("PASS level 2 +11, level 3 +9, +10 decline, simultaneous KO, mirror, two independent 50-credit rabbits.");

            Fresh(6);
            ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(2));
            SoulStore.Write("candles",3);
            d=OpenBar(14);
            PrepareTriple(d,-1,true);
            Check(d.Level==2 && d.Story==3 && d.Candles==0,"level 2 in a story-level-3 bar cannot use stale candles");
            Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Loss==LossState.NoCandle &&
                !PlayBar(BarMove.Escape) && !PlayBar(BarMove.InspectMirror) && !PlayBar(BarMove.Bargain) &&
                PlayBar(BarMove.Stay) && ModHelper.triggered==ModEntry.Ending,"zero candles, souls cannot buy escape");
            map.Current=null;
            ModHelper.ends=0;
            ModHook.OnGameLoadedInit();
            Console.WriteLine("PASS restroom: no soul, no credits, no candles, mirror decline, one payment, door hit and hover.");
            foreach(var move in new[]{BarMove.Stay,BarMove.Ice})
            {
                Fresh(6);
                bool ice=move==BarMove.Ice;
                if(ice)SoulStore.Write("rank"+Souls.Curse,3);
                else SoulStore.Write("rank7",0);
                ModHelper.SetModDataInt(ModEntry.Id,"duel.xp.normal",new Progression("normal").Threshold(3));
                d=FinalBarRound(14,10,true);
                Check(!SoulStore.Waiting && EmporiumEntry.Instance.items.Count==0 && !PlayBar(BarMove.Return),
                    "no win rewards or escape on a tie");
                Check(!PlayBar(BarMove.InspectMirror) && !PlayBar(BarMove.Bargain) && !PlayBar(BarMove.Escape) &&
                    d.Candles==1,"tie or curse cap cannot spend a candle");
                int credited=Store.playerCash;
                Check(!PlayBar(move) && PlayBar(BarMove.Next) && d.Rematches==1 && d.Phase==Stage.Bottles &&
                    d.Player==0 && d.Guest==0 && d.Active==null && d.Candles==1 && !PlayBar(BarMove.Return) &&
                    Store.playerCash==credited && Store.lastAfterhourOutingDay==14,"same outing tie rematch, even at curse III");
                if(!ice){d.CandlesSpent=1; SoulStore.Write("candlesSpent",1);}
                PrepareTriple(d,-1,true);
                Check(PlayBar(BarMove.Pour) && PlayBar(BarMove.Pick,1) && d.Phase==Stage.Perdition &&
                    d.Loss==(ice?LossState.Frozen:LossState.NoCandle),"solo defeat after rematch");
                Check(ice?!PlayBar(BarMove.Bargain):!PlayBar(BarMove.Ice),"loss choices honor curse rank");
                ModHelper.declineEnding=true;
                Check(!PlayBar(move) && HellBar.Visit!=null && ModHelper.ends==0,"declined ending can be retried");
                ModHelper.declineEnding=false;
                Check(PlayBar(move) && ModHelper.triggered==(ice?ModEntry.Ice:ModEntry.Ending) &&
                      ModHelper.ends==1 && HellBar.Visit==null && !map.IsInTransit,"native bar loss ending");
                map.Current=null;
                ModHelper.ends=0;
                ModHook.OnGameLoadedInit();
            }
            Fresh(6);
            FinalBarRound(15,10);
            Check(PlayBar(BarMove.Follow),"enter from bar before early exit");
            Frame();NightRoom.Skip();
            map.ReturnNow();FinishBarReturn();
            Check(NightScreen.View.closed && SoulStore.CompletedNights==0 && SoulStore.Read("memoDay",-1)==-1 &&
                  SoulStore.Wins==7,"interrupted film keeps victory without night progress");
            Console.WriteLine("PASS both loss endings, rejected ending retry, early exit without night completion.");

            Fresh(6);
            for(int night=1;night<=3;night++)
            {
                int today=20+night;
                int trips=map.returns;
                d=night==1?FullBarRun(entry,today):FinalBarRound(today,11);
                Check(d.BackRoom && !ModHelper.room.available(),"offer on board only");
                var board=new BarBoard();
                foreach(string lang in new[]{"zh-CN","zh-Hant","en"})
                {
                    Locale.current=lang;
                    board.Draw(HellBar.Visit.Table,Store.playerCash);
                    Check(board.Parts.Count(p=>p.Action==BarMove.Follow)==1 &&
                          board.Parts.Count(p=>p.Action==BarMove.Return)==1 &&
                          board.Parts.Any(p=>p.Text==Loc.T("跟梵去房间")),"both localized choices");
                }
                Locale.current="zh-CN";
                KeyBindHelper.back=true;
                Check(!PlayBar(BarMove.Follow),"ESC prevents entry");
                KeyBindHelper.back=false;
                Check(PlayBar(BarMove.Follow) && !HellBar.Play(BarMove.Follow) && !PlayBar(BarMove.Return) &&
                      !bar.panelObject.activeSelf && map.Current==bar && Store.lastAfterhourOutingDay==today &&
                      !bar.available() && !ModHelper.room.available(),"one outing, no map travel, no input under film");
                var screen=NightScreen.View;
                Frame(space:true);
                Check(!screen.test && screen.cut.Line.Contains("房间") && !screen.closed,"no skip on entry");
                if(night==2){Frame();NightRoom.Skip();}
                else for(int i=0;i<(night==1?6:5);i++)
                {
                    if(i%2==0)ClickNext();else Frame(space:true);
                    NightRoom.Advance();
                }
                Check(screen.cut.Shot==(night==1?NightShot.Soul:NightShot.Dark) && SoulStore.CompletedNights==night-1 &&
                      ModHelper.ends==0 && map.returns==trips,"no early award or ending");
                if(night==3)
                {
                    ModHelper.declineEnding=true;Frame(space:true);ModHelper.declineEnding=false;
                    Check(NightRoom.Active && SoulStore.CompletedNights==2 && !screen.closed,"rejected ending is retryable");
                }
                Frame(space:true);
                Check(SoulStore.CompletedNights==night && SoulStore.Load().Night==21,"count completion once");
                if(night<3)
                {
                    Check(EmporiumEntry.Instance.front.Count==0,"no early pristine cassette");
                    ReturnAndRead(bar,night==2);
                    Check(map.returns==trips+1 && HellBar.Visit==null && Store.lastAfterhourOutingDay==today &&
                          SoulStore.Load().Available(Souls.Lust,SoulStore.Wins,today+1),"return, sleep and read note");
                    ModHook.OnShutterOpenedLate();ModHook.OnShutterOpenedLate();
                    Check(EmporiumEntry.Instance.front.Count==night-1 && (night==1 ||
                          EmporiumEntry.Instance.front[0].track.EndsWith("shot")),"one pristine cassette on second morning");
                }
                else
                {
                    Check(ModHelper.ends==1 && ModHelper.triggered==ModEntry.Intoxicated &&
                          CounterView.lastEnding.name=="pgst_intoxicated" && screen.closed && HellBar.Visit==null &&
                          SoulStore.Read("memoDay")==-1 && map.returns==trips,"third completion -> ending only");
                }
                Console.WriteLine($"PASS bar night {night}: guest {d.Guest}/{d.GuestLimit}, day {today}, completed {SoulStore.CompletedNights}, returns {map.returns-trips}, pristine tapes {EmporiumEntry.Instance.front.Count}, endings {ModHelper.ends}.");
            }
        }
        finally
        {
            ModHelper.declineEnding=false;
            ModHelper.ends=0;
            KeyBindHelper.back=false;
            ModHook.OnGameLoadedInit();
            map.Current=null;
            map.IsInTransit=false;
            map.returns=returns;
            StoreStation.day=day;
            PlayerStore.Instance=oldStore;
            ModHelper.files=oldFiles;
            EmporiumEntry.Instance=oldBag;
            ModHelper.paid=paid;
            ModHelper.earned=earned;
            Locale.current="zh-CN";
        }
    }
}
