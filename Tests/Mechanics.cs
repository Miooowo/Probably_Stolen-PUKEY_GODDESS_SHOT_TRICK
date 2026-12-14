using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using SaturdayTrick;
partial class Program
{
    // Seed rare combinations without adding a test hook to the shipped assembly.
    static void Set(Duel d,string k,object v) => typeof(Duel).GetProperty(k).SetValue(d,v);
    static List<Card> HandOf(Duel d) => (List<Card>)typeof(Duel)
        .GetField("hand",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
    static Duel Prepared(Trick kind, int mix=99, int step=6, int guest=10, Card card=Card.Inspect)
    {
        var d=Make(new Fixed(mix),"normal",0,step);
        HandOf(d)[0]=card;
        Set(d,"Guest",guest);
        Set(d,"Phase",Stage.Rule);
        Set(d,"Pending",Proposal.List.Single(p=>p.Kind==kind));
        Check(d.Guest==guest && d.Active==null && d.Accept() && d.Current==kind,"accept "+kind);
        return d;
    }
    static void CheckMechanics()
    {
        foreach (float width in new[]{1440f,1728f,1920f,2560f})
        foreach (float height in new[]{720f,1080f,1440f})
        foreach (float factor in new[]{.75f,1f,1.25f,1.5f}){
            float top = -118*height/1080;
            float row = 2*factor*height/1080;
            var box=new CounterGeometry(width,height,top,row);
            float k=Math.Min(height/720f,width/1040f);
            float hud=width*.5f-Math.Max(144*k,width*.186f)-142*k;
            Check(box.X+304*box.Scale<hud && box.X-304*box.Scale>-width*.5f,"HUD clearance");
            Check(box.Y-76*box.Scale > top-box.Drop && top-box.Drop-80*row > -height*.5f,"choice clearance");
        }
        var standard=new CounterGeometry(1920,1080,-118,2);
        Check(standard.Y==-62 && standard.Drop==34 && standard.X==-4,"counter coordinates");
        var sample=Make(new Fixed(1));
        Check(sample.At(0).Degree==5 && sample.At(1).Degree==1 && sample.At(2).Degree==1 &&
            sample.Matches==2 && sample.Points==7 && sample.Reward==10,"screenshot 5 + 1 + 1");
        Check(Bottle.Matches(Bottle.Get(10),Bottle.Get(50),Bottle.Get(60))==1,"same ABV different bottles");
        Check(Bottle.Payout(3,3)==6 && Bottle.Payout(11,2)==16 && Bottle.Payout(9,1)==9,"floor and triple");
        Check(Bottle.Payout(-9,3)==0,"no water debit");
        var drinks=Enumerable.Range(1,12).Select(i=>Bottle.Get(i*10,8)).ToArray();
        Check(drinks.Select(b=>b.Key).Distinct().Count()==12&&drinks.Count(b=>b.Gift!=Card.None)==7,"art and gifts");
        Check(drinks.Select(b=>b.Degree).SequenceEqual(new[]{1,5,-3,9,1,1,1,5,5,5,5,8}),"degree table");
        Check(Proposal.List.Length==15 && Proposal.List.Select(r=>r.Kind).Distinct().Count()==15,"all proposals");
        foreach(var kind in new[]{Trick.Double,Trick.Triple}){
            int f=kind==Trick.Double?2:3;
            var d=Prepared(kind,90);
            Check(d.Change(0,out int v)&&v==0&&d.ChangePrice==20*f,"multiplied price");
            Check(d.Reward==6*f&&d.Bonus==120*f && d.Lock() && d.Drink(0,out v) &&
                v==6*f && d.Progress==f && d.Player==f && d.Guest==10+f,"multiplier once");
            d.Next();
            if(f==2){d.Lock();d.Drink(1,out _);d.Next();}
            Check(d.Phase==Stage.Rule&&d.RulePrice==d.Pending.Price*f,"multiplied change");
        }
        var spirit=Prepared(Trick.Spirit);
        Check(spirit.At(1).Id==40 && spirit.Points==27,"Spirit");
        var astar=Prepared(Trick.Astar,99,6,11);
        Check(astar.Guest==5&&astar.At(0).Id==120&&astar.At(0).Degree==5&&astar.Change(0,out _)&&astar.Guest==5,"one-time halving");
        Check(Prepared(Trick.Sudden,91).StrongCount==3,"strong only");
        var final=Prepared(Trick.Final,1);
        Check(final.At(0).Id==40&&final.At(1).Id==30&&final.At(2).Id==30&&final.Reward==4,"final mix");
        var decree=Prepared(Trick.Decree);
        decree.Lock();decree.Drink(0,out _);
        Check(decree.Guest==5,"reverse guest");
        var last=Prepared(Trick.Last,99,6,65);
        last.Lock();last.Drink(1,out _);
        Check(last.Guest==60 && last.LastBonus==0,"limit recovery");
        var kill=Prepared(Trick.Last,99,6,65,Card.Bless);
        HandOf(kill).Add(Card.Bless);kill.Lock();kill.Powers.Rank[4]=1;
        Set(kill,"Player",10);Set(kill,"PlayerLimit",30);
        Check(kill.Use(0,1,0,out _)&&kill.Use(0,1,0,out _)&&kill.Drink(0,out _) && kill.Phase==Stage.Win,"overkill");
        var bless=Prepared(Trick.Blessing);
        bless.Lock();bless.Drink(0,out _);
        Check(bless.PlayerLimit==5&&bless.Phase==Stage.Perdition,"cap penalty");
        var chaos=Prepared(Trick.Chaos,99,6,1,Card.Clock);
        Check(chaos.Hand[0]==Card.Inspect,"chaos");
        var fog=Prepared(Trick.Fog);
        fog.Lock();Check(!fog.Usable(0,100),"fog");
        Set(fog,"Player",20);Check(!fog.Usable(0,100),"fog plus base");
        Set(fog,"Player",21);Check(fog.Usable(0,100),"fog threshold");
        var limit=Prepared(Trick.Limit);
        HandOf(limit).Add(Card.Kiss);limit.Powers.Rank[2]=1;limit.Lock();Set(limit,"Player",12);
        Check(limit.Usable(0,100)&&!limit.Usable(1,100),"limit");
        var hang=Prepared(Trick.Hangover);
        hang.Lock();Check(!hang.Usable(0,100)&&hang.Drink(0,out _)&&hang.Player==6&&!hang.Hand.Contains(Card.Drunk),"hangover");
        var tax=Prepared(Trick.Tax);tax.Lock();Set(tax,"Player",1);
        Check(!tax.Use(0,0,9,out _)&&!tax.Use(0,4,50,out _)&&tax.Net==0,"tax no money/invalid");
        Check(tax.Use(0,0,10,out int delta)&&delta==-10 && tax.Net==-10 && tax.Visible(0)&&!tax.Visible(1),"tax and inspect");
        foreach(var c in Enum.GetValues<Card>().Where(c=>c!=Card.Drunk&&c!=Card.None)){
            var d=Prepared(Trick.Sudden,99,6,0,c);
            for(int j=0;j<7;j++)d.Powers.Rank[j]=1;
            int before=d.Need(c);
            Set(d,"Player",before);
            d.Lock();Check(d.Use(0,0,0,out _),"use "+c);
            if(c==Card.Heaven)Check(!d.Drink(0,out _)&&d.StopCoin()&&!d.StopCoin(),"stop coin");
            if(c==Card.Clock || c==Card.Bless)Set(d,"PlayerLimit",25);
            if(c==Card.Clock)typeof(Duel).GetField("twice",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(d,true);
            Check(d.Drink(0,out _),"play "+c);
            if(c==Card.Pair)Check(d.Phase==Stage.Cups && !d.Drink(0,out _) && d.Drink(1,out _) &&
                d.Player==12 && d.HerCup==2 && d.Guest==5,"two distinct glasses");
            if(c==Card.Cool)Check(d.Player==5 && d.PlayerLimit==12,"cool");
            if(c==Card.Heaven)Check(d.StrengthAt(0)==-3&&d.Player==0,"heaven");
            if(c==Card.Smash)Check(d.Player==before&&d.Guest==5&&d.PendingXP==0,"smash");
            if(c==Card.Kiss)Check(d.Player==before&&d.Guest==10&&d.Hand.Count==0,"kiss");
            if(c==Card.Clock)Check(d.ExtraCup==2&&d.Progress==2&&d.Guest==10,"clock");
            if(c==Card.Bless)Check(d.Player==before+10,"double");
            if(c==Card.Reset)Check(d.Hand.Count==2,"reset");
            if(c==Card.Boost)Check(d.Liver==1,"boost");
        }
        var seen=new HashSet<Trick>();
        var art=new HashSet<int>();var gifts=new HashSet<Card>();
        for(int seed=0; seed<10000; seed++){
            var book=new Souls();
            for(int j=0;j<7;j++)book.Rank[j]=1;
            var d=new Duel(new Random(seed),20,120,new Progression("challenge"),36,seed%5,book);
            Set(d,"GuestLimit",100);
            for(int i=0;i<3;i++){
                for(int s=0;s<3;s++)art.Add(d.At(s).Id);
                d.Lock();d.Drink(0,out _);
                if(d.VisibleBottle(0).Gift!=Card.None){
                    Check(d.Hand.Last()==d.VisibleBottle(0).Gift,"special grants matching card");
                    gifts.Add(d.Hand.Last());
                }
                d.Next();
            }
            Check(d.Phase==Stage.Rule && d.Progress==0,"three guest glasses in a visit");
            seen.Add(d.Pending.Kind);d.Accept();
            for(int s=0;s<3;s++)art.Add(d.At(s).Id);
        }
        Check(seen.Count==15 && art.Count==12 && gifts.Count==7,$"all reachable {seen.Count} {art.Count} {gifts.Count}");
        Console.WriteLine("PASS 15 proposals, 12 bottles, 7 special gifts, 10 playable tricks, 10000 seeded deals.");
    }
}
