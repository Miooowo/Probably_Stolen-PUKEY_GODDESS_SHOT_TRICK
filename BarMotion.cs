using System;
using static SaturdayTrick.Loc;

namespace SaturdayTrick
{
    internal sealed partial class BarBoard
    {
        BarMove hot;
        int hotIndex;
        static int Blend(int a,int b,float t) => a+(int)Math.Round((b-a)*t);
        static float Ease(float t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        void Deck(BarDuel state,int cash)
        {
            var d=state.Match;
            int first=state.Start, n=Math.Min(BarDuel.CardsPerPage,d.Hand.Count-first);
            bool over=(hot==BarMove.Card || hot==BarMove.Preview) && hotIndex>=first && hotIndex<first+n;
            Art("box",960,892,1530,365);
            Text(T("酒诡   手牌"),384,787,294,57,31,Pink);
            Text($"{d.Hand.Count} / {d.HandLimit}",384,850,236,64,42,White,true);
            if(d.Hand.Count>BarDuel.CardsPerPage)
                Button(T(first+n<d.Hand.Count?"再翻一页。":"回到第一页。"),384,950,268,BarMove.Page);
            for(int j=0;j<n;j++)
            {
                int i=first+j;
                Card card=d.Hand[i];
                int x=882+(2*j+1-n)*72;
                bool usable=d.Usable(i,cash), up=over && i==hotIndex;
                int y=up?826:874+Math.Abs(2*j+1-n)*5;
                if(up) Art("solid",x,y,146,253,usable?Mint:Pink);
                CardFace(d,i,x,y,up?140:126,up?247:223,
                    usable || up ? 0xffffffff : 0xff957984,up?0:2*(n-1-2*j));
                Text(Tricks.Name(card),x,1021,141,48,22,usable?Mint:Muted);
                Hit(usable?BarMove.Card:BarMove.Preview,x,869,143,354,i);
            }
            Art("stripe",1465,788,414,40);
            if(over)
            {
                var c=d.Hand[hotIndex];
                string reason=d.SlotLabel(hotIndex);
                if(!Tricks.Passive(c))
                {
                    if(d.Allowed!=Card.None && d.Allowed!=c) reason=T("本轮禁用");
                    else if(d.Tax>cash && d.Tax>0) reason=T("信用点不足");
                }
                Text(reason,1465,787,392,41,24,Black);
                Text(d.SlotEffect(hotIndex),1465,888,416,107,30);
            }
            else
            {
                Text(T("选一杯"),1465,787,390,41,27,Black);
                Text(d.Notice.Length!=0?d.Notice:d.Active?.Effect??T("点手牌出牌，点酒杯喝酒"),1465,888,414,107,29);
            }
            Text(d.Tax>0?F("本轮出牌需付 {0} 信用点",d.Tax):d.ProgressText,1465,988,419,60,24,Gold);
        }

        void Animate(BarDuel state,int cash,BarPlayback film)
        {
            var d=state.Match;
            float t=film.Fraction;
            if(film.Beat!=BarBeat.Toast)
            {
                var speech=state.Speech();
                Text(speech,963,87,1260,128,35,0xff180a10);
                Text(speech,960,84,1260,128,35);
            }
            switch(film.Beat)
            {
                case BarBeat.Deal:
                    Rack(state,t);
                    break;
                case BarBeat.Shuffle:
                    if (d.Reward>0) Text("+"+d.Reward,178,Blend(399,353,Ease(t)),260,69,44,Gold,true);
                    for(int i=0;i<3;i++)
                    {
                        float spread=Ease((t-.58f)/.42f);
                        double angle=2*Math.PI*(t+i/3f);
                        int x=960+Blend((int)(158*Math.Cos(angle)),(i-1)*186,spread);
                        int y=Blend(Blend(365,550,Ease(t*4))+(int)(66*Math.Sin(angle)),560,spread);
                        Art("cup",x,y,106,151);
                        if(t>.68f) Text("?",x,y-123,108,66,59,Gold,true);
                    }
                    break;
                case BarBeat.Trick:
                    Rack(state);
                    int cx=film.Selected>=0 && film.Selected<3 && Tricks.Target(film.Played)
                        ? 960+(film.Selected-1)*186 : 960;
                    float cast=Ease(t);
                    Art("card"+(int)film.Played,Blend(710,cx,cast),Blend(871,548,cast),
                        Blend(148,52,cast),Blend(262,92,cast),0xffffffff,Blend(8,-5,cast));
                    Art("box",960,850,820,103);
                    Text(Tricks.Name(film.Played),960,846,750,69,39,Mint);
                    break;
                case BarBeat.Toast:
                    Toast(d,t);
                    break;
                case BarBeat.Discard:
                    if(state.Cards) Hand(state,cash);
                    Art("box",960,417,480,156);
                    Art("coin",872,413,97,97);
                    Text("+"+Duel.DiscardCredit,1012,Blend(441,393,Ease(t)),166,84,53,Gold,true);
                    break;
                case BarBeat.Payout:
                case BarBeat.Line:
                    Rack(state);
                    Panel(T(d.Phase==Stage.Tie?"平局 · 免费重赛":d.Overkill?"超醉胜利  ·  Overkill":d.Phase==Stage.Win?"胜利":d.Phase==Stage.Perdition?"你醉倒了":"本轮回顾"));
                    Text(CounterNotes.Describe(d,false,cash,0,state.Saved),960,853,916,145,28);
                    if(film.Beat==BarBeat.Payout)
                    {
                        Delta(1387,d.Guest-film.BeforeGuest,t);
                        Delta(1547,d.Player-film.BeforePlayer,t);
                        if (d.LastBonus>0) Text("+"+d.LastBonus,178,363,260,69,44,Gold,true);
                        if(d.Phase==Stage.Reveal) DrawRewards(d,t);
                    }
                    break;
            }
            Parts.RemoveAll(p=>p.Action!=BarMove.None);
            if(film.Beat!=BarBeat.Discard) Text(T("点击或按空格加速"),960,1023,716,42,23,Muted);
        }

        void Toast(Duel d,float t)
        {
            // The chosen glasses travel to opposite sides, meet, then leave the table.
            for(int i=0;i<3;i++)
            {
                int x=960+(i-1)*186;
                bool mine=i==d.MyCup || i==d.FirstCup;
                bool hers=i==d.HerCup || i==d.ExtraCup;
                if(!mine && !hers){ Art("cup",x,560,106,151,0xff876678);continue; }
                if(mine && d.Skipped)
                {
                    float drop=Ease(t*3);
                    Art("cup",x,Blend(560,1260,drop),106,151,0xffffffff,Blend(0,147,drop));
                    continue;
                }
                int side=mine?1:-1;
                int offset=(i==d.FirstCup || i==d.ExtraCup)?156:0;
                float lift=Ease((t-(hers?.11f:0))/.36f), clink=Ease((t-.43f)/.19f), away=Ease((t-.68f)/.32f);
                int reach=Blend(309,88,clink)+offset;
                int px=Blend(x,960+side*reach,lift)+side*Blend(0,290,away);
                int py=Blend(560,536,lift)+Blend(0,mine?810:-680,away);
                int size=Blend(106,145,lift);
                Art("cup",px,py,size,size*268/189,0xffffffff,side*Blend(0,11,clink));
                Text(T(mine?"你":"梵"),px,py+151,135,49,32,mine?Mint:Pink);
            }
        }

        void Delta(int x,int value,float t)
        {
            if(value==0)return;
            Text((value>0?"+":"")+value,x,Blend(413,362,Ease(t*3)),128,59,38,value>0?Pink:Mint,true);
        }

        void DrawRewards(Duel d,float t)
        {
            for(int i=0;i<d.Draws.Count;i++)
            {
                var card=d.Draws[i];
                float stagger=Math.Min(.082f,.65f/d.Draws.Count);
                float enter=Ease((t-.12f-i*stagger)/.19f);
                int step=Math.Min(69,216/d.Draws.Count);
                int x=Blend(316,232+(2*i+1-d.Draws.Count)*step,enter);
                int y=Blend(1250,788,enter);
                int width=Math.Min(119,2*step-8);
                Art("card"+(int)card,x,y,width,width*253/143,card==Card.Liver?Mint:0xffffffff,Blend(18,0,enter));
                int labelY=y+width*253/286+48;
                Art("solid",x,labelY,2*step,90,0xee210d1c);
                Text(Tricks.Name(card),x,labelY-22,2*step-4,40,22,White);
                Text(d.DrawSource(i),x,labelY+20,2*step-4,46,19,Gold);
            }
        }
    }
}
