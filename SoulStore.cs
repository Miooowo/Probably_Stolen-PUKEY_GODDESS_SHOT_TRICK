using System;

namespace SaturdayTrick
{
    internal enum NightOutcome { Ignored, Unlock, Return, Ended, Retry }

    internal static class SoulStore
    {
        private const string Prefix="souls.";
        public static int Read(string key,int fallback=0) => ModHelper.GetModDataInt(ModEntry.Id,Prefix+key,fallback);
        public static void Write(string key,int value) => ModHelper.SetModDataInt(ModEntry.Id,Prefix+key,value);
        // Preserve spent lives across visits. Old builds stored a balance, sometimes above the level cap.
        internal static void RestoreCandles(Duel d)
        {
            int cap=Duel.CandleCapacity(d.EntryLevel);
            int spent=Read("candlesSpent",-1);
            d.CandlesSpent=spent>=0 ? Math.Min(spent,Duel.CandleCapacity(Progression.LevelCap)) :
                Math.Max(0,cap-Math.Max(0,Read("candles",cap)));
        }

        internal static void ResolveLoss(Duel d)
        {
            if (d.Practice || d.Phase!=Stage.Perdition || d.Loss!=LossState.Pending) return;
            RestoreCandles(d);
            if (d.Powers.Rank[Souls.Curse]>=3) d.Loss=LossState.Frozen;
            else if (d.Candles==0) d.Loss=d.Casual ? LossState.SafeReturn : LossState.NoCandle;
            else
            {
                d.CandlesSpent++;
                Write("candlesSpent",d.CandlesSpent);
                d.Loss=LossState.Restroom;
            }
        }

        public static int Wins => Read("wins",ModHelper.GetModDataInt(ModEntry.Id,"duel.guestStep",0));
        internal static Souls Load()
        {
            var s=new Souls{Night=Read("night"), KissVictory=Read("kissVictory")>0,
                ThirdKeyWins=Read("thirdKeyWins")};
            for(int i=0;i<s.Rank.Length;i++)
                s.Rank[i]=Math.Max(0,Math.Min(Souls.Max(i),Read("rank"+i)));
            return s;
        }

        // Only consume the save's copy at the first committed pour. The duel's
        // snapshot remains valid throughout the visit, including paid rerolls.
        internal static void Commit()
        {
            var s=Load();
            s.Consume();
            for(int i=0;i<s.Rank.Length;i++)
                if(i<7 || i>=Souls.Blessed && i<=Souls.Reject) Write("rank"+i,s.Rank[i]);
        }

        public static int Slot(int i) => Read("slot"+i)-1;
        static bool HasOffers => Slot(0)>=0 || Slot(1)>=0 || Slot(2)>=0;
        public static bool Waiting => Read("bunny")>0 || HasOffers;

        // The shop has three physical anchors. Preserve unclaimed offers across
        // victories, bounded by the remaining ranks of each soul in this save.
        static void Offer(Random rng,int wins,int day)
        {
            var book=Load();
            int[] held=new int[book.Rank.Length];
            for(int id=0;id<held.Length;id++) held[id]=Read("reserve"+id);
            for(int slot=0;slot<3;slot++)
            {
                int id=Slot(slot);
                // Keep an unclaimed fragment visible, without queuing a duplicate.
                if(id>=0 && id<held.Length && id!=Souls.ThirdKey) held[id]++;
            }
            var offers=book.Draw(rng,wins,day,held);
            for(int slot=0;slot<3;slot++)
            {
                int id=Slot(slot);
                if(id>=0 && id<held.Length && id!=Souls.ThirdKey) Write("reserve"+id,held[id]);
                Write("slot"+slot,offers[slot]+1);
                Write("host"+slot,-1);
            }
            Refill();
        }

        static void Refill()
        {
            if(HasOffers)return;
            int slot=0;
            for(int id=0;id<Souls.Names.Length && slot<3;id++)
            {
                int n=Read("reserve"+id);
                if(n<=0)continue;
                Write("reserve"+id,n-1);
                Write("slot"+slot,id+1);
                Write("host"+slot,-1);
                slot++;
            }
        }

