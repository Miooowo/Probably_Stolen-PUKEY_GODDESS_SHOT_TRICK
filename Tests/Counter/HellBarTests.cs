using System;
using System.Linq;
using SaturdayTrick;
using UnityEngine;
using UnityEngine.Localization;

namespace SaturdayTrick
{
    sealed class HellBarView
    {
        internal GameObject Panel = new GameObject("Bar");
        internal static HellBarView Create(Sprite room, Sprite femme) => new HellBarView();
        internal void Close() => Panel.SetActive(false);
    }
}

static partial class Program
{
    static void CheckBarDialogue(int day)
    {
        bool Act(BarAction input)
        {
            Time.frameCount++;
            return HellBar.Act(input);
        }
        var visit = HellBar.Visit;
        var match = visit.Match;
        int cash = Store.playerCash, xp = match.XP, rack = match.RackKey, wins = SoulStore.Wins;
        Check(visit.Page == BarPage.Entrance && match.Guest == 0 && match.Player == 0, "fresh bar");
        Check(!Act(BarAction.Sip) && !Act(BarAction.Challenge), "no actions through background");
        Check(Act(BarAction.Talk) && !Act(BarAction.Sip) && Act(BarAction.Arrive), "approach before talking");
        Check(!HellBar.Act(BarAction.Challenge), "arrival press cannot start a duel");
        Check(visit.CanSip && visit.Line.Contains("亲爱的") && visit.Round.Contains("剧情等级") && visit.Round.Contains("轮 1"), "opening choices");
        Check(Act(BarAction.Back) && Act(BarAction.Talk) && visit.CanSip, "reopen without a drink");
        KeyBindHelper.back = true;
        Check(!Act(BarAction.Sip) && !Act(BarAction.Challenge) && match.Player == 0, "menu blocks choices");
        KeyBindHelper.back = false;
        bool sip = day % 2 == 1;
        if (sip)
        {
            Check(Act(BarAction.Sip) && !HellBar.Act(BarAction.Continue), "sip cannot click through");
            Check(visit.Page == BarPage.Toast && !Act(BarAction.Sip) && !Act(BarAction.Challenge), "one toast");
            Check(match.Player == 1 && match.Guest == 1 && match.PendingXP == 0 && match.Net == 0 &&
                  match.Progress == 0 && match.Round == 1, "flat +1/+1, no trick, XP or cash");
            Locale.current = "zh-Hant";
            Check(visit.Line.Contains("一點點") && visit.Values.Contains("1/"), "traditional toast");
            Locale.current = "en";
            Check(visit.Line.Contains("sip") && visit.Values.Contains("You") && visit.Round.Contains("Story Lv.") && visit.Round.Contains("Round 1"),
                "English toast updates in place");
            Locale.current = "zh-CN";
            Check(Act(BarAction.Continue) && visit.Page == BarPage.Counter && !Act(BarAction.Challenge),
                "must talk again before challenging");
            Check(Act(BarAction.Talk) && !visit.CanSip && !Act(BarAction.Sip), "single aperitif");
            Check(Act(BarAction.Back) && Act(BarAction.Back) && Act(BarAction.Talk) && Act(BarAction.Arrive)
                  && !visit.CanSip, "camera reset does not reset drink");
        }
        Check(Act(BarAction.Challenge) && visit.Page == BarPage.Duel, "handoff to first rack");
        Check(visit.Table.Match == match && !HellBar.Play(BarMove.Pour), "same click must not pour");
        Check(!Act(BarAction.Challenge) && !Act(BarAction.Sip), "only one handoff");
        int value = sip ? 1 : 0;
        Check(match == HellBar.Visit.Match && match.RackKey == rack && match.Phase == Stage.Bottles &&
              match.Player == value && match.Guest == value && match.XP == xp && match.Changes == 0 &&
              !match.Practice, "carry opening totals into the same official duel");
        Check(Store.lastAfterhourOutingDay == day && Store.playerCash == cash && SoulStore.Wins == wins &&
              ModHelper.GetModDataInt(ModEntry.Id, "visit.day", -1) == -1, "no early award or weekly visit");
        Time.frameCount++;
        TestCanvasHover(visit.Table,day);
        Check(match.Changes==1 && !HellBar.Play(BarMove.Swap) && Store.playerCash == cash &&
              match.Player == value && match.Guest == value, "free swap retains drink, double click blocked");
        if (day <= 2) Console.WriteLine($"PASS day {day}: sip={sip}, guest={match.Guest}/{match.GuestLimit}, player={match.Player}/{match.PlayerLimit}, round={match.Round}, delta={match.Net}");
    }

