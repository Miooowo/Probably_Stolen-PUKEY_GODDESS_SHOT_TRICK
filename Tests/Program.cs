using System;
using System.Linq;
using SaturdayTrick;

partial class Program
{
    static int checks;
    static void Check(bool passed, string message)
    {
        checks++;
        if (!passed) throw new Exception(message);
    }

    private sealed class Fixed : Random
    {
        readonly int mix;
        public Fixed(int mix) => this.mix = mix;
        public override int Next(int limit) => limit == 100 ? mix : 0;
    }

    static Duel Make(Random random, string mode="normal", int xp=0, int step=0) => new Duel(random, 20, new Progression(mode),xp,step);

    static int Main()
    {
        try { Run(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void Run()
    {
        foreach (float dt in new[]{1/144f,1/60f,1/25f,.2f,2f})
        {
            var jump = new Jump();
            foreach (int target in new[]{1,10,19,28,37,0,9,0})
            {
                int start = jump.Value;
                jump.Set(target,.075f);
                jump.Step(.05f);
                Check(jump.Value == start && jump.Opacity == 0, "stagger");
                Check(jump.Delta == target-start, "signed delta");
                for (int i=0;jump.Active && i<300;i++)
                {
                    int old = jump.Value;
                    jump.Step(dt);
                    Check(start<target ? jump.Value>=old && jump.Value<=target :
                        jump.Value<=old && jump.Value>=target,"direction");
                    Check(jump.Pulse>=0 && jump.Pulse<=1 && jump.Opacity>=0 && jump.Opacity<=1,"jump limits");
                }
                Check(!jump.Active && jump.Value==target && jump.Opacity==0 && jump.Pulse==0,"settled");
            }
        }
        var repeat = new Jump();
        repeat.Set(9,0);repeat.Step(.17f);repeat.Set(9,0);repeat.Step(1);
        Check(repeat.Value==9 && !repeat.Active,"no restart on duplicate");
        repeat.Set(18,0);repeat.Step(.02f);repeat.Set(0,0);repeat.Step(2);
        Check(repeat.Value==0 && repeat.Delta==-18,"early rematch");
        foreach (Art icon in Enum.GetValues<Art>())
        {
            int[,] img = Glassware.Paint(icon);
            Check(img.Length==2304 && img.Cast<int>().Any(p=>p>=0),"counter artwork");
        }
        int[] days = Enumerable.Range(0, 1000).Where(d => Duel.Due(d,-1,false)).ToArray();
        Check(days[0] == 6 && days[1] == 13 && days[2] == 20 && days.Length == 142, "Saturday");
        foreach (int d in days)
        {
            Check(!Duel.Due(d,d,false) && !Duel.Due(d,-1,true), "double visit");
            Check(Duel.Due(d,d-7,false), "weekly reset");
        }
        var counts = new int[4];
        foreach (var roll in Enumerable.Range(0,100)) counts[Duel.MixFor(roll)]++;
        Check(counts.SequenceEqual(new[]{5,45,45,5}), "distribution");
        var first = Make(new Fixed(91));
        Check(first.Change(-20,out var value) && value == 0, "free for negative balance");
        Check(!first.Change(19,out value) && value == 0 && first.Changes == 1, "too little cash");
        Check(first.Change(20,out value) && value == -20 && first.Net == -20, "exact funds");
        Check(first.Leave() && !first.Lock(out _) && !first.Leave(), "decline");
        Check(Make(new Fixed(25)).ChangePrice == 0, "new visit");
        var modes = new[]{"cozy","normal","hard","challenge","custom"};
        int[] caps={3,6,9,12,6}, maxima={1237,1372,1934,2128,1372};
        for(int i=0;i<modes.Length;i++){
            var p=new Progression(modes[i]);
            Check(p.GuestCap(0)==caps[i]&&p.MaxXP==maxima[i]&&p.LevelAt(p.MaxXP)==20,"progress");
            for(int j=2;j<=20;j++)
                Check(p.LevelAt(p.Threshold(j)-1)==j-1 && p.LevelAt(p.Threshold(j))==j,"threshold");
        }
        var chatter=new FemmeVoice(new Random(810));
        int pools=0,lines=0;
        var all=new System.Collections.Generic.HashSet<string>();
        foreach(var f in typeof(FemmeLines).GetFields(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)){
            var items=f.GetValue(null) as string[] ?? new[]{(string)f.GetValue(null)};
            foreach(string s in items){
                Check(s.Length>0 && s.Length<=50 && s.Split('\n').Length<=2,"length "+s);
                Check(!s.Contains("信用点")&&!s.Contains("经验")&&!s.Contains("上限")&&!s.Contains("筹码"),"no accounting");
                Check(all.Add(s),"no duplicate "+s);
                lines++;
            }
            if(items.Length<2)continue;
            pools++;
            string prior=null;
            for(int n=0;n<10;n++){
                var cycle=new System.Collections.Generic.HashSet<string>();
                foreach(string _ in items){
                    string s=chatter.Draw(items);
                    Check(cycle.Add(s)&&s!=prior,"shuffle bag");
                    prior=s;
                }
            }
        }
        var repeatSlot=Make(new Fixed(90),"normal",0,10);
        chatter.Arrive(repeatSlot,false,true);
        for(int i=1;i<=3;i++){
            repeatSlot.Lock(out _); repeatSlot.Drink(1,out _);
            var line=chatter.React(repeatSlot,false);
            if(i==3)Check(line.Contains("中间"),"third consecutive pick of middle cup");
            TrimHand(repeatSlot);repeatSlot.Next();
        }
        var firstDefeat = Make(new Fixed(99),"cozy");
        chatter.Arrive(firstDefeat,false,false);firstDefeat.Lock(out _);firstDefeat.Drink(1,out _);
        Check(FemmeLines.OneGlass.Contains(chatter.React(firstDefeat,false)),"first glass");
        var alternate=Make(new Fixed(90));
        chatter.Arrive(alternate,false,false);
        var oldRack = alternate.RackKey;
        Check(alternate.Change(0,out _) && FemmeLines.Same.Contains(chatter.Swap(alternate,oldRack)),"identical deal");
        var mild=Make(new Fixed(90));
        for(int i=1;i<=3;i++){
            Check(mild.Lock(out value)&&value==6&&mild.Drink(1,out value),"mild");
            Check(mild.Player==i && mild.Guest==i && mild.Progress==i && value==0,"mild score");
            TrimHand(mild);Check(mild.Next(),"advance to proposal");
        }
        Check(mild.Phase==Stage.Rule && mild.Pending.Kind==Trick.Double && mild.Progress==0,"third cup");
        Check(!mild.Lock(out _)&&!mild.Drink(1,out value)&&!mild.Next()&&!mild.Change(500,out value),"no jumping the queue");
        Check(!mild.Reroll(99,out value) && value==0 && mild.Net==18+20,"insufficient");
        Check(mild.Reroll(100,out value)&&value==-100&&mild.Pending.Kind==Trick.Water,"fee");
        Check(mild.Accept()&&!mild.Accept()&&!mild.Reroll(1000,out value)&&mild.Reward==0,"water preview");
        Check(mild.Lock(out _)&&mild.Drink(1,out value)&&value==0&&mild.Guest==0&&mild.Player==0&&mild.PendingXP==3,"water");
        var tie=Make(new Fixed(99),"challenge",30);
        for(int i=1;i<=3;i++){
            Check(tie.Lock(out value)&&value==30&&tie.Drink(2,out value)&&value==(i==3?60:0),"all strong");
            if(i<3){TrimHand(tie);tie.Next();}
        }
        Check(tie.Phase==Stage.Tie&&tie.Wins==0&&tie.LastBonus==60&&tie.Net==150&&tie.PlayerLimit==15&&tie.LevelUp,"simultaneous");
        Check(!tie.Next()&&!tie.Leave()&&tie.XP==45,"terminal");
        Check(chatter.React(tie,false).Contains("再来") && tie.Rematch() && !tie.Rematch() &&
            tie.Round==1 && tie.Player==0 && tie.Guest==0 && tie.Net==150 && tie.XP==45 &&
            tie.PlayerLimit==16 && !tie.Leave(),"single rematch, keep XP and balance");
        RegressionProperties();
        CheckMechanics();
        CheckSouls();
        var upgrade=Make(new Fixed(99),"cozy",26);
        upgrade.Lock(out _);upgrade.Drink(1,out _);
        Check(upgrade.LevelUp&&upgrade.PlayerLimit==16&&FemmeLines.Stronger.Contains(chatter.React(upgrade,false)),"level up reaction");
        int win=0,loss=0,ties=0;
        var random=new Random(1982);
        var spoken=new System.Collections.Generic.HashSet<string>();
        for(int n=0;n<10000;n++){
            int balance=20;
            var d=Make(random,modes[n%5],n%1300,n%12);
            spoken.Add(chatter.Arrive(d,false,n>0));
            while(true){
                if(d.Phase==Stage.Rule){
                    var old=d.Pending;
                    Check(old.Min<=d.Tier && old.Max>=d.Tier,"tier");
                    if(random.Next(2)==0 && balance>=d.RulePrice){
                        Check(d.Reroll(balance,out value)&&d.Pending!=old,"paid switch");
                        balance+=value;
                    }
                    Check(d.Accept() && d.Phase==Stage.Bottles,"accept rule");
                }
                if(d.Round==1||random.Next(5)==0){
                    var before=d.Changes;
                    var fee=d.ChangePrice;
                    int old=d.RackKey;
                    var ok=d.Change(balance,out value);
                    Check(ok==(balance>=fee)&&value==(ok?-fee:0),"fee");
                    Check(d.Changes==before+(ok?1:0),"changes");
                    balance+=value;
                    if(ok) spoken.Add(chatter.Swap(d,old));
                }
                Check(!d.Drink(0,out value)&&value==0&&!d.Next(),"cannot skip");
                Check(d.Lock(out value) && value==d.Reward,"pay rack on confirmation");
                balance+=value;
                Check(!d.Lock(out value) && value==0 && balance==d.Net+20 && !d.Change(balance,out value)&&!d.Leave(),"locked");
                spoken.Add(chatter.Pour(d));
                Check(!d.Drink(-1,out value)&&!d.Drink(3,out value),"out of range");
                Check(d.StrengthAt(1)==0&&d.Drink(random.Next(3),out value),"choose");
                Check(d.MyCup!=d.HerCup&&Enumerable.Range(0,3).Count(x=>d.VisibleBottle(x).Strong)==d.StrongCount,"shuffle");
                balance+=value;
                Check(balance==d.Net+20&&!d.Drink(0,out value)&&value==0,"idempotent");
                Check(d.Round<=200&&d.ChangePrice==(d.Changes==0?0:20*d.Factor),"round cap");
                string said=chatter.React(d,false);spoken.Add(said);
                if(d.Phase==Stage.Tie){
                    ties++;
                    Check(d.Draws.Count==0 && d.Guest>=d.GuestLimit && d.Player>=d.PlayerLimit &&
                        d.LastBonus==(d.Player+d.Guest)*2*d.Factor && d.Rematch() && d.Net+20==balance,"tie with free rematch");
                    continue;
                }
                if(d.Phase==Stage.Perdition){
                    loss++;
                    Check(FemmeLines.Yours.Contains(said),"solo");
                    break;
                }
                if(d.Phase==Stage.Win){
                    win++;
                    Check(!d.Next() && !d.Lock(out _) && d.Leave(),"only one duel");
                    spoken.Add(chatter.Leave(d,false));break;
                }
                int previousDrink=d.Player;
                balance+=TrimHand(d);Check(d.Next(),"next round");
                Check(d.Player==previousDrink,"keep current intoxication");
                spoken.Add(chatter.Continue(d));
            }
        }
        Check(win>0&&loss>0&&ties>0,"all results reached");
        Console.WriteLine($"PASS {checks} assertions | 10000 visits | {win} guest defeats, {loss} losses, {ties} free rematches | {pools} pools {lines} written entries; {spoken.Count} distinct lines exercised in the simulation.");
    }
}
