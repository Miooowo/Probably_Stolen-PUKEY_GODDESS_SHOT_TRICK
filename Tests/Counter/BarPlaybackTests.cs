using System;
using System.Linq;
using System.Collections.Generic;
using SaturdayTrick;

static partial class Program
{
    static void TestBarPlayback()
    {
        var board=new BarBoard();
        var rules=new Progression("normal");
        int stops=0, paid=0, terminal=0, advances=0;
        for(int seed=0;seed<60;seed++)
        {
            UnityEngine.Localization.Locale.current=new[]{"zh-CN","zh-Hant","en"}[seed%3];
            var d=new Duel(new Random(seed),20,120,rules,0,seed%9);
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
            var hand=(List<Card>)d.Hand;
            hand.Add(Card.Inspect);
            hand.Add(Card.Cool);
            int guard=0;
            while(d.Phase==Stage.Bottles && ++guard<100)
            {
                int round=d.Round;
                Press(BarMove.Pour);
                Wait();
                Check(d.Phase==Stage.Cups && d.Round==round,"stop at cups");
                if(round==1)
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