    static void TestBar()
    {
        TestBarBoard();
        TestBarPlayback();
        var bar = ModHelper.bar;
        var map = MapUIManager.Instance;
        int today = StoreStation.day, last = Store.lastAfterhourOutingDay, returns = map.returns;
        Check(bar != null && bar != ModHelper.room && bar.Id != ModHelper.room.Id, "distinct destinations");
        Check(bar.panelTitle() == "地狱酒吧" && !bar.usesAfterhourBag, "bar map card");
        Locale.current = "zh-Hant";
        Check(bar.panelTitle() == "地獄酒吧", "traditional bar");
        Locale.current = "en";
        Check(bar.panelTitle() == "Hell Bar", "English bar");
        Locale.current = "zh-CN";
        var missing = new LoadedMod();
        missing.Sprites.Remove("pgst_bar_femme");
        HellBar.Load(missing);
        Check(!bar.available(), "cannot spend outing on missing stage");
        missing = new LoadedMod();
        missing.Sprites.Remove("pgst_duel_ui");
        HellBar.Load(missing);
        Check(!bar.available(), "cannot spend outing on missing duel controls");
        HellBar.Load(new LoadedMod());
        Store.lastAfterhourOutingDay = -1;
        for (int d = 1; d <= 21; d++)
        {
            StoreStation.day = d;
            Check(bar.discovered() && bar.available(), "bar available every night");
            Store.lastAfterhourOutingDay = d; // base game writes this first, even for another destination
            Check(bar.available(), "let the transit system decide if a walk is allowed");
            map.Current = bar;
            bar.enter();
            if(d==1)
            {
                var opening=HellBar.Visit.Match;
                int count=opening.Hand.Count;
                ModHelper.cards["酒诡 / 查验"]();
                Check(opening.Hand.Count==count+1 && opening.Hand.Last()==Card.Inspect,"F9 on arrival");
            }
            var screen = bar.panelObject;
            bar.enter();
            Check(screen != null && bar.panelObject == screen && HellBar.Ready(), "single stage after arrival");
            screen.SetActive(true);
            KeyBindHelper.back = true;
            HellBar.Return();
            Check(!map.IsInTransit && !HellBar.Ready(), "ESC has priority");
            KeyBindHelper.back = false;
            StoreUIManager.Instance.blackscreen.gameObject.SetActive(true);
            HellBar.Return();
            Check(!map.IsInTransit, "no input in transit");
            StoreUIManager.Instance.blackscreen.gameObject.SetActive(false);
            CheckBarDialogue(d);
            HellBar.Return();
            HellBar.Return();
            Check(map.returns == returns + d && map.IsInTransit, "one return");
            bar.leave();
            map.Current = null;
            map.IsInTransit = false;
            Check(!screen.activeSelf && bar.panelObject == null && HellBar.Visit == null && !bar.available() &&
                Store.lastAfterhourOutingDay == d, "leave without refreshing outing");
        }
        for (int i = 0; i <= 100; i++)
        {
            var (zoom,x,y) = HellBarLayout.Camera(i / 100f);
            Check(Math.Abs(x) <= (zoom-1)*HellBarLayout.Width/2 &&
                  Math.Abs(y) <= (zoom-1)*HellBarLayout.Height/2, "no uncovered camera margins");
        }
        TestBarPayments();
        StoreStation.day = today;
        Store.lastAfterhourOutingDay = last;
        map.returns = returns;
        Console.WriteLine("PASS Hell Bar: 21 nights, native outing order, ESC, return, 3 locales, 101 camera positions.");
    }

