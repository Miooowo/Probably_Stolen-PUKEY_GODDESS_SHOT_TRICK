using System;
using System.Linq;
using System.Reflection;
using SaturdayTrick;

partial class Program
{
    static Bottle[] Glasses(Duel d,string field="cups") =>
        (Bottle[])typeof(Duel).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);

    sealed class TicketRandom:Random
    {
        public int First,Second;
        public bool Reweighted;
        public override int Next(int limit)
        {
            if(limit==1000000){Reweighted=true;return Second;}
            return limit==100?First:0;
        }
    }

    static void RegressionProperties()
    {
        foreach(bool water in new[]{true,false})
        ForAll("coin.ignore-global."+(water?"water":"spirit"),(i,r)=>{
            var d=Prepared(i%2==0?Trick.Triple:Trick.Double,99,8,0,Card.Bless);
            d.Powers.Rank[0]=1;d.Powers.Rank[4]=i%4+1;
            Set(d,"Player",50);Set(d,"PlayerLimit",250);
            var h=HandOf(d);
            h.Add(Card.Heaven);h.Add(Card.Bless);h.Add(Card.Heaven);
            Check(d.Lock(out _),"lock");
            int slot=i%3,other=(slot+1)%3,baseValue=water?-3:9;
            int factor=d.Factor, weight=2+i%4;
            int target=i%5==0?slot:other;
            Check(d.Use(0,target,0,out _) && d.Use(0,slot,0,out _),"coin after blessing");
            d.Heads=water;
            string preview=d.CoinPreview;
            Check(d.StopCoin() && d.StrengthAt(slot)==baseValue && !preview.Contains("×") &&
                !d.CupFormula(slot).Contains("×"),$"preview={preview}, cup={d.StrengthAt(slot)}, expected={baseValue}");
            if(target!=slot)Check(d.StrengthAt(other)==Math.Min(99,5*factor*weight),"neighbor keeps both multipliers");
            Check(d.Use(0,slot,0,out _) && d.StrengthAt(slot)==baseValue*weight &&
                d.CupFormula(slot).EndsWith(" "+baseValue*weight),"explicit later blessing is local");
            Check(d.Use(0,other,0,out _),"second replacement");
            d.Heads=!water;
            Check(d.StopCoin() && d.StrengthAt(other)==(water?9:-3) && d.StrengthAt(slot)==baseValue*weight,"independent replacements");
            Check(d.Drink(slot,out _) && d.Player==50+baseValue*weight && d.Guest==(water?9:0) &&
                d.Progress==factor && d.PendingXP==Math.Max(0,baseValue*weight),"both drinkers, XP and progress");
            TrimHand(d);
            Check(d.Next(),"next round");
            if(d.Phase==Stage.Rule){
                Set(d,"Pending",Proposal.List.Single(p=>p.Kind==Trick.Triple));
                d.Accept();
            }
            else Set(d,"Active",Proposal.List.Single(p=>p.Kind==Trick.Triple));
            Array.Fill(Glasses(d,"rack"),Bottle.Get(water?30:40));
            Check(d.Lock(out _) && d.Drink(slot,out _) && d.StrengthAt(slot)==baseValue*3,"no stale flags on natural drinks");
        });
        var modes=new[]{"cozy","normal","hard","challenge","custom"};
        ForAll("gate.no-key", (i,r)=>{
            var rules=new Progression(modes[i%5]);
            var d=new Duel(r,20,rules,r.Next(1500),r.Next(8,10000),new Souls{KissVictory=i%2==0});
            Check(d.Story==3 && d.GuestLimit==rules.GuestCap(8),"wins cannot replace claiming the key");
        });
        ForAll("gate.no-banked-jumps",(i,r)=>{
            var book=new Souls{ThirdKeyWins=r.Next(9,500)};
            book.Rank[Souls.ThirdKey]=1;
            var rules=new Progression(modes[i%5]);
            var d=new Duel(r,20,rules,0,book.ThirdKeyWins+i%3,book);
            Check(d.Story==4 && d.GuestLimit==rules.GuestCap(9+i%3),"advance one step");
        });
        foreach(var rare in new[]{Trick.Blessing,Trick.Astar})
        ForAll("rules.stage4-only."+rare,(i,r)=>{
            var s=new Souls();
            int wins=i%16;
            if(wins>=9)s.Rank[Souls.ThirdKey]=1;
            var d=new Duel(r,20,new Progression(modes[i%5]),r.Next(1500),wins,s);
            Set(d,"Guest",r.Next(1,50)); Set(d,"Phase",Stage.Rule);
            Set(d,"Pending",Proposal.List.First());
            for(int j=0;j<80;j++){
                var previous=d.Pending;
                Check(d.Reroll(1000,out _) && previous!=d.Pending,"fresh offer");
                if(d.Pending.Kind==rare)Check(d.Story==4 && (rare!=Trick.Astar || d.Guest>=2),"bad rule");
            }
        });
        ForAll("souls.lowest-upgrade",(i,r)=>{
            var s=new Souls{Night=1};
            for(int j=0;j<7;j++)s.Rank[j]=r.Next(1,5);
            s.Rank[i%7]=r.Next(1,4);
            var draw=s.Draw(r,r.Next(1,30),7);
            Check(draw.Any(id=>id>=0 && id<7 && s.Rank[id]==s.Rank.Take(7).Min()),"missing upgrade");
        });
        ForAll("souls.temporary-limit",(i,r)=>{
            var s=new Souls{Night=1};
            for(int j=0;j<7;j++)s.Rank[j]=r.Next(1,5);
            s.Rank[0]=s.Rank[4]=3;
            var draw=s.Draw(r,r.Next(1,30),7);
            Check(draw.Distinct().Count()==3 && draw.Count(id=>id<7?s.Rank[id]==4:id>=16&&id<=19)<=1,"buff crowding");
        });
        ForAll("blessing.passives-before-comparison",(i,r)=>{
            var d=Prepared(Trick.Blessing,99,8,0,Card.Pair);
            Set(d,"Player",2);
            int mod=0;
            for(int n=0;n<i%5;n++){
                int delta=r.Next(1,5)*(r.Next(2)==0?1:-1);
                HandOf(d).Add(delta<0?Card.Liver:Card.Drunk,Math.Abs(delta));mod+=delta;
            }
            d.Lock(out _);
            int[] amounts=Glasses(d).Select((_,j)=>{
                var b=Bottle.Get(new[]{10,20,40}[r.Next(3)]);
                Glasses(d)[j]=b;return b.Degree;
            }).ToArray();
            int a=i%3,b=(a+1+i/3%2)%3,c=3-a-b;
            int gain=Math.Max(0,amounts[a]+mod)+Math.Max(0,amounts[b]+mod);
            Check(d.Use(0,0,0,out _) && d.Drink(a,out _) && d.Drink(b,out _) &&
                d.Player==2+gain && d.Guest==amounts[c] && d.PlayerLimit==d.BaseLimit-(gain<=amounts[c]?10:0),"comparison");
        });
        ForAll("round.refresh-free-reroll",(i,r)=>{
            var d=Make(r,"normal",0,8);
            d.Powers.Rank[Souls.Curse]=i%4;
            d.Powers.Rank[Souls.Reject]=i%2;
            Set(d,"PlayerLimit",999);
            for(int round=0;round<3;round++){
                for(int n=0;n<=i%4+i%2;n++)Check(d.Change(0,out int zero)&&zero==0,"missing free change");
                Check(d.Change(20,out int fee)&&fee==-20,"extra fee");
                d.Lock(out _);d.Drink(r.Next(3),out _);TrimHand(d);Check(d.Next(),"continue");
            }
        });
        ForAll("round.pay-only-on-confirm",(i,r)=>{
            var d=Make(r,"normal",0,8);
            d.Powers.Rank[Souls.Miser]=i%2;
            int expected=d.Reward;
            Check(d.Net==0 && d.Lock(out int pay) && pay==expected && d.Net==expected &&
                !d.Lock(out int again) && again==0 && d.Drink(i%3,out int later) && later==0 && d.Net==expected,"duplicate reward");
        });
        ForAll("card.target-only-and-cap",(i,r)=>{
            var d=Prepared(i%2==0?Trick.Double:Trick.Triple,99,8,0,Card.Bless);
            d.Powers.Rank[4]=i%4+1;
            Set(d,"Player",50);Set(d,"PlayerLimit",300);
            d.Lock(out _);
            int n=r.Next(1,6),slot=i%3,amount=5*d.Factor;
            for(int k=0;k<n;k++){
                if(k>0)HandOf(d).Add(Card.Bless);
                amount=Math.Min(99,amount*(2+i%4));
                Check(d.Use(0,slot,0,out _) && d.StrengthAt(slot)==amount && !d.Visible(slot)
                    && !d.StrengthKnown((slot+1)%3) && d.CupFormula(slot).EndsWith(" "+amount),"target or display");
            }
            Check(d.Drink(slot,out _) && d.Player==50+amount && d.Guest==5*d.Factor,"only single glass capped");
        });
        ForAll("payout.overkill-and-multipliers",(i,r)=>{
            var d=Prepared(i%2==0?Trick.Double:Trick.Triple,99,8,0);
            d.Powers.Rank[Souls.Miser]=i/2%2;
            int excess=i%11;
            Set(d,"PlayerLimit",200);
            Set(d,"Guest",d.GuestLimit+excess-5*d.Factor);
            d.Lock(out _);d.Drink(i%3,out int paid);
            Check(d.Phase==Stage.Win && paid==((d.Player+d.Guest)*2+(excess>=10?5*excess:0))*d.Factor*d.Powers.Income,"bonus");
        });
        ForAll("tie.fresh-rematch-same-buffs",(i,r)=>{
            var d=Make(new Fixed(99),"normal",r.Next(1300),8);
            d.Powers.Rank[Souls.Miser]=1;d.Powers.Rank[Souls.Reject]=1;
            d.Powers.Rank[Souls.Curse]=i%4;
            for(int j=0;j<1+i%4;j++){
                HandOf(d).Add(Card.Liver,1);
                Set(d,"Player",d.PlayerLimit-4); Set(d,"Guest",d.GuestLimit-5);
                d.Lock(out _);d.Drink(i%3,out int paid);
                Check(d.Phase==Stage.Tie && !d.BackRoom && paid==4*(d.Player+d.Guest) && d.Wins==0 &&
                    d.Rematch() && d.Guest==0 && d.Player==0 && d.Powers.Income==2 && d.Powers.Free==1+i%4 &&
                    d.PlayerLimit==d.BaseLimit && d.Hand.Count==(d.Level>=15?2:d.Level>=6?1:0) && !d.Leave(),"tie reset");
            }
        });
        ForAll("draw.gifts-and-sources",(i,r)=>{
            var d=Prepared(Trick.Triple,99,8,0,Card.Pair);
            Set(d,"Player",2);Set(d,"PlayerLimit",200);
            d.Lock(out _);
            var cups=Glasses(d);
            for(int j=0;j<3;j++)cups[j]=Bottle.Get(50+10*r.Next(7));
            int a=i%3,b=(a+1)%3;
            d.Use(0,0,0,out _);d.Drink(a,out _);d.Drink(b,out _);
            Check(d.Draws.Count==4 && d.Draws[1]==cups[a].Gift && d.Draws[3]==cups[b].Gift &&
                d.DrawSource(1).Contains(cups[a].Name) && d.DrawSource(3).Contains(cups[b].Name) &&
                d.DrawSource(2)==Loc.T("随机基础牌"),"drink order and source");
        });
        ForAll("draw.no-guest-or-terminal-gift",(i,r)=>{
            var d=Make(r,"normal",0,6);
            Check(d.Lock(out _),"lock");
            var cups=Glasses(d);
            for(int j=0;j<3;j++)cups[j]=Bottle.Get(50+10*r.Next(7));
            bool final=i%2==0;
            if(final)Set(d,"Guest",d.GuestLimit-1);
            else cups[i%3]=Bottle.Get(10);
            Check(d.Drink(i%3,out _) && d.Draws.Count==(final?0:1) &&
                d.Draws.All(c=>c==Card.Cool || c==Card.Inspect || c==Card.Pair),"only player drinks when play continues");
        });
        ForAll("draw.pair-reweights-second",(i,r)=>{
            var rng=new TicketRandom();
            var d=Make(rng,"normal",0,6);
            Set(d,"Player",2);HandOf(d).Add(Card.Pair);
            Check(d.Lock(out _) && d.Use(0,0,0,out _),"pair");
            int roll=r.Next(70,100),ticket=r.Next(1000000);
            rng.First=roll;rng.Second=ticket;
            d.Drink(i%3,out _);d.Drink((i+1)%3,out _);
            int pair=roll<90?14:20,cool=roll<90?10:7;
            int value=ticket*(70+pair+cool);
            Card second=value<70000000?Card.Inspect:value<(70+pair)*1000000?Card.Pair:Card.Cool;
            Check(d.Draws.SequenceEqual(new[]{roll<90?Card.Pair:Card.Cool,second}) && rng.Reweighted,"second draw");
        });
        ForAll("draw.dynamic-weights",(i,r)=>{
            var d=Make(r); int a=r.Next(7),b=r.Next(7);
            for(int j=0;j<a;j++)HandOf(d).Add(Card.Pair);
            for(int j=0;j<b;j++)HandOf(d).Add(Card.Cool);
            var w=d.BasicWeights();
            Check(Math.Abs(w.pair-20*Math.Pow(.7,a))<1e-8 && Math.Abs(w.cool-10*Math.Pow(.7,b))<1e-8,"weights");
        });
        ForAll("discard.only-overflow-and-pay-once",(i,r)=>{
            var d=Make(r,"normal",r.Next(1500),8);
            Set(d,"Phase",Stage.Reveal);
            int count=r.Next(1,9);
            while(d.Hand.Count<d.HandLimit+count)HandOf(d).Add(Card.Inspect);
            for(int j=count;j>0;j--)Check(!d.Next() && d.Discard(r.Next(d.Hand.Count),out int pay) && pay==20,"discard");
            Check(!d.Discard(0,out int extra) && extra==0 && d.Net==count*20,"no voluntary discard");
        });
        foreach(var card in new[]{Card.Liver,Card.Drunk})
        ForAll("passive.two-turns-and-discard."+card,(i,r)=>{
            var d=Make(r);
            var h=HandOf(d);
            int n=1+i%4;
            h.Add(card,n);h.FinishRound();
            Check(h.Count==1 && h.Turns(0)==1 && h.PerCup==(card==Card.Liver?-n:n),"first tick");
            if(i%3==0){
                Set(d,"Phase",Stage.Reveal);
                h.Add(Card.Pair);h.Add(Card.Pair);
                Check(d.Discard(0,out _) && h.PerCup==0,"discard cancels immediately");
            }else{
                h.Add(card,1);h.FinishRound();
                Check(h.Count==1 && h.Turns(0)==1 && Math.Abs(h.PerCup)==1,"expiry independent");
            }
        });
        ForAll("cool.local-limit-only",(i,r)=>{
            var d=Prepared(Trick.Sudden,99,6,0,Card.Cool);
            d.Powers.Rank[Souls.Lost]=i%4;
            Set(d,"Player",r.Next(38,80));int start=d.Player;
            d.Lock(out _);
            Check(d.Use(0,0,0,out _) && d.PlayerLimit==15-Math.Max(0,2-i%4) &&
                d.Player==start-(i%4==3?10:8) && new Duel(r,20,d.Rules,0,6,d.Powers).PlayerLimit==15,"ice penalty");
        });
        ForAll("trait.capacity-and-fraction",(i,r)=>{
            var d=Make(new Fixed(99),"normal",0,6);
            int fraction=r.Next(100);
            d.Powers.Rank[Souls.Curse]=i%4;
            d.EnableAddiction(fraction);d.EnableAddiction(fraction);
            d.Lock(out _);d.Drink(i%3,out _);
            Check(d.PlayerLimit==25+d.Powers.Capacity && d.PendingXP*100+d.XPFraction==575+fraction,"trait");
        });
    }
}
