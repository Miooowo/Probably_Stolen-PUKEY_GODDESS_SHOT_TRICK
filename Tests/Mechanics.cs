using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using SaturdayTrick;
partial class Program
{
    // Seed rare combinations without adding a test hook to the shipped assembly.
    static void Set(Duel d,string k,object v) => typeof(Duel).GetProperty(k).SetValue(d,v);
    static CardHand HandOf(Duel d) => (CardHand)d.Hand;
    static Duel Prepared(Trick kind, int mix=99, int step=6, int guest=10, Card card=Card.Inspect)
    {
        var d=Make(new Fixed(mix),"normal",0,step);
        HandOf(d).Add(card);
        Set(d,"Guest",guest);
        Set(d,"Phase",Stage.Rule);
        Set(d,"Pending",Proposal.List.Single(p=>p.Kind==kind));
        Check(d.Guest==guest && d.Active==null && d.Accept() && d.Current==kind,"accept "+kind);
        return d;
    }
    static int TrimHand(Duel d)
    {
        int credits=0;
        while(d.Excess>0){
            Check(!d.Next() && d.Discard(d.Hand.Count-1,out int paid) && paid==20,"mandatory discard pays once");
            credits+=20;
        }
        return credits;
    }
    static void CheckGateAndLiver()
    {
        var oldSave=Make(new Fixed(99),"normal",1300,10);
        var bless=Prepared(Trick.Blessing,99,8,0,Card.Pair);
        Set(bless,"Player",2);
        HandOf(bless).Add(Card.Liver,3);
        HandOf(bless).Add(Card.Liver,3);
        Check(bless.Lock(out _) && bless.Use(0,0,0,out _) && bless.Drink(0,out _) && bless.Drink(1,out _),
            "5/5/5 with Double Shot and two -3 Livers");
        var book=new Souls{Night=1};
        book.Rank[Souls.Silver]=book.Rank[Souls.Gold]=1;
        for(int i=0;i<7;i++)book.Rank[i]=4;
        book.Rank[4]=1;
        int missing=0;
        var random=new Random(7312);
        for(int i=0;i<1000;i++)
            if(!book.Draw(random,8,2).Contains(4))missing++;
        var draw=typeof(Duel).GetMethod("DrawRule",BindingFlags.NonPublic|BindingFlags.Instance);
        int leaked=0;
        for(int step=0;step<9;step++){
            var model=Make(random,"normal",1300,step);
            Set(model,"Guest",3);
            for(int i=0;i<1000;i++){
                var kind=((Proposal)draw.Invoke(model,null)).Kind;
                if(kind==Trick.Astar || kind==Trick.Blessing)leaked++;
            }
        }
        Console.WriteLine($"Gate: {oldSave.GuestLimit} stage {oldSave.Story}, early rare proposals {leaked}/9000, skipped only sin upgrade {missing}/1000, 5/5/5 player {bless.Player}/{bless.PlayerLimit}, guest {bless.Guest}, XP {bless.PendingXP}");
        Check(bless.Player==2 && bless.Guest==5 && bless.PlayerLimit==5 && bless.PendingXP==10,
            "compare effective intoxication after Livers while preserving drinking XP");
        Check(oldSave.GuestLimit==78 && oldSave.Story==3,"no stage four by wins alone");
        Check(leaked==0,"no Astar or Blessing at story 1-3");
        Check(missing==0,"offer the last available sin upgrade before temporary buffs");

        foreach(string mode in new[]{"cozy","normal","hard","challenge","custom"})
        {
            var rules=new Progression(mode);
            var souls=new Souls{KissVictory=true};
            Duel StageAt(int wins)=>new Duel(new Fixed(99),20,rules,0,wins,souls);
            foreach(int n in new[]{8,9,10,11,12,23})
            {
                var d=StageAt(n);
                Set(d,"Guest",d.GuestLimit-5);
                Check(d.Story==3 && d.GuestLimit==rules.GuestCap(8) && d.Lock(out _) && d.Drink(0,out _) &&
                    d.Phase==Stage.Win && d.NextGuestLimit==rules.GuestCap(8),"unclaimed fragment locks "+mode);
            }
            souls.Rank[Souls.ThirdKey]=1;
            souls.ThirdKeyWins=23;
            for(int i=0;i<4;i++)
            {
                var d=StageAt(23+i);
                Check(d.Story==(i<3?4:5) && d.GuestLimit==rules.GuestCap(9+i),"delayed unlock "+mode);
            }
            souls.ThirdKeyWins=7;
            Check(StageAt(7).Story==3 && StageAt(8).GuestLimit==rules.GuestCap(8) &&
                StageAt(9).Story==4 && StageAt(9).GuestLimit==rules.GuestCap(9),"early key keeps progression "+mode);
        }
        foreach(int wins in new[]{9,10,11,12})
        {
            int astar=0,blessing=0;
            for(int roll=0;roll<100;roll++)
            {
                var souls=new Souls();
                souls.Rank[Souls.ThirdKey]=1;
                var d=new Duel(new Fixed(roll),20,new Progression("normal"),0,wins,souls);
                Set(d,"Guest",4);
                var rule=(Proposal)draw.Invoke(d,null);
                if(rule.Kind==Trick.Astar)astar++;
                if(rule.Kind==Trick.Blessing)blessing++;
                Set(d,"Pending",rule);
                Set(d,"Phase",Stage.Rule);
                Check(d.Reroll(1000,out _) && rule!=d.Pending,"no duplicate on reroll");
                if(rule.Kind==Trick.Astar || rule.Kind==Trick.Blessing)
                    Check(d.Pending.Kind!=Trick.Astar && d.Pending.Kind!=Trick.Blessing,"unused rare slot goes to regular pool");
            }
            int expected=wins==12?0:2;
            Check(astar==expected && blessing==expected,"two percent each at stage four only");
        }
        var liver=Prepared(Trick.Blessing,99,8,0,Card.Pair);
        Set(liver,"Player",2);
        HandOf(liver).Add(Card.Liver,2);
        Check(liver.Lock(out _) && liver.Use(0,0,0,out _) && liver.Drink(0,out _) && liver.Drink(2,out _) &&
            liver.Player==8 && liver.PlayerLimit==15,"two adjusted threes still beat five");
        var same=Prepared(Trick.Blessing,99,8,0);
        Check(same.Lock(out _) && same.Drink(0,out _) && same.PlayerLimit==5 && same.Phase==Stage.Perdition,
            "equal pours fail before the result is resolved");
        var hangover=Prepared(Trick.Blessing,99,8,0,Card.Drunk);
        Check(hangover.Lock(out _) && hangover.Drink(0,out _) && hangover.Player==6 && hangover.PlayerLimit==15,
            "positive passive beats five");
        var clock=Prepared(Trick.Blessing,99,8,0,Card.Clock);
        clock.Powers.Rank[1]=4;
        Set(clock,"Player",46);Set(clock,"PlayerLimit",65);
        HandOf(clock).Add(Card.Drunk);
        Check(clock.Lock(out _) && clock.Use(0,0,0,out _) && clock.Drink(0,out _) &&
            clock.Guest==10 && clock.PlayerLimit==5,"count both of Femme's drinks");
        var card=Make(random);
        card.Powers.Rank[4]=3;
        Set(card,"Player",10);
        Check(card.Power(Card.Bless)==1 && card.CardLabel(Card.Bless).Contains("Lv.1/3"),"active versus unlocked rank");
        Set(card,"Player",34);
        Check(card.Power(Card.Bless)==3 && !card.CardLabel(Card.Bless).Contains("/3"),"unlocked power reached");
        Console.WriteLine("PASS 5 difficulty profiles, early and late fragment, 2/100 per rare trick only at stage 4, Liver, Hangover, equality and two guest drinks.");
    }