    static void TestBarPayments()
    {
        var savedStore=Store;
        int paid=ModHelper.paid, earned=ModHelper.earned;
        var bar=ModHelper.bar;
        var map=MapUIManager.Instance;
        try
        {
            PlayerStore.Instance=new PlayerStore{lastAfterhourOutingDay=22};
            StoreStation.day=22;
            SoulStore.Write("rank"+Souls.Miser,1);
            map.Current=bar;
            bar.enter();
            CheckBarDialogue(22);
            var d=HellBar.Visit.Match;
            int cash=Store.playerCash;
            Time.frameCount++;
            KeyBindHelper.back=true;
            Check(!HellBar.Play(BarMove.Swap) && Store.playerCash==cash, "no swap behind menu");
            KeyBindHelper.back=false;
            Check(HellBar.Play(BarMove.Swap) && !HellBar.Play(BarMove.Swap) && Store.playerCash==cash-20 &&
                  ModHelper.paid==paid+20 && d.Net==-20, "paid swap debited once");
            Time.frameCount++;
            Check(SoulStore.Load().Income==2 && HellBar.Play(BarMove.Pour) && !HellBar.Play(BarMove.Pick,0) &&
                  SoulStore.Load().Income==1 && d.Powers.Income==2, "commit once on pour, retain bonus");
            Time.frameCount++;
            HellBar.Return();
            Check(!map.IsInTransit && !HellBar.Play(BarMove.Return), "cannot leave a committed round");
            int reward=d.Reward;
            Check(Store.playerCash==cash-20+reward && ModHelper.earned==earned+reward,"pay confirmed rack before pick");
            var playback=new BarPlayback(HellBar.Visit.Table,HellBar.Play);
            Check(playback.Press(BarMove.Pick,1,Store.playerCash) && !HellBar.Play(BarMove.Pick,2) && d.Phase==Stage.Reveal &&
                  Store.playerCash==cash-20+reward && ModHelper.earned==earned+reward, "no second payment at reveal");
            Time.frameCount++;
            Check(!HellBar.Play(BarMove.Pick,2) && !playback.Press(BarMove.Next,-1,Store.playerCash),"only playback can advance");
            playback.Accelerate();
            for(int i=0;i<20 && d.Round==1;i++){
                Time.frameCount++;
                playback.Tick(.05f,Store.playerCash);
            }
            Check(d.Round==2 && d.Phase==Stage.Bottles && Store.playerCash==cash+d.Net &&
                  ModHelper.earned==earned+reward && !HellBar.Play(BarMove.Pour), "no repeated reward or auto-pour");
            Console.WriteLine($"PASS bar callbacks: {cash} - 20 + {reward} = {Store.playerCash}, round {d.Round}, no duplicate payment.");
        }
        finally
        {
            KeyBindHelper.back=false;
            bar.leave();
            map.Current=null;
            PlayerStore.Instance=savedStore;
            ModHelper.paid=paid;
            ModHelper.earned=earned;
        }
    }