        internal static bool Award(Duel duel,Random rng,int day,bool bar=false)
        {
            // Keep the original day key for migrated Saturday visits.
            string key=bar?"barAwardDay":"awardDay";
            if(day<=0 || duel.Practice || duel.Phase!=Stage.Win || Read(key,-1)==day)return false;
            int wins=Wins+1;
            if(duel.Story==3 && duel.KissUsed) Write("kissVictory",1);
            Offer(rng,wins,day);
            Write("wins",wins);
            // Migrate against the pre-win level so crossing a threshold grants only its new life.
            RestoreCandles(duel);
            Write("candlesSpent",duel.CandlesSpent);
            if(rng.Next(100)<85)
            {
                Write("bunny",Read("bunny")+1);
                Write("x",rng.Next(10001));
                Write("y",rng.Next(10001));
            }
            if(duel.BackRoom) Write("room",day);
            Write(key,day);
            return true;
        }

        public static bool VisitRoom(int day)
        {
            if(day<=0 || Read("room",-1)!=day || Read("visited")==day)return false;
            Write("visited",day);
            return true;
        }

        // Old saves only record the first completion and, sometimes, a later pending memo.
        // A room visit alone is not proof that the player finished the film.
        internal static int CompletedNights
        {
            get
            {
                int count=Read("nightCount",-1);
                if(count>=0)return count;
                int first=Read("night");
                if(first<=0)return 0;
                return Read("memoDay",-1)>first+1 ? 2 : 1;
            }
        }

        internal static void AcknowledgeMemo()
        {
            // In an old save the pending memo can be the only trace of a repeat.
            if(Read("nightCount",-1)<0 && CompletedNights==2){
                Write("nightCount",2);
                Write("lastNight",Read("memoDay")-1);
            }
            Write("memoDay",-1);
        }

        internal static NightOutcome CompleteNight(int day)
        {
            if(day<=0 || Read("visited")!=day || Read("room",-1)!=day ||
                Read("lastNight",Read("night"))>=day)return NightOutcome.Ignored;
            int previous=CompletedNights;
            if(previous>=3)return NightOutcome.Ignored;
            bool finalNight=previous==2;
            // TriggerEnding calls OnGameOver synchronously, which disposes the film.
            // Do not consume the third night if the game declined the request.
            if(finalNight && !ModHelper.TriggerEnding(ModEntry.Id,ModEntry.Intoxicated))
                return NightOutcome.Retry;
            if(previous==0)Write("night",day);
            Write("nightCount",previous+1);
            Write("lastNight",day);
            Write("memoDay",finalNight ? -1 : day+1);
            if(finalNight)return NightOutcome.Ended;
            return previous==0 ? NightOutcome.Unlock : NightOutcome.Return;
        }

        public static bool CanEnter(int day) => day>0 && Read("room",-1)==day && Read("visited")!=day;

        public static bool Collect()
        {
            int count=Read("bunny");
            if(count<=0)return false;
            Write("bunny",count-1);
            if(count>1)
            {
                var rng=new Random();
                Write("x",rng.Next(10001));
                Write("y",rng.Next(10001));
            }
            ModHelper.AddCredit(50,playSound:true);
            return true;
        }

        public static bool Decline(int slot,int id)
        {
            if(slot<0 || slot>2 || id<0 || Slot(slot)!=id)return false;
            Write("slot"+slot,0);
            Write("host"+slot,-1);
            Refill();
            return true;
        }

        public static bool Buy(int slot,int id,int day)
        {
            if(slot<0 || slot>2 || id<0 || Slot(slot)!=id)return false;
            var book=Load();
            // Older versions could already have offered higher-tier virtues.
            // Honor those earned offers even while the next battle is locked.
            bool legacyVirtue=id>=7 && id<=13 && book.Rank[id]==0;
            if(!legacyVirtue && !book.Available(id,Wins,day))return false;
            int price=Souls.Price(id);
            if(price>0 && PlayerStore.Instance.playerCash<price)return false;
            Write("slot"+slot,0);
            Write("host"+slot,-1);
            if(id==Souls.ThirdKey) Write("thirdKeyWins",Wins);
            Write("rank"+id,book.Rank[id]+1);
            if(price>0)ModHelper.AddCredit(-price,playSound:true);
            Refill();
            return true;
        }

        public static bool Bargain(Duel d)
        {
            if(d.Practice || d.Phase!=Stage.Perdition || d.Loss!=LossState.Mirror)return false;
            int price=Souls.Price(Souls.Curse), rank=Read("rank"+Souls.Curse);
            if(rank!=d.Powers.Rank[Souls.Curse] || rank>=3 || PlayerStore.Instance.playerCash<price)return false;
            d.Loss=LossState.Tainted;
            Write("rank"+Souls.Curse,rank+1);
            ModHelper.AddCredit(-price,playSound:true);
            return true;
        }
    }
}
