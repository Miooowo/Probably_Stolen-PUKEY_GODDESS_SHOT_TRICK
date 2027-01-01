using System;
using System.Linq;
using SaturdayTrick;
partial class Program
{
    static void CheckSouls()
    {
        var s=new Souls();
        Check(s.Night==0&&!s.Available(2,12,100)&&!s.Available(5,12,100),"locked sins");
        Check(Enumerable.Range(0,s.Rank.Length).Sum(Souls.Max)==55,"54 soul tiers plus the third key");
        Check(!s.Available(10,30,13) && !s.Available(Souls.ThirdKey,30,13),"no high virtues or key by wins alone");
        s.Rank[Souls.ThirdKey]=1;
        for(int i=0;i<7;i++){
            int wins=new[]{0,3,6,9,9,12,12}[i];
            Check(s.Available(7+i,wins,13) && (wins==0||!s.Available(7+i,wins-1,13)),"virtue gate");
        }
        Check(!s.Available(15,9,13) && !s.Available(20,2,13) && !s.Available(21,6,13),"keys and curse");
        s.Night=6;Check(!s.Available(2,12,6)&&s.Available(2,12,7),"first night");
        foreach(int i in new[]{0,1,3,4})s.Rank[i]=1;
        Check(s.Wines==4 && s.Available(5,0,10),"four different drinks");
        for(int rank=1;rank<=5;rank++){
            s.Rank[0]=rank;
            Check(s.Unlocked(Card.Heaven)==Math.Min(4,rank) && s.Available(0,0,10)==(rank<5),"ordered levels");
        }
        s.Rank[Souls.Silver]=s.Rank[Souls.Gold]=1;
        s.Rank[Souls.Curse]=s.Rank[Souls.Lost]=3;
        for(int i=7;i<=13;i++)s.Rank[i]=1;
        for(int i=16;i<=19;i++)s.Rank[i]=1;
        var d=new Duel(new Fixed(90),20,new Progression("normal"),0,12,s);
        Check(d.Story==5 && s.HandSize==4 && s.Capacity==66 && d.PlayerLimit==81 && d.Hand.Count==1,"perks stack");
        Check(d.Need(Card.Inspect)==0 && d.Power(Card.Inspect)==1 && d.LastBonus==0 && d.Reward==12,"blessed and miser");
        Set(d,"Player",34);Check(d.Power(Card.Inspect)==4 && d.Power(Card.Heaven)==3,"automatic rank");
        for(int i=0;i<5;i++)Check(d.Change(0,out int delta)&&delta==0,"extra free change");
        Check(!d.Change(0,out _) && d.Lock(out _) && d.Drink(1,out _) && d.Next(),"paid and pour");
        for(int i=0;i<5;i++)Check(d.Change(0,out _),"free per round");
        Check(d.ChangePrice==20,"base + soul swaps per round");
        s.Consume();
        Check(s.Rank[0]==4 && s.Free==3 && s.Capacity==60 && s.Income==1 && s.HandSize==4,"expires only temporary");
        var rng=new Random(7312);
        for(int n=0;n<10000;n++){
            var book=new Souls();
            for(int i=0;i<book.Rank.Length;i++)book.Rank[i]=rng.Next(Souls.Max(i)+1);
            book.Consume();
            var draw=book.Draw(rng,n%18,6);
            Check(draw.Distinct().Count()==3 && draw.All(i=>book.Available(i,n%18,6)),"three valid different souls");
            foreach(bool strong in new[]{true,false}){
                int id=book.BottleId(strong,rng);
                Check(Bottle.Get(id).Strong==strong && (id<50||book.Rank[(id-50)/10]>0),"only unlocked bottles");
            }
        }
        for(int step=0;step<16;step++){
            for(int amount=9;amount<=11;amount++){
                var win=Make(new Fixed(99),"normal",0,step);
                Set(win,"Guest",win.GuestLimit+amount-5);
                win.Lock(out _);win.Drink(0,out _);
                Check(win.WinBonus==2*(win.Guest+win.Player) && win.OverkillBonus==(amount<10?0:amount*5),
                    "all excess counts from +10, independent of room unlock");
                Check(win.BackRoom==(step>=6 && amount>=10),"overkill boundary");
                var next=Make(new Fixed(99),"normal",win.XP,step+1);
                Check(!win.Next()&&next.Player==0&&next.Guest==0&&next.Changes==0 && !next.BackRoom,"fresh visit");
            }
        }
        var lagging=new Souls{Night=1};
        for(int i=0;i<7;i++)lagging.Rank[i]=4;
        lagging.Rank[4]=1;
        lagging.Rank[6]=2;
        lagging.Rank[Souls.Silver]=lagging.Rank[Souls.Gold]=1;
        var held=new int[lagging.Rank.Length];
        held[4]=3;
        for(int i=0;i<1000;i++)
        {
            var draw=lagging.Draw(rng,8,2);
            Check(draw[0]==4 && draw.Take(2).All(id=>id==4 || id==6 || (id>=7 && id<=Souls.Lost)),
                "two permanent options and the lowest available sin");
            Check(lagging.Draw(rng,8,2,held)[0]==6,"count pending upgrades before prioritizing");
        }
        for(int i=0;i<=Souls.Lost;i++)lagging.Rank[i]=i<7?4:Souls.Max(i);
        var fallback=lagging.Draw(rng,8,2);
        Check(fallback.Distinct().Count()==3 && fallback.All(id=>id>=0 && (id<7 || id>=Souls.Blessed && id<=Souls.Reject)),
            "temporary rewards fill the shop after full upgrades");
        var layout=new ShopLayout();
        foreach(int width in new[]{320,960,1280,1920,2560,3840})
        foreach(int height in new[]{480,720,1080,1440,1600})
        for(int n=0;n<250;n++){
            layout.Resize(40,25,width-5,height-5);
            layout.Rabbit(n<4?n%2*10000:rng.Next(10001),n<4?n/2*10000:rng.Next(10001));
            float k=layout.Scale;
            for(int i=0;i<3;i++)layout.Attach(i,layout.X[3],layout.Y[3],true);
            for(int i=0;i<4;i++){
                float half=(i==3?55:31)*k;
                Check(layout.X[i]-half>=40 && layout.Y[i]-half>=25 && layout.X[i]+half<=width-5 &&
                      layout.Y[i]+half<=height-5,"no clipping");
                for(int j=0;j<i;j++)
                    Check(Math.Abs(layout.X[i]-layout.X[j])>=(i==3?76:50)*k ||
                          Math.Abs(layout.Y[i]-layout.Y[j])>=(i==3?86:61)*k,"no overlapping hits");
            }
        }
        Console.WriteLine("PASS 54 soul tiers and third key, 10000 draws, 7500 layouts, overkill +9/+10/+11 and weekly reset.");
    }
}
