using System;
using System.Linq;
using System.Collections.Generic;
using SaturdayTrick;

static partial class Program
{
    static void TestCupMultipliers()
    {
        foreach(bool water in new[]{true,false})
        {
            var d=new Duel(new RouteRandom(),20,new Progression("normal"),0,6);
            PrepareTriple(d,-1);
            typeof(Duel).GetProperty("Player").SetValue(d,22);
            typeof(Duel).GetProperty("PlayerLimit").SetValue(d,80);
            d.Powers.Rank[4]=2;
            d.Powers.Rank[0]=1;
            var hand=(CardHand)d.Hand;
            hand.Add(Card.Bless);
            hand.Add(Card.Heaven);
            var board=new BarBoard();
            var state=new BarDuel(d);
            bool Choose(BarMove move,int slot=-1) => state.Choose(move,slot,0,out _);
            Check(Choose(BarMove.Pour) && Choose(BarMove.Card,0) && Choose(BarMove.Pick,1) &&
                !d.Visible(1) && d.StrengthAt(1)==45 &&
                d.StrengthAt(0)==0 && !d.StrengthKnown(2),"blessing shows only target strength");
            board.Draw(state,0);
            Check(board.Parts.Any(p=>p.X==960 && p.Text=="5 ×3 ×3 = 45"),"blessed glass formula before choosing");
            Check(board.Parts.Any(p=>p.Text==d.Notice && p.Text.Contains("×3") && p.Text.LastIndexOf("×3")>p.Text.IndexOf("×3")),
                "global and local multipliers labelled separately");
            Check(Choose(BarMove.Card,0) && Choose(BarMove.Pick,0),"coin on left glass");
            d.Heads=water;
            int value=water?-3:9;
            board.Draw(state,0);
            Check(board.Parts.Any(p=>p.Text==d.CoinPreview && !p.Text.Contains("×") && p.Text.EndsWith(water?"−3":"+9")) &&
                Choose(BarMove.Stop) && d.StrengthAt(0)==value && d.StrengthAt(1)==45,"coin clears old multipliers");
            board.Draw(state,0);
            Check(board.Parts.Any(p=>p.X==774 && p.Text==Loc.T("硬币换酒")+(water?" -3":" +9")) &&
                board.Parts.Any(p=>p.X==960 && p.Text=="5 ×3 ×3 = 45") && Choose(BarMove.Pick,0) &&
                d.Player==22+value && d.StrengthAt(1)==45 && d.StrengthAt(2)==15 && d.Guest==65,
                "display agrees with actual gain, adjacent glasses unaffected");
        }
        Console.WriteLine("PASS bar cup math: left -3 or 9, middle 45, right 15, hidden identities.");
    }

    static void TestPassiveHand()
    {
        var d=new Duel(new RouteRandom(),20,new Progression("normal"),0,6);
        var board=new BarBoard();
        var state=new BarDuel(d);
        board.Draw(state,-1);
        Check(board.Parts.Any(p=>p.Action==BarMove.Swap) && state.Choose(BarMove.Swap,-1,-1,out int price) &&
            price==0 && !state.Choose(BarMove.Swap,-1,-1,out _),"free even with negative balance, second swap blocked");
        Check(d.GiveDebugCard(Card.Liver) && d.GiveDebugCard(Card.Drunk) &&
            state.Choose(BarMove.Pour,-1,0,out _),"start with passives");
        foreach(int slot in new[]{0,1})
        {
            board.Draw(state,0,null,BarMove.Preview,slot);
            Check(board.Parts.Any(p=>p.Action==BarMove.Preview && p.Index==slot) &&
                board.Parts.Any(p=>p.Text==d.SlotLabel(slot)) && board.Parts.Any(p=>p.Text==d.SlotEffect(slot)) &&
                board.Parts.Any(p=>p.Text==d.PassiveBadge(slot) && p.Text.Contains("2")) &&
                !state.Choose(BarMove.Card,slot,0,out _),"preview only, badge and timer "+slot);
        }
        Check(state.Choose(BarMove.Pick,0,0,out _) && d.Player==5 && d.Excess==1 &&
            state.Choose(BarMove.Hand,-1,0,out _),"passives cancel and remain for overflow");
        board.Draw(state,0);
        Check(board.Parts.Any(p=>p.Text==d.PassiveBadge(0) && p.Text.Contains("1")) &&
            state.Choose(BarMove.Discard,0,0,out int paid) && paid==20 &&
            !state.Choose(BarMove.Discard,0,0,out _) && ((CardHand)d.Hand).PerCup==1,
            "discard preview, immediate effect removal, no second payout");
    }