    static void CheckBalance()
    {
        CheckGateAndLiver();
        var cap=Prepared(Trick.Triple,99,6,0,Card.Bless);
        Set(cap,"Player",46);Set(cap,"PlayerLimit",200);
        cap.Powers.Rank[4]=4;
        HandOf(cap).Add(Card.Bless);
        Check(cap.Lock(out _) && cap.Use(0,1,0,out _) && cap.StrengthAt(1)==75 &&
            cap.Use(0,1,0,out _) && cap.StrengthAt(1)==99 && cap.CupFormula(1).EndsWith("99") &&
            cap.Drink(1,out _) && cap.Player==145 && cap.Guest==15 && cap.PendingXP==99,
            "cap only the final glass, not cumulative buzz or limit");
        var pair=Prepared(Trick.Triple,99,6,0,Card.Bless);
        Set(pair,"Player",46);Set(pair,"PlayerLimit",300);
        pair.Powers.Rank[4]=4;
        for(int i=0;i<3;i++)HandOf(pair).Add(Card.Bless);
        HandOf(pair).Add(Card.Pair);
        pair.Lock(out _);
        for(int i=0;i<4;i++)Check(pair.Use(0,i/2,0,out _),"stack blessing");
        Check(pair.Use(0,0,0,out _) && pair.Drink(0,out _) && pair.Drink(1,out _) &&
            pair.Player==244 && pair.PendingXP==198,"two 99 glasses resolve individually");
        var test=Make(new Fixed(99));
        var h=HandOf(test);
        h.Add(Card.Inspect);h.Add(Card.Cool);h.Add(Card.Cool);h.Add(Card.Pair);
        var weights=test.BasicWeights();
        Check(Math.Abs(weights.cool-4.9)<1e-8 && weights.pair==14,"per-copy weights");
        for(int rank=1;rank<=4;rank++){
            var d=Prepared(Trick.Sudden,99,6,0,Card.Cool);
            d.Powers.Rank[Souls.Lost]=rank-1;
            Set(d,"Player",45);
            Check(d.Lock(out _) && d.Use(0,0,0,out _) && d.Player==45-(rank==4?10:8) &&
                d.PlayerLimit==15-Math.Max(0,3-rank),"cool rank "+rank);
            Set(d,"Guest",d.GuestLimit-5);
            Check(d.Drink(0,out _) && d.Phase==Stage.Tie && d.Rematch() && d.PlayerLimit==d.BaseLimit,
                "temporary penalty clears on restart");
        }
        foreach(int id in new[]{50,60,70,80,90,100,110}){
            var d=Prepared(Trick.Triple,99,6,0,Card.Bless);
            d.Powers.Rank[4]=4;
            Set(d,"Player",46);Set(d,"PlayerLimit",250);
            var bottle=Bottle.Get(id);
            d.Lock(out _);
            var cups=(Bottle[])typeof(Duel).GetField("cups",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(d);
            cups[0]=bottle; cups[1]=Bottle.Get(50);
            Check(d.Use(0,0,0,out _) && d.Drink(0,out _) && d.Draws.Count==2 &&
                d.Draws[1]==bottle.Gift && d.DrawSource(1).Contains(bottle.Name) &&
                d.DrawSource(0)==Loc.T("随机基础牌") && d.AlcoholCover==(id<=70?1:4),"actual drink identity "+id);
        }
        var mammon=Prepared(Trick.Triple,99,6,0,Card.Bless);
        Set(mammon,"Player",46);Set(mammon,"PlayerLimit",200);
        mammon.Powers.Rank[4]=4;
        HandOf(mammon).Add(Card.Bless);
        Check(mammon.Lock(out _),"Mammon pour");
        var tray=(Bottle[])typeof(Duel).GetField("cups",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(mammon);
        tray[0]=Bottle.Get(90);
        Check(mammon.Use(0,0,0,out _) && mammon.Use(0,0,0,out _) && mammon.StrengthAt(0)==99 &&
            mammon.Drink(0,out _) && mammon.Draws.SequenceEqual(new[]{Card.Cool,Card.Bless}) &&
            mammon.DrawSource(1).Contains(Bottle.Get(90).Name) && mammon.AlcoholCover==4,
            "99 Mammon: random ice pick plus guaranteed blessing, original alcohol tier");
        var a=Make(new Fixed(99),"normal",0,6);
        a.EnableAddiction(0);
        Check(a.PlayerLimit==25,"starting addiction cap");
        for(int i=0;i<4;i++){
            if(i!=0){
                TrimHand(a);Check(a.Next(),"new drinks");
                if(a.Phase==Stage.Rule){
                    Set(a,"Pending",Proposal.List.Single(x=>x.Kind==Trick.Sudden));
                    a.Accept();
                }
            }
            Check(a.Lock(out _) && a.Drink(0,out _) && a.AlcoholCover==4,"strong drink");
        }
        Check(a.Player==20 && a.PendingXP==23 && a.XPFraction==0,"fractional bonus over four shots");
        Console.WriteLine("PASS 99 per glass, 198 pair, 7 gifts and sources, 4 Cool ranks, weighted duplicates, addiction +10 and +15%.");
    }

    static void CheckMechanics()
    {
        CheckBalance();
        var rounds=Make(new Fixed(90));
        Check(rounds.Change(0,out _) && rounds.Lock(out _) && rounds.Drink(1,out _) && rounds.Next()
            && rounds.ChangePrice==0 && rounds.Change(0,out _) && rounds.ChangePrice==20,
            "refresh free bottle swap every round");
        var levels=new Progression("normal");
        for(int level=1;level<=20;level++){
            var model=new Duel(new Random(level),20,levels,levels.Threshold(level),0);
            Check(model.Level==level && model.Hand.Count==(level<6?0:level<15?1:2),"opening hand "+level);
            int cap=new[]{2,3,3,3,3,4,4,4,4,4,5,5,5,5,5,6,6,6,6,7}[level-1];
            Check(model.HandLimit==cap,"capacity "+level);
            model.Powers.Rank[Souls.Silver]=model.Powers.Rank[Souls.Gold]=1;
            Check(model.HandLimit==cap+2,"keys "+level);
        }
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
            Check(d.Reward==6*f&&d.LastBonus==0 && d.Lock(out v) && v==6*f && d.Drink(0,out v) &&
                v==0 && d.Progress==f && d.Player==f && d.Guest==10+f,"multiplier once");
            TrimHand(d);d.Next();
            Check(d.ChangePrice==0,"free again after multiplier");
            if(f==2){d.Lock(out _);d.Drink(1,out _);TrimHand(d);d.Next();}
            Check(d.Phase==Stage.Rule&&d.RulePrice==d.Pending.Price && d.Current==Trick.None,"expired multiplier");
        }
        var spirit=Prepared(Trick.Spirit);
        Check(spirit.At(1).Id==40 && spirit.Points==27,"Spirit");
        var astar=Prepared(Trick.Astar,99,6,11);
        Check(astar.Guest==5&&astar.At(0).Id==120&&astar.At(0).Degree==5&&astar.Change(0,out _)&&astar.Guest==5,"one-time halving");
        Check(Prepared(Trick.Sudden,91).StrongCount==3,"strong only");
        var final=Prepared(Trick.Final,1);
        Check(final.At(0).Id==40&&final.At(1).Id==30&&final.At(2).Id==30&&final.Reward==4,"final mix");
        var decree=Prepared(Trick.Decree);
        decree.Lock(out _);decree.Drink(0,out _);
        Check(decree.Guest==5,"reverse guest");
        var last=Prepared(Trick.Last,99,6,65);
        last.Lock(out _);last.Drink(1,out _);
        Check(last.Guest==60 && last.LastBonus==0,"limit recovery");
        var kill=Prepared(Trick.Last,99,6,65,Card.Bless);
        HandOf(kill).Add(Card.Bless);kill.Lock(out _);kill.Powers.Rank[4]=1;
        Set(kill,"Player",10);Set(kill,"PlayerLimit",30);
        Check(kill.Use(0,1,0,out _)&&kill.Use(0,1,0,out _)&&kill.Drink(0,out _) && kill.Phase==Stage.Win,"overkill");
        var bless=Prepared(Trick.Blessing);
        bless.Lock(out _);bless.Drink(0,out _);
        Check(bless.PlayerLimit==5&&bless.Phase==Stage.Perdition,"cap penalty");
        var chaos=Prepared(Trick.Chaos,99,6,1,Card.Clock);
        Check(chaos.Hand[0]==Card.Inspect,"chaos");
        var expired=Prepared(Trick.Fog);
        Check(expired.Lock(out _) && expired.Drink(1,out _) && expired.Next() &&
              expired.Current==Trick.None && expired.Minimum==0,"fog expires after one round");
        var sudden=Prepared(Trick.Sudden,91);
        Check(sudden.Lock(out _) && sudden.Drink(1,out _) && sudden.Next() &&
              sudden.Current==Trick.None && sudden.StrongCount==0,"mild bottles return");
        var discard=Prepared(Trick.Hangover);
        Check(!discard.Discard(0,out int reward) && reward==0 && discard.Hand.Count==1 &&
            discard.Lock(out _) && !discard.Discard(0,out reward) && reward==0 && discard.Net==discard.Reward,
            "no voluntary discard before or after pouring");
        var pair=Prepared(Trick.Sudden,99,6,0,Card.Pair);
        Set(pair,"Player",2);
        HandOf(pair).Add(Card.Inspect);
        Check(pair.Lock(out _) && pair.Use(0,0,0,out _),"double special setup");
        var cups=(Bottle[])typeof(Duel).GetField("cups",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(pair);
        cups[2]=Bottle.Get(50); cups[0]=Bottle.Get(60);
        Check(pair.Drink(2,out _) && pair.Draws.Count==0 && pair.Drink(0,out _) &&
            pair.Draws.SequenceEqual(new[]{Card.Cool,Card.Heaven,Card.Inspect,Card.Clock}) &&
            pair.Hand.Count==5 && pair.Excess==3,"both basic and special, in cup order");
        int net=pair.Net;
        Check(pair.Discard(3,out int paid) && paid==20 && pair.Discard(1,out paid) && paid==20 &&
            !pair.Next() && pair.Discard(0,out paid) && paid==20 && pair.Net==net+60 &&
            pair.Hand.SequenceEqual(new[]{Card.Heaven,Card.Clock}) && pair.Next() && pair.Draws.Count==0,
            "choose old or new, keep both specials");
        Console.WriteLine("PASS levels 1-20, both keys, two special cups, 4 draws, 3 chosen discards +60.");
        var full=Prepared(Trick.Sudden);
        HandOf(full).Add(Card.Cool);
        Check(full.Powers.HandSize==2,"two initial hand slots");
        Check(full.Lock(out _) && full.Drink(0,out _) && full.Hand[0]==Card.Inspect &&
              full.Excess==1 && !full.Next() && full.Hand.Count==3 && full.Draws.Count==1,"full hand never evicts");
        Check(full.Discard(1,out int payout) && payout==20 && !full.Discard(1,out payout) && payout==0 && full.Hand[0]==Card.Inspect && full.Hand.Count==2 &&
              full.Hand[1]==full.Draws[0] && full.Excess==0,"replace chosen card");
        Check(!full.VisitMirror(true),"cannot enter mirror during reveal");
        full.Powers.Rank[0]=1;
        Check(!full.VisitMirror(true),"soul alone cannot unlock a mirror");
        var rolls=Enumerable.Range(0,100).Select(Duel.BasicReward).ToArray();
        Check(rolls.Count(c=>c==Card.Inspect)==70 && rolls.Count(c=>c==Card.Cool)==10 &&
              rolls.Count(c=>c==Card.Pair)==20,"basic reward distribution");
        var fog=Prepared(Trick.Fog);
        fog.Lock(out _);Check(!fog.Usable(0,100),"fog");
        Set(fog,"Player",20);Check(!fog.Usable(0,100),"fog plus base");
        Set(fog,"Player",21);Check(fog.Usable(0,100),"fog threshold");
        var limit=Prepared(Trick.Limit);
        HandOf(limit).Add(Card.Kiss);limit.Powers.Rank[2]=1;limit.Lock(out _);Set(limit,"Player",12);
        Check(limit.Usable(0,100)&&!limit.Usable(1,100),"limit");
        var hang=Prepared(Trick.Hangover);
        hang.Lock(out _);Check(!hang.Usable(0,100)&&hang.Drink(0,out _)&&hang.Player==6&&hang.Hand.Contains(Card.Drunk),"hangover first round");
        Check(HandOf(hang).Turns(0)==1 && hang.Next() && hang.Lock(out _) && hang.Drink(1,out _) &&
            hang.Player==12 && !hang.Hand.Contains(Card.Drunk),"hangover affects exactly two rounds");
        var liver=Prepared(Trick.Sudden,99,6,0,Card.Boost);
        var cards=HandOf(liver);
        liver.Powers.Rank[6]=2;
        Set(liver,"Player",14);
        Set(liver,"PlayerLimit",80);
        cards.Add(Card.Pair);
        Check(liver.Lock(out _) && liver.Use(0,0,0,out _) && liver.Use(0,0,0,out _) && liver.Drink(0,out _) &&
            liver.Drink(1,out _) && liver.Player==24 && cards.PerCup==-4 &&
            liver.Draws.Count(c=>c==Card.Liver)==2 && liver.Excess==2,"two drinks grant two fresh rank 2 livers");
        Check(liver.Discard(1,out int price) && price==20 && cards.PerCup==-2 && liver.Discard(0,out price) &&
            price==20 && cards[1]==Card.Liver && cards.Turns(1)==2 && !liver.Discard(1,out price) && price==0,
            "discard removes only that slot, no payout at capacity");
        Check(liver.Next() && liver.Lock(out _) && !liver.Usable(1,100) && liver.Drink(0,out _) &&
            liver.Player==27 && cards.Turns(1)==1 && TrimHand(liver)==40,"liver round one, two draws from bourbon");
        Check(liver.Next() && liver.Lock(out _) && liver.Drink(0,out _) && liver.Player==30 && cards.PerCup==0 &&
            !liver.Hand.Contains(Card.Liver) && liver.Excess==1,"liver expires after second round before refill");
        var mixed=Prepared(Trick.Sudden,99,6,0,Card.Pair);
        Set(mixed,"Player",2);
        HandOf(mixed).Add(Card.Drunk);
        Check(mixed.Lock(out _) && mixed.Use(0,0,0,out _) && mixed.Drink(0,out _) && mixed.Drink(1,out _) &&
            mixed.Player==14 && mixed.Discard(0,out price) && price==20 && HandOf(mixed).PerCup==0,
            "hangover per cup, discard cancels second round");
        var slots=new CardHand();
        slots.Add(Card.Liver,3);
        slots.FinishRound();
        slots.Add(Card.Liver,2);
        slots.FinishRound();
        Check(slots.Count==1 && slots.Turns(0)==1 && slots.PerCup==-2,"independent durations for identical cards");
        Console.WriteLine("PASS passive hand slots, paired drinks, overflow payout, independent two-round expiry.");
        var tax=Prepared(Trick.Tax);tax.Lock(out _);Set(tax,"Player",1);
        Check(!tax.Use(0,0,9,out _)&&!tax.Use(0,4,50,out _)&&tax.Net==tax.Reward,"tax no money/invalid");
        Check(tax.Use(0,0,10,out int delta)&&delta==-10 && tax.Net==tax.Reward-10 && tax.Visible(0)&&!tax.Visible(1),"tax and inspect");
        foreach(var c in Enum.GetValues<Card>().Where(c=>!Tricks.Passive(c)&&c!=Card.None)){
            var d=Prepared(Trick.Sudden,99,6,0,c);
            for(int j=0;j<7;j++)d.Powers.Rank[j]=1;
            int before=d.Need(c);
            Set(d,"Player",before);
            d.Lock(out _);Check(d.Use(0,0,0,out _),"use "+c);
            if(c==Card.Heaven)
            {
                bool start=d.Heads;
                for(int tick=0;tick<3;tick++)d.AdvanceCoin(.1f);
                Check(d.Heads==start,"first face still readable at 300ms");
                d.AdvanceCoin(.03f);
                Check(d.Heads!=start,"first flip after 320ms");
                d.Heads=start;
                Check(!d.Drink(0,out _)&&d.StopCoin()&&!d.StopCoin(),"stop coin");
            }
            if(c==Card.Clock || c==Card.Bless)Set(d,"PlayerLimit",25);
            if(c==Card.Clock)typeof(Duel).GetField("twice",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(d,true);
            Check(d.Drink(0,out _),"play "+c);
            if(c==Card.Pair)Check(d.Phase==Stage.Cups && !d.Drink(0,out _) && d.Drink(1,out _) &&
                d.Draws.Count==2 && d.Player==12 && d.HerCup==2 && d.Guest==5,"two distinct glasses");
            if(c==Card.Cool)Check(d.Player==5 && d.PlayerLimit==13,"cool");
            if(c==Card.Heaven)Check(d.StrengthAt(0)==-3&&d.Player==0,"heaven");
            if(c==Card.Smash)Check(d.Draws.Count==0&&d.Player==before&&d.Guest==5&&d.PendingXP==0,"smash");
            if(c==Card.Kiss)Check(d.Player==before&&d.Guest==10&&d.Hand.Count==0,"kiss");
            if(c==Card.Clock)Check(d.ExtraCup==2&&d.Progress==2&&d.Guest==10,"clock");
            if(c==Card.Bless)Check(d.Player==before+10,"double");
            if(c==Card.Reset)Check(d.Hand.Count==2,"reset");
            if(c==Card.Boost)Check(d.Hand.Last()==Card.Liver && HandOf(d).PerCup==-1,"boost");
        }
        var seen=new HashSet<Trick>();
        var art=new HashSet<int>();var gifts=new HashSet<Card>();
        for(int seed=0; seed<10000; seed++){
            var book=new Souls();
            for(int j=0;j<7;j++)book.Rank[j]=1;
            int step=seed%12;
            if(step>=9)book.Rank[Souls.ThirdKey]=1;
            var d=new Duel(new Random(seed),20,new Progression("challenge"),36,step,book);
            Set(d,"GuestLimit",100);
            Set(d,"PlayerLimit",100);
            for(int i=0;i<3;i++){
                for(int s=0;s<3;s++)art.Add(d.At(s).Id);
                d.Lock(out _);d.Drink(0,out _);
                if(d.VisibleBottle(0).Gift!=Card.None){
                    Check(d.Draws.Count==2 && d.Draws.Last()==d.VisibleBottle(0).Gift &&
                          d.Hand.Contains(d.Draws.Last()),"special grants matching card");
                    gifts.Add(d.Draws.Last());
                }
                TrimHand(d);d.Next();
            }
            Check(d.Phase==Stage.Rule && d.Progress==0,"three guest glasses in a visit");
            seen.Add(d.Pending.Kind);d.Accept();
            for(int s=0;s<3;s++)art.Add(d.At(s).Id);
        }
        Check(seen.Count==15 && art.Count==12 && gifts.Count==7,$"all reachable {seen.Count} {art.Count} {gifts.Count}");
        Console.WriteLine("PASS 15 proposals, 12 bottles, 7 special gifts, 10 playable tricks, 10000 seeded deals.");
    }
}
