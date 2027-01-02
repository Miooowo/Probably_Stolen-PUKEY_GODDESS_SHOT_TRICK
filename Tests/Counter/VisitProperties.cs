using System;
using System.Linq;
using System.Reflection;
using SaturdayTrick;
using UnityEngine.Localization;

static partial class Program
{
    static void CheckVisitProperties(Action<int> fresh)
    {
        void Set(Duel d,string k,object v)=>typeof(Duel).GetProperty(k).SetValue(d,v);
        var rules=new Progression("normal");
        ForAll("debug.overflow-closes-guide",(i,r)=>{
            var d=new Duel(r,20,rules,r.Next(1400),8);
            var t=new BarDuel(d);
            if(i%2==0)d.Lock(out _);
            Check(t.Choose(BarMove.Guide,-1,0,out _),"guide");
            while(d.Hand.Count<=d.HandLimit){
                Check(d.GiveDebugCard((Card)(r.Next(12)+1)),"grant");
                t.RefreshHand();
            }
            Check(!t.Guide && t.Cards && t.Choose(BarMove.Discard,t.Start,0,out int pay) &&
                pay==20 && !t.Cards && d.Excess==0,"overflow must take priority");
        });
        ForAll("shop.mirror-single-purchase",(i,r)=>{
            fresh(6);
            int rank=i%3,initial=r.Next(0,40);
            SoulStore.Write("rank15",rank);
            Store.playerCash=initial;
            var d=new Duel(r,20,rules,rules.Threshold(6),6,SoulStore.Load());
            Set(d,"Phase",Stage.Perdition);
            SoulStore.ResolveLoss(d);
            bool buy=initial>=10;
            Check(d.VisitMirror(true) && SoulStore.Bargain(d)==buy && !SoulStore.Bargain(d) &&
                Store.playerCash==initial-(buy?10:0) && SoulStore.Load().Rank[15]==rank+(buy?1:0),"single voluntary bargain");
        });
        ForAll("key.tie-rematch-no-carry",(i,r)=>{
            var s=new Souls();
            s.Rank[2]=1;
            var d=new Duel(new Roller(99),20,rules,0,6,s);
            ((CardHand)d.Hand).Add(Card.Kiss);
            Set(d,"Player",r.Next(11,15));Set(d,"Guest",51);
            d.Lock(out _);
            Check(d.Use(0,0,0,out _) && d.Drink(i%3,out _) && d.Next() && d.Lock(out _) &&
                d.Drink(r.Next(3),out _) && d.Phase==Stage.Tie && d.Rematch() && !d.KissUsed,"clear Kiss");
            Set(d,"Guest",61);
            Check(d.Lock(out _) && d.Drink(i%3,out _) && d.Phase==Stage.Win && !d.DropsFragment,"no fragment");
        });
        ForAll("tape.one-delivery-after-retry",(i,r)=>{
            fresh(6);
            var bag=EmporiumEntry.Instance;
            bag.full=true;
            int attempts=r.Next(1,10);
            for(int j=0;j<attempts;j++)DemonsShot.OnVictory();
            Check(bag.items.Count==0,"defer full inventory");
            bag.full=false;
            for(int j=0;j<attempts+1;j++)DemonsShot.OnVictory();
            Check(bag.items.Count==1 && bag.items[0].track.EndsWith("shotl"),"first win only");
        },32);
        ForAll("night.one-visit-and-memo",(i,r)=>{
            fresh(6);
            int day=r.Next(2,500);
            SoulStore.Write("room",day);
            Check(!SoulStore.VisitRoom(day-1) && SoulStore.VisitRoom(day) && !SoulStore.VisitRoom(day),"one entry");
            Check(SoulStore.CompleteNight(day)==NightOutcome.Unlock &&
                SoulStore.CompleteNight(day)==NightOutcome.Ignored && SoulStore.CompletedNights==1 &&
                SoulStore.Read("memoDay")==day+1 && !SoulStore.Load().Available(Souls.Lust,7,day) &&
                SoulStore.Load().Available(Souls.Lust,7,day+1),"Lust unlock and next morning");
        });
        ForAll("night.overkill-stage-boundary",(i,r)=>{
            fresh(i%9);
            var d=new Duel(new Roller(99),20,rules,0,i%9);
            int delta=r.Next(8,13);
            Set(d,"Guest",d.GuestLimit+delta-5);
            d.Practice=i%4==0;
            d.Lock(out _);d.Drink(i%3,out _);
            Check(d.BackRoom==(!d.Practice && i%9>=6 && delta>=10),"room boundary");
        });
        ForAll("shop.reject-collect-once",(i,r)=>{
            fresh(6);
            int slot=i%3,id=r.Next(7);
            SoulStore.Write("slot"+slot,id+1);SoulStore.Write("bunny",1);
            int cash=Store.playerCash;
            Check(SoulStore.Decline(slot,id) && !SoulStore.Buy(slot,id,6) && SoulStore.Load().Rank[id]==0 &&
                Store.playerCash==cash && SoulStore.Collect() && !SoulStore.Collect() && Store.playerCash==cash+50,
                "no hidden cost or second payout");
        });
        ForAll("shop.temporary-buff-consumed-once",(i,r)=>{
            fresh(6);
            int sin=i%7,temp=16+r.Next(4);
            SoulStore.Write("rank"+sin,5);SoulStore.Write("rank"+temp,1);
            var d=new Duel(r,20,rules,0,6,SoulStore.Load());
            SoulStore.Commit();SoulStore.Commit();
            Set(d,"Phase",Stage.Tie);
            Check(d.Rematch() && d.Powers.Rank[temp]==1 && d.Powers.Rank[sin]==5 &&
                SoulStore.Load().Rank[temp]==0 && SoulStore.Load().Rank[sin]==4,"persist only through rematch");
        });
        ForAll("debug.grant-is-local",(i,r)=>{
            fresh(6);
            var d=new Duel(r,20,rules,0,6,SoulStore.Load());
            var c=(Card)(1+i%12);
            int count=r.Next(3,10);
            for(int j=0;j<count;j++)Check(d.GiveDebugCard(c) && d.Hand.Last()==c,"exact grant");
            Check(d.Excess==count-2 && d.Draws.Count==0 && SoulStore.Load().Wines==0 && d.Net==0,"no side effects");
        });
        ForAll("bar.acceleration-stops-before-choice",(i,r)=>{
            var d=new Duel(r,20,rules,0,6);
            var table=new BarDuel(d);
            int cash=200;
            var film=new BarPlayback(table,(move,slot)=>{
                bool ok=table.Choose(move,slot,cash,out int delta);
                cash+=delta;
                return ok;
            });
            Check(film.Press(BarMove.Pour,-1,cash),"pour");
            int count=r.Next(1,16);
            for(int k=0;k<count;k++){
                film.Accelerate();
                Check(!film.Press(BarMove.Pick,k%3,cash) && !film.Press(BarMove.Guide,-1,cash),"no click through");
            }
            film.Tick(2,cash);film.Tick(2,cash);
            Check(!film.Busy && d.Phase==Stage.Cups && d.MyCup<0 && cash==200+d.Reward,"idle choice");
        });
        ForAll("bar.rack-never-follows-cups",(i,r)=>{
            var d=new Duel(r,20,rules,0,8);
            d.Powers.Rank[0]=1;
            ((CardHand)d.Hand).Add(Card.Heaven);
            Set(d,"Player",4);
            string[] original=Enumerable.Range(0,3).Select(d.RoundBottle).ToArray();
            Check(d.Lock(out _) && d.Use(0,i%3,0,out _) && d.StopCoin(),"replace");
            Check(original.SequenceEqual(Enumerable.Range(0,3).Select(d.RoundBottle)) &&
                d.Visible(i%3) && !d.Visible((i+1)%3) && d.GiftPreview(i%3)=="","remember only original selection");
        });
        ForAll("bar.card-rank-vs-unlock",(i,r)=>{
            Locale.current=new[]{"zh-CN","zh-Hant","en"}[i%3];
            var d=new Duel(r,20,rules,0,8);
            int rank=i%4+1,player=i<96?10+12*((i/24)%4)-(i/12)%2:r.Next(60);
            d.Powers.Rank[4]=rank;
            Set(d,"Player",player);
            int active=Math.Min(rank,player<10?0:1+(player-10)/12);
            string level=rank==4?"MAX":"Lv."+rank;
            string detail=active==0?"  "+Loc.F("需醉酒度 {0}",10):active<rank?"  "+Loc.F("生效 Lv.{0}",active):"";
            Check(d.RankInfo(Card.Bless)==level+detail,"effective level");
        });
        ForAll("shop.key-same-duel",(i,r)=>{
            int wins=r.Next(6,100);
            fresh(wins);
            SoulStore.Write("rank2",1);
            var d=new Duel(new Roller(99),20,rules,0,wins,SoulStore.Load());
            ((CardHand)d.Hand).Add(Card.Kiss);
            Set(d,"Player",d.PlayerLimit-4);
            Set(d,"Guest",d.GuestLimit-10);
            d.Practice=i%5==0;
            bool used=i%2==0;
            d.Lock(out _);
            if(used)Check(d.Use(0,0,0,out _),"play Kiss");
            else Set(d,"Player",0);
            d.Drink(i%3,out _);
            if(!used){d.Next();d.Lock(out _);d.Drink(i%3,out _);}
            Check(d.Phase==Stage.Win && SoulStore.Award(d,r,6,i%3==0)==!d.Practice,"award");
            Check(!SoulStore.Award(d,r,6,i%3==0) && SoulStore.Wins==wins+(d.Practice?0:1),"deduplicate");
            Check((SoulStore.Slot(0)==Souls.ThirdKey)==(used&&!d.Practice),"holding is insufficient");
        });
        ForAll("loss.candles-and-curse",(i,r)=>{
            fresh(6);
            int level=1+i%20,curse=r.Next(4);
            int cap=level<3?0:level<6?1:level<10?2:3;
            int spent=r.Next(cap+1);
            SoulStore.Write("candlesSpent",spent);
            SoulStore.Write("rank15",curse);
            var d=new Duel(r,20,rules,rules.Threshold(level),6,SoulStore.Load()){Casual=i%3==0};
            Set(d,"Phase",Stage.Perdition);
            SoulStore.ResolveLoss(d);SoulStore.ResolveLoss(d);
            var expected=curse==3?LossState.Frozen:spent<cap?LossState.Restroom:d.Casual?LossState.SafeReturn:LossState.NoCandle;
            Check(d.Loss==expected && d.CandlesSpent==spent+(expected==LossState.Restroom?1:0),"loss gate");
            if(expected==LossState.Restroom)Check(d.CanExitRestroom && !SoulStore.Bargain(d) &&
                d.VisitMirror(true) && d.VisitMirror(false) && d.CanExitRestroom && SoulStore.Load().Rank[15]==curse,"trade optional");
        });
        ForAll("tie.no-restroom-no-spending",(i,r)=>{
            fresh(6);
            var d=new Duel(r,20,rules,r.Next(1400),6,SoulStore.Load());
            d.Powers.Rank[15]=i%4;
            Set(d,"Phase",Stage.Tie);
            SoulStore.ResolveLoss(d);
            Check(d.Loss==LossState.Pending && !d.CanExitRestroom && !SoulStore.Award(d,r,6)
                && SoulStore.Read("candlesSpent",-1)==-1 && d.Rematch(),"tie");
        });
        ForAll("trait.native-relief",(i,r)=>{
            fresh(6);
            Store.startingPerks.Add("alcohol_addiction");
            int prior=r.Next(-9,6);
            Store.healthData.daysSinceAlcoholConsumption=prior;
            var d=new Duel(r,20,rules,0,6){Practice=i%5==0};
            d.EnableAddiction(0);
            d.Lock(out _);
            var cups=(Bottle[])typeof(Duel).GetField("cups",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
            cups[0]=Bottle.Get(10+i%4*10);
            d.Drink(0,out _);
            ModEntry.RecordDrink(d);ModEntry.RecordDrink(d);
            int cover=new[]{1,4,0,6}[i%4];
            Check(Store.healthData.daysSinceAlcoholConsumption==(d.Practice||cover==0?prior:Math.Min(prior,-cover)) &&
                Store.healthData.drinks<=1,"no duplicate or shortened relief");
        });
        ForAll("bar.guide-preserves-selection",(i,r)=>{
            Locale.current=new[]{"zh-CN","zh-Hant","en"}[i%3];
            var s=new Souls();
            for(int j=0;j<7;j++)s.Rank[j]=r.Next(5);
            var d=new Duel(r,20,rules,0,8,s);
            Set(d,"Player",r.Next(3,50));
            var h=(CardHand)d.Hand;
            h.Add(i%2==0?Card.Pair:Card.Inspect);
            var state=new BarDuel(d);
            var board=new BarBoard();
            bool Move(BarMove move,int slot=-1)=>state.Choose(move,slot,300,out _);
            Check(Move(BarMove.Swap),"reroll");
            int[] rack=Enumerable.Range(0,3).Select(k=>d.At(k).Id).ToArray();
            if(i%5!=0){
                Check(Move(BarMove.Pour)&&Move(BarMove.Card,0),"play or target");
                if(d.Pair)Check(Move(BarMove.Pick,i%3),"first cup");
            }
            var before=(d.Net,d.FirstCup,state.Target,d.Phase,d.Hand.Count,d.RackKey,d.Round,d.Changes);
            board.Draw(state,300);
            Check(board.Hover(1775,628).move==BarMove.Guide && Move(BarMove.Guide),"reachable");
            board.Draw(state,300);
            Check(board.Parts.Where(p=>p.Bottle>0).Select(p=>p.Bottle).SequenceEqual(rack) &&
                board.Parts.All(p=>p.Action==BarMove.None || p.Action==BarMove.Close),"original rack only");
            Check(board.Parts.Count(p=>p.Art=="box" && p.X+p.W/2<690 && p.H>800)==1 &&
                board.Parts.Count(p=>p.Art=="cup")== (d.Phase==Stage.Cups?3:0),"guide leaves cups clear");
            for(int n=1;n<=12;n++){
                var c=(Card)n;
                Check(board.Parts.Any(p=>p.Text==Tricks.Name(c)),"card "+c);
                if(Tricks.Passive(c))Check(d.RankInfo(c)==Loc.T("被动"),"passive");
                else if(s.Unlocked(c)==0)Check(d.RankInfo(c)==Loc.T("未解锁"),"locked");
                else Check(d.RankInfo(c).StartsWith(s.Unlocked(c)==4?"MAX":"Lv."+s.Unlocked(c)),"rank cap");
            }
            Check(!Move(BarMove.Pour)&& !Move(BarMove.Pick,0) && !Move(BarMove.Swap) && Move(BarMove.Close),"modal");
            Check(before==(d.Net,d.FirstCup,state.Target,d.Phase,d.Hand.Count,d.RackKey,d.Round,d.Changes),"no side effects");
            if(d.Phase==Stage.Cups)Check(Enumerable.Range(0,3).All(k=>!d.Visible(k)),"no reveal");
        });
        ForAll("bar.hover-and-disabled",(i,r)=>{
            var d=new Duel(r,20,rules,0,i%9);
            var t=new BarDuel(d);
            var board=new BarBoard();
            bool paid=i%2==0;
            if(paid)d.Change(0,out _);
            int cash=r.Next(40);
            board.Draw(t,cash);
            int x=i%3==0?210:i%3==1?1720:960,y=i%3==0?820:875;
            var hover=board.Hover(x+r.Next(-50,51),y+r.Next(-10,11));
            var expected=i%3==0 && (!paid||cash>=20)?BarMove.Swap:i%3==1?BarMove.Pour:BarMove.None;
            board.Draw(t,cash,null,hover.move,hover.index);
            Check(hover.move==expected && board.Parts.Count(p=>p.Art=="pink")== (expected==BarMove.None?0:1) &&
                board.Parts.Where(p=>p.Art=="ash").All(p=>p.Tint==BarBoard.IdleBrush),"pink only when actionable");
        });
        Locale.current="zh-CN";
    }
}