    static void TestBarPlayback()
    {
        TestCupMultipliers();
        TestPassiveHand();
        var board=new BarBoard();
        var rules=new Progression("normal");
        int stops=0, paid=0, terminal=0, advances=0;
        for(int seed=0;seed<60;seed++)
        {
            UnityEngine.Localization.Locale.current=new[]{"zh-CN","zh-Hant","en"}[seed%3];
            var d=new Duel(new Random(seed),20,rules,0,seed%9);
            var t=new BarDuel(d);
            int cash=300;
            var film=new BarPlayback(t,(move,i)=>{
                if(!t.Choose(move,i,cash,out int delta)) return false;
                cash+=delta;
                return true;
            });
            void Press(BarMove move,int index=-1)
            {
                board.Draw(t,cash,film);
                Check(board.Parts.Any(p=>p.Action==move && p.Index==index),"missing "+move);
                Check(film.Press(move,index,cash),"play "+move);
                Check(cash==300+d.Net,"all moves accounted");
            }
            void Wait()
            {
                int ticks=0;
                while(film.Busy && ++ticks<350)
                {
                    if(seed%2==0) {film.Accelerate();film.Accelerate();}
                    var before=(cash,d.Net,d.Round,t.Revision,film.Fraction);
                    film.Tick(0,cash);
                    Check(!film.Press(BarMove.Pick,0,cash) && !film.Press(BarMove.Next,-1,cash) &&
                        before==(cash,d.Net,d.Round,t.Revision,film.Fraction),"pause/skip cannot press through");
                    board.Draw(t,cash,film);
                    Check(board.Parts.All(p=>p.Action==BarMove.None),"no targets during playback");
                    if(film.Beat==BarBeat.Shuffle)
                        Check(board.Parts.All(p=>p.Bottle==0 && p.Art?.Length!=1),"hidden shuffle");
                    film.Tick(.065f,cash);
                }
                Check(!film.Busy && cash==300+d.Net,"playback completes without duplicate rewards");
                int revision=t.Revision;
                film.Accelerate();
                film.Tick(10,cash);
                Check(revision==t.Revision,"idle choice waits");
                advances++;
            }
            Check(d.Sip(),"before opening");
            Press(BarMove.Swap);
            Wait();
            var hand=(CardHand)d.Hand;
            hand.Add(Card.Inspect);
            hand.Add(Card.Cool);
            int guard=0;
            while(d.Phase==Stage.Bottles && ++guard<100)
            {
                int round=d.Round, matches=d.Rematches;
                int beforePour=cash;
                Press(BarMove.Pour);
                board.Draw(t,cash,film);
                Check(cash==beforePour+d.Reward && !film.Press(BarMove.Pour,-1,cash) &&
                    (d.Reward==0 || board.Parts.Any(p=>p.Text=="+"+d.Reward)), "pay and show prize on confirm, skip cannot repay");
                Wait();
                Check(d.Phase==Stage.Cups && d.Round==round,"stop at cups");
                if(round==1 && matches==0)
                {
                    board.Draw(t,cash);
                    if(seed==0) TestCupPreview(t);
                    var card=board.Parts.Single(p=>p.Action==BarMove.Card && p.Index==0);
                    var hover=board.Hover(card.X,card.Y);
                    Check(hover==(BarMove.Card,0) && board.Parts.Count(p=>p.Action==BarMove.Pick)==3,
                        "cards beside three glasses");
                    board.Draw(t,cash,film,hover.move,hover.index);
                    Check(board.Hover(card.X,card.Y)==hover && board.Parts.Any(p=>p.Text==d.DescribeCard(Card.Inspect)) &&
                        !film.Press(BarMove.Card,1,cash),"hover stable, disabled card stays put");
                    Press(BarMove.Card,0);
                    Check(!film.Busy && t.Target==0 && !t.Cards,"choose target");
                    Press(BarMove.Close);
                    Check(t.Inline && t.Target<0 && d.Hand.Count==2 && !d.Visible(0),"back to inline cards");
                    Press(BarMove.Card,0);
                    Press(BarMove.Pick,0);
                    Wait();
                    Check(d.Visible(0) && !d.Visible(1) && d.Phase==Stage.Cups,"inspect then wait");
                }
                Press(BarMove.Pick,seed%3);
                Check(film.Beat==BarBeat.Toast,"drink once");
                Wait();
                while(d.Excess>0)
                {
                    int old=cash;
                    Check(t.Cards && d.Phase==Stage.Reveal,"choose overflow manually");
                    Press(BarMove.Discard,0);
                    Wait();
                    Check(cash==old+20,"exactly one paid discard");
                    paid++;
                }
                if(d.Rematches!=matches)
                {
                    Check(d.Rematches==matches+1 && d.Round==1 && d.Phase==Stage.Bottles,"automatic restart on tie");
                    continue;
                }
                if(d.Phase==Stage.Rule)
                {
                    Check(d.Round==round+1 && d.Pending!=null,"stop for proposal");
                    stops++;
                    Press(BarMove.Agree);
                    Wait();
                }
                if(d.Phase==Stage.Win || d.Phase==Stage.Perdition)
                {
                    Check(!t.MoreLines && d.Round==round,"end waits for choice");
                    terminal++;
                    break;
                }
                Check(d.Round==round+1 && d.Phase==Stage.Bottles,"stop at next rack");
            }
        }
        Check(terminal==60 && stops>0 && paid>0,"all playback branches");
        UnityEngine.Localization.Locale.current="zh-CN";
        Console.WriteLine($"PASS bar playback: {advances} transitions, {paid} manual discards, {stops} proposals, {terminal} endings, no click-through.");
    }


}
