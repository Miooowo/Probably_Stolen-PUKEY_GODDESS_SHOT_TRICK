using System;

namespace SaturdayTrick
{
    internal enum NightOutcome { Ignored, Unlock, Return, Ended, Retry }

    internal static class SoulStore
    {
        private const string Prefix="souls.";
        public static int Read(string key,int fallback=0) => ModHelper.GetModDataInt(ModEntry.Id,Prefix+key,fallback);
        public static void Write(string key,int value) => ModHelper.SetModDataInt(ModEntry.Id,Prefix+key,value);
        public static int Wins => Read("wins",ModHelper.GetModDataInt(ModEntry.Id,"duel.guestStep",0));
        internal static Souls Load()
        {
            var s=new Souls{Night=Read("night")};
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
        public static bool Waiting => Read("bunny")!=0 || Slot(0)>=0 || Slot(1)>=0 || Slot(2)>=0;
        internal static void Award(Duel duel,Random rng,int day)
        {
            if(duel.Practice || duel.Phase!=Stage.Win || Read("awardDay",-1)==day)return;
            int wins=Wins+1;
            var offers=Load().Draw(rng,wins,day);
            for(int i=0;i<3;i++){
                Write("slot"+i,offers[i]+1);
                Write("host"+i,-1);
            }
            Write("wins",wins);
            Write("bunny",rng.Next(100)<85 ? 1:0);
            Write("x",rng.Next(10001));
            Write("y",rng.Next(10001));
            Write("room",duel.BackRoom ? day:-1);
            Write("awardDay",day);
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
            if(Read("bunny")!=1)return false;
            Write("bunny",0);
            ModHelper.AddCredit(50,playSound:true);
            return true;
        }

        public static bool Decline(int slot,int id)
        {
            if(slot<0 || slot>2 || id<0 || Slot(slot)!=id)return false;
            Write("slot"+slot,0);
            Write("host"+slot,-1);
            return true;
        }

        public static bool Buy(int slot,int id,int day)
        {
            if(slot<0 || slot>2 || Slot(slot)!=id)return false;
            var book=Load();
            if(!book.Available(id,Wins,day))return false;
            int price=Souls.Price(id);
            if(price>0 && PlayerStore.Instance.playerCash<price)return false;
            Write("slot"+slot,0);
            Write("rank"+id,book.Rank[id]+1);
            if(price>0)ModHelper.AddCredit(-price,playSound:true);
            return true;
        }

        public static bool Bargain()
        {
            int rank=Read("rank"+Souls.Curse);
            if(rank>=3 || PlayerStore.Instance.playerCash<10)return false;
            Write("rank"+Souls.Curse,rank+1);
            ModHelper.AddCredit(-10,playSound:true);
            return true;
        }
    }
}