    static void TestBarBoard()
    {
        var board = new BarBoard();
        {
            var rules=new Progression("normal");
            var d=new Duel(new System.Random(5),20,rules,rules.MaxXP,6);
            d.Powers.Rank[Souls.Silver]=d.Powers.Rank[Souls.Gold]=1;
            var hand=(CardHand)d.Hand;
            while(hand.Count<9) hand.Add(Card.Inspect);
            var t=new BarDuel(d);
            Check(d.HandLimit==9 && t.Choose(BarMove.Hand,-1,50,out _) &&
                  !t.Choose(BarMove.Discard,8,50,out _) && t.Choose(BarMove.Page,-1,50,out _),"page validation");
            board.Draw(t,50);
            Check(t.Start==5 && !board.Parts.Any(p=>p.Action==BarMove.Discard) &&
                !t.Choose(BarMove.Discard,8,50,out int delta) && delta==0 && d.Net==0 && hand.Count==9,
                "full hand cannot be discarded");
            Console.WriteLine("PASS 9-card paging, no discard at limit.");
        }
        int rounds=0, proposals=0, pairs=0, coins=0, wins=0, losses=0;
        const int visits=240;
        for (int seed=1;seed<=visits;seed++)
        {
            Locale.current=new[]{"zh-CN","zh-Hant","en"}[seed%3];
            var book = new Souls();
            book.Rank[Souls.Silver]=book.Rank[Souls.Gold]=1;
            book.Rank[Souls.Blessed]=1;
            book.Rank[0]=1;
            var rules=new Progression("normal");
            var d=new Duel(new System.Random(seed),20,rules,rules.Threshold(12),seed%10,book);
            ((CardHand)d.Hand)[0]=Card.Inspect;
            Check(d.Sip(), "aperitif");
            var t=new BarDuel(d);
            int cash=1000;
            bool Shows(BarMove move, int slot=-1) => board.Parts.Any(p=>p.Action==move && p.Index==slot);
            void Draw()
            {
                board.Draw(t,cash);
                foreach (var p in board.Parts)
                {
                    if (p.Action==BarMove.None) continue;
                    Check(p.X*2>=p.W && p.X*2+p.W<=3840 && p.Y*2>=p.H && p.Y*2+p.H<=2160,
                        "every hit box must fit on stage");
                }
            }
            void Click(BarMove move,int slot=-1)
            {
                int revision=t.Revision;
                Check(Shows(move,slot), "missing click target "+move);
                Check(t.Choose(move,slot,cash,out int delta) && t.Revision==revision+1,"rejected "+move);
                cash+=delta;
                Check(cash==1000+d.Net, "one debit or award per action");
                Draw();
            }
            Draw();
            if(seed<=3)
            {
                void CheckFocus(int x,int y,BarMove expected)
                {
                    var (move,slot)=board.Hover(x,y);
                    Check(move==expected,"pointer matches button");
                    board.Draw(t,cash,null,move,slot);
                    Check(board.Parts.Count(p=>p.Art=="pink")== (move==BarMove.None?0:1),"one pink option at most");
                    foreach(var action in new[]{BarMove.Swap,BarMove.Pour})
                    {
                        var hit=board.Parts.Single(p=>p.Action==action);
                        var brush=board.Parts.Single(p=>p.Angle==hit.Angle && (p.Art=="pink" || p.Art=="ash"));
                        Check(action==expected ? brush.Art=="pink" : brush.Art=="ash" && brush.Tint==BarBoard.IdleBrush,
                              "unselected brush stays charcoal");
                    }
                }
                CheckFocus(960,820,BarMove.None);
                CheckFocus(214,820,BarMove.Swap);
                CheckFocus(1740,874,BarMove.Pour);
                CheckFocus(1530,927,BarMove.Pour);
                CheckFocus(1530,813,BarMove.None);
                CheckFocus(960,820,BarMove.None);
                Check(t.Revision==0 && d.Net==0,"hover never charges");
                if(seed==3)Console.WriteLine("PASS hover: idle, swap, pour, slanted edges, leave in 3 locales.");
            }
            Check(Shows(BarMove.Return) && Shows(BarMove.Hand), "view hand before lock-in");
            Click(BarMove.Hand);
            Check(!Shows(BarMove.Card,0) && !Shows(BarMove.Discard,0) && !Shows(BarMove.Pour),"inspect without playing");
            Click(BarMove.Close);
            Click(BarMove.Help);
            Check(!Shows(BarMove.Pour) && !t.Choose(BarMove.Pour,-1,cash,out _), "help is modal");
            Click(BarMove.Close);
            Click(BarMove.Swap);
            int rack=d.RackKey;
            board.Draw(t,19);
            Check(board.Hover(214,820).move==BarMove.None && cash==1000 && !Shows(BarMove.Swap) && !t.Choose(BarMove.Swap,-1,19,out int fee) &&
                  fee==0 && rack==d.RackKey && d.Changes==1,"free first swap, insufficient funds leave rack intact");
            Draw();
            Click(BarMove.Swap);
            Check(cash==980 && d.Guest==1 && d.Player==1,"paid swap carries both drinks");
            while (d.Phase==Stage.Bottles && d.Round<=100)
            {
                rounds++;
                Check(board.Parts.Count(p=>p.Bottle>0)==3 && !Shows(BarMove.Pick,0),"three bottles");
                Click(BarMove.Pour);
                Check(!Shows(BarMove.Return) && !Shows(BarMove.Swap) && board.Parts.All(p=>p.Bottle==0) &&
                      board.Parts.Count(p=>p.Art=="cup")==3 && board.Parts.Count(p=>p.Action==BarMove.Pick)==3,
                      "three hidden glasses and no escape");
                Check(board.Parts.Count(p=>p.Text=="?" && p.Y==437)==3 &&
                      !board.Parts.Any(p=>p.Art!=null && p.Art.Length==1),"no strength leak");
                if (d.Round==1 && d.Rematches==0)
                {
                    Click(BarMove.Hand);
                    Check(!Shows(BarMove.Pick,0) && !t.Choose(BarMove.Pick,0,cash,out _), "covered cups");
                    Click(BarMove.Card,0);
                    Check(!Shows(BarMove.Hand) && !t.Choose(BarMove.Hand,-1,cash,out _),"target mode");
                    Click(BarMove.Close);
                    Check(t.Cards && d.Hand.Count==2 && !d.Visible(0), "undo target without consuming card");
                    Click(BarMove.Card,0);
                    Click(BarMove.Pick,0);
                    Check(d.Visible(0) && !d.Visible(1) && !d.Visible(2) &&
                          board.Parts.Count(p=>p.Text=="?" && p.Y==437)==2, "inspect reveals one");
                }
                for(int i=0;i<d.Hand.Count;i++)
                {
                    if (!d.Usable(i,cash) || (d.Hand[i]!=Card.Pair && d.Hand[i]!=Card.Heaven)) continue;
                    bool coin = d.Hand[i]==Card.Heaven;
                    Click(BarMove.Hand);
                    if(i>=BarDuel.CardsPerPage) Click(BarMove.Page);
                    Click(BarMove.Card,i);
                    if(coin)
                    {
                        Click(BarMove.Pick,1);
                        Check(d.CoinPending && !Shows(BarMove.Pick,1) && !t.Choose(BarMove.Pick,1,cash,out _),
                            "stop coin before selecting cup");
                        d.Heads=seed%2==0;
                        Click(BarMove.Stop);
                        Check(d.VisibleBottle(1).Id==(d.Heads?30:40),"coin result");
                        coins++;
                    }
                    else
                    {
                        int before=cash;
                        Click(BarMove.Pick,0);
                        Check(!Shows(BarMove.Pick,0) && !t.Choose(BarMove.Pick,0,cash,out _) &&
                              cash==before && !Shows(BarMove.Hand), "two distinct cups before payout");
                        pairs++;
                    }
                    break;
                }
                Click(BarMove.Pick,2);
                Check(!t.Choose(BarMove.Pick,2,cash,out _) && d.Visible(0) && d.Visible(1) && d.Visible(2),
                    "reveal exactly once");
                if(d.Phase==Stage.Tie){
                    Check(t.Choose(BarMove.Next,-1,cash,out int rematchDelta) && rematchDelta==0,"free rematch");
                    Draw();
                    continue;
                }
                if(d.Phase!=Stage.Reveal) break;
                if(d.Excess>0){
                    Check(!Shows(BarMove.Next),"cannot bypass discard");
                    Click(BarMove.Hand);
                    while(d.Excess>0){
                        int before=cash;
                        Click(BarMove.Discard,0);
                        Check(cash==before+20,"discard credit");
                    }
                }
                Click(BarMove.Next);
                if(d.Phase==Stage.Rule)
                {
                    proposals++;
                    Check(board.Parts.Any(p=>p.X==204 && p.Y==788 && p.Text==Loc.T("更改")), "short rule change label");
                    if(Shows(BarMove.Rules))
                    {
                        int before=cash,price=d.RulePrice;
                        var old=d.Pending;
                        Click(BarMove.Rules);
                        Check(d.Pending!=old && cash==before-price,"reroll at displayed price");
                    }
                    Click(BarMove.Agree);
                }
                Check(!Shows(BarMove.Return),"committed duel cannot leave between rounds");
            }
            if (d.Phase==Stage.Win && d.NextStep==1)
            {
                for(int line=0;line<FemmeStory.FirstLoss.Length;line++)
                {
                    Check(t.Speech()==Loc.T(FemmeStory.FirstLoss[line]),"bar shares first defeat lines");
                    if (line+1<FemmeStory.FirstLoss.Length) Click(BarMove.Continue);
                }
            }
            Check(Shows(BarMove.Follow)==d.BackRoom,"only a qualifying victory offers the room");
            if (d.Phase==Stage.Win && Shows(BarMove.Return)) wins++;
            else if (d.Phase==Stage.Perdition && Shows(BarMove.Stay) && !Shows(BarMove.Return)) losses++;
            else throw new Exception("Duel did not reach a playable result, seed "+seed);
        }
        Locale.current="zh-CN";
        Check(proposals>0 && pairs>0 && coins>0 && wins>0 && losses>0,
            $"bar branch coverage {proposals} proposals, {pairs} pairs, {coins} coins, {wins} wins, {losses} losses");
        Console.WriteLine($"PASS Hell Bar board: {visits} matches, {rounds} rounds, {proposals} proposals, {pairs} pairs, {coins} coins, {wins} wins, {losses} losses.");
    }
}
