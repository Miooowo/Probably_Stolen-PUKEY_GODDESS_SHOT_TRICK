using System;
using System.Collections.Generic;

namespace SaturdayTrick
{
    // One entry per series. The fifth rank of a sin is a renewable boost.
    internal sealed class Souls
    {
        public const int Lust=2, Lost=14, Curse=15, Blessed=16, Drunk=17, Miser=18, Reject=19, Silver=20, Gold=21;
        public static readonly string[] Names = {
            "傲慢","怠惰","色欲","愤怒","贪婪","嫉妒","暴食",
            "慈爱","希望","信仰","正义","深思","勇气","秩序",
            "无名","受诅咒","受祝福","醉鬼","守财奴","拒绝","白银","黄金"
        };
        static readonly string[] Roman={"","Ⅰ","Ⅱ","Ⅲ","Ⅳ","Ⅴ"};
        static readonly int[] Required={1,2,3,4,4,5,5};
        public readonly int[] Rank=new int[Names.Length];
        public int Night;
        public int HandSize => 2+Rank[Silver]+Rank[Gold];
        public int Income => 1+Rank[Miser];
        public int Free => Rank[Reject]+Rank[Curse];
        public int Capacity
        {
            get {
                int n=6*Rank[Drunk]+new[]{0,5,13,25}[Rank[Curse]];
                for(int i=7;i<=13;i++) n+=5*Rank[i];
                return n;
            }
        }
        public int Wines
        {
            get { int n=0; for(int i=0;i<7;i++) if(Rank[i]>0)n++; return n; }
        }
        public static int Max(int i) => i<7 ? 5 : i==Lost || i==Curse ? 3 : 1;
        public static int Price(int i) => i>=Silver ? 0 : i==Curse ? 10 : 50;
        public string Name(int i) => Loc.T(Names[i]+"之魂")+(Max(i)>1 ? Roman[Math.Min(Max(i),Rank[i]+1)] : "");
        public string Effect(int i)
        {
            if(i<7)
            {
                var b=Bottle.Get(50+i*10);
                string card=Tricks.Name(b.Gift);
                switch(Rank[i]){
                    case 0: return Loc.F("解锁{0}，饮用可得「{1}」。", b.Name, card);
                    case 4: return Loc.F("下场对决中，{0}的出现概率翻倍。", b.Name);
                    default: return Loc.F("「{0}」可随醉意升至 Lv.{1}。", card, Rank[i]==3?"MAX":(Rank[i]+1).ToString());
                }
            }
            switch(i)
            {
                case Lost: return Loc.F("强化查验、双杯双饮和冷静，最高 Lv.{0}。", Rank[i]==2?"MAX":(Rank[i]+2).ToString());
                case Curse: return Loc.F("酒量上限 +{0}，每回合额外免费换酒一次。", new[]{5,8,12}[Math.Min(2,Rank[i])]);
                case Blessed: return Loc.T("下场起手多一张牌，酒诡醉酒度要求 −3。");
                case Drunk: return Loc.T("下场对决中，你的醉酒度上限 +6。");
                case Miser: return Loc.T("下场对决中，挑战奖励与喝吐奖金翻倍。");
                case Reject: return Loc.T("下场对决中，每回合额外免费换酒一次。");
                case Silver: case Gold: return i==Silver?Loc.T("获得白银之钥，手牌上限 +1。"):Loc.T("获得黄金之钥，手牌上限 +1。");
                default: return Loc.T("永久提高本存档的醉酒度上限 5 点。");
            }
        }
        public bool Available(int i,int step,int day)
        {
            if(i<0||i>=Rank.Length||Rank[i]>=Max(i))return false;
            if(i==Lust)return Night>0 && day>Night;
            if(i==5)return Wines>=4;
            if(i>=7 && i<=13)return 1+step/3>=Required[i-7];
            if(i==Silver)return step>=3;
            if(i==Gold)return step>=6 && Rank[Silver]>0;
            return i!=Curse;
        }
        public int[] Draw(Random random,int step,int day,int[] held=null)
        {
            var pool=new List<int>();
            for(int i=0;i<Rank.Length;i++)
                if(Available(i,step,day) && (held==null || Rank[i]+held[i]<Max(i)))pool.Add(i);
            var slots=new int[3];
            for(int n=0;n<3;n++)
            {
                if(pool.Count==0){slots[n]=-1;continue;}
                int index=pool.Contains(Silver)?pool.IndexOf(Silver):
                    pool.Contains(Gold)?pool.IndexOf(Gold):random.Next(pool.Count);
                slots[n]=pool[index];
                pool.RemoveAt(index);
            }
            return slots;
        }
        public void Consume()
        {
            for(int i=0;i<7;i++) if(Rank[i]==5)Rank[i]=4;
            for(int i=Blessed;i<=Reject;i++)Rank[i]=0;
        }
        public int BottleId(bool strong,Random random)
        {
            int first=strong?3:0, end=strong?7:3, ordinary=strong?20:10;
            int count=0;
            for(int i=first;i<end;i++) if(Rank[i]>0)count++;
            if(count==0)return ordinary;
            int ticket=random.Next(count*2);
            for(int i=first;i<end;i++)
            {
                if(Rank[i]==0)continue;
                ticket-=Rank[i]==5 ? 2 : 1;
                if(ticket<0)return 50+i*10;
            }
            return ordinary;
        }
        public int Unlocked(Card c)
        {
            if(Tricks.Passive(c))return 1;
            return c>=Card.Heaven && c<=Card.Boost ? Math.Min(4,Rank[c-Card.Heaven]) : 1+Rank[Lost];
        }
    }
}
