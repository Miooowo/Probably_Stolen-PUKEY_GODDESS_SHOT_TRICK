using System;
using SaturdayTrick;

static partial class Program
{
    static void TestCandles()
    {
        var previous=PlayerStore.Instance;
        try
        {
            foreach(var mode in new[]{"cozy","normal","hard","challenge","custom"})
            {
                var rules=new Progression(mode);
                Duel Start(int xp,int wins=6)
                {
                    var d=new Duel(new Random(5),20,rules,xp,wins,SoulStore.Load());
                    SoulStore.RestoreCandles(d);
                    return d;
                }
                for(int level=1;level<=20;level++)
                {
                    int capacity=level<3?0:level<6?1:level<10?2:3;
                    foreach(int stored in new[]{-1,0,1,2,3})
                    {
                        PlayerStore.Instance=new PlayerStore();
                        if(stored>=0) SoulStore.Write("candles",stored);
                        int before=Store.data.Count;
                        var d=Start(rules.Threshold(level),level<3?12:0);
                        Check(d.Level==level && d.CandleLimit==capacity &&
                            d.Candles==(stored<0?capacity:Math.Min(capacity,stored)) &&
                            Store.data.Count==before,"player level, not story; read-only migration "+mode+level);
                    }
                }
                foreach(int unlock in new[]{3,6,10})
                {
                    PlayerStore.Instance=new PlayerStore();
                    SoulStore.Write("candles",0);
                    var d=Start(rules.Threshold(unlock)-1);
                    Check(d.Candles==0,"spent lives stay spent");
                    PrepareTriple(d,0);
                    Check(d.Lock(out _) && d.Drink(1,out _) && d.Phase==Stage.Win && d.Level==unlock &&
                        SoulStore.Award(d,new Random(3),1,true) && d.Candles==1,"one life at threshold "+unlock);
                    var loss=Start(d.XP);
                    Check(loss.Candles==1,"new life persists");
                    PrepareTriple(loss,-1,true);
                    Check(loss.Lock(out _) && loss.Drink(1,out _) && loss.Phase==Stage.Perdition,"solo loss");
                    SoulStore.ResolveLoss(loss);
                    SoulStore.ResolveLoss(loss);
                    Check(loss.Loss==LossState.Restroom && loss.Candles==0,"spend once");
                    var win=Start(loss.XP);
                    PrepareTriple(win,0);
                    Check(win.Lock(out _) && win.Drink(1,out _) && win.Phase==Stage.Win &&
                        SoulStore.Award(win,new Random(1),2) && win.Candles==0 && Start(win.XP).Candles==0,
                        "same-tier victory cannot refill");
                }
                PlayerStore.Instance=new PlayerStore();
                SoulStore.Write("candles",3);
                var edge=Start(rules.Threshold(3)-1);
                PrepareTriple(edge,-1,true);
                Check(edge.Candles==0 && edge.Lock(out _) && edge.Drink(1,out _) &&
                    edge.Level==3 && edge.EntryLevel==2,"last drink crosses level 3");
                SoulStore.ResolveLoss(edge);
                Check(edge.Loss==LossState.NoCandle && edge.Candles==0 && !edge.VisitMirror(true) &&
                    SoulStore.Read("candles")==3,"no retroactive rescue, legacy data unmodified");
            }
            Console.WriteLine("PASS candles: 5 modes, levels 1-20, legacy balances, 3/6/10, reload, no win refill or retroactive rescue.");
        }
        finally { PlayerStore.Instance=previous; }
    }
}
