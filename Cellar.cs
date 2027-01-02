using System;
using System.Collections.Generic;

namespace SaturdayTrick
{
    internal enum Card { None, Inspect, Heaven, Clock, Kiss, Smash, Bless, Reset, Boost, Drunk, Pair, Cool, Liver }

    // Charges and duration belong to the individual card, even when two slots
    // contain the same passive. Removing a card also removes its effect.
    internal sealed class CardHand : IReadOnlyList<Card>
    {
        readonly List<(Card Kind,int Delta,int Turns)> slots = new List<(Card,int,int)>(9);
        public int Count => slots.Count;
        public Card this[int i]
        {
            get => slots[i].Kind;
            set => slots[i] = NewSlot(value,1);
        }

        static (Card,int,int) NewSlot(Card card,int rank) =>
            (card,card==Card.Liver ? -rank : card==Card.Drunk ? rank : 0,Tricks.Passive(card)?2:0);

        internal void Add(Card card,int rank=1) => slots.Add(NewSlot(card,rank));
        internal void Clear() => slots.Clear();
        internal void RemoveAt(int i) => slots.RemoveAt(i);
        internal int Turns(int i) => slots[i].Turns;
        internal int Delta(int i) => slots[i].Delta;
        internal int PerCup
        {
            get
            {
                int total=0;
                foreach(var slot in slots) total+=slot.Delta;
                return total;
            }
        }

        internal void FinishRound()
        {
            for(int i=Count-1;i>=0;i--)
            {
                var slot=slots[i];
                if(slot.Turns==0) continue;
                if(slot.Turns==1) slots.RemoveAt(i);
                else slots[i]=(slot.Kind,slot.Delta,slot.Turns-1);
            }
        }

        public IEnumerator<Card> GetEnumerator()
        {
            foreach(var slot in slots) yield return slot.Kind;
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // Id is the three-digit suffix on the bottle file. An Astar pour freezes its
    // strength at rule acceptance, even when changing the three bottles again.
    internal readonly struct Bottle
    {
        public readonly int Id, Degree;
        private readonly string nameKey;
        public string Name => Loc.T(nameKey);
        public readonly Card Gift;
        public string Key => "pgst_bottle_" + Id.ToString("D3");
        public bool Strong => Degree >= 5;
        internal readonly bool FromCoin;
        private Bottle(int id, string name, int degree, Card gift = Card.None, bool fromCoin = false)
        { Id = id; nameKey = name; Degree = degree; Gift = gift; FromCoin=fromCoin; }

        internal static Bottle Coin(bool heads)
        {
            var drink=Get(heads?30:40);
            return new Bottle(drink.Id,drink.nameKey,drink.Degree,fromCoin:true);
        }

        public static Bottle Get(int id, int astar = 0)
        {
            switch(id)
            {
                case 10: return new Bottle(10, "地狱味美思", 1);
                case 20: return new Bottle(20, "地狱龙舌兰", 5);
                case 30: return new Bottle(30, "水", -3);
                case 40: return new Bottle(40, "地狱生命之水", 9);
                case 50: return new Bottle(50, "路西法苦艾酒", 1, Card.Heaven);
                case 60: return new Bottle(60, "贝尔芬格蜂蜜酒", 1, Card.Clock);
                case 70: return new Bottle(70, "阿斯莫德杏仁酒", 1, Card.Kiss);
                case 80: return new Bottle(80, "撒旦伏特加", 5, Card.Smash);
                case 90: return new Bottle(90, "玛门君度", 5, Card.Bless);
                case 100: return new Bottle(100, "利维坦阿夸维特", 5, Card.Reset);
                case 110: return new Bottle(110, "别西卜波本", 5, Card.Boost);
                case 120: return new Bottle(120, "阿斯塔龙舌兰", astar);
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        public static int Matches(Bottle a, Bottle b, Bottle c) =>
            a.Id == b.Id && b.Id == c.Id ? 3 :
            a.Id == b.Id || a.Id == c.Id || b.Id == c.Id ? 2 : 1;

        // Integer half-units avoid rounding up 7 x 1.5. Never turn water into a charge.
        public static int Payout(int points, int matches) => Math.Max(0,points) * (matches + 1) / 2;
    }

    internal static class Tricks
    {
        public static string Name(Card card) => Loc.T(Names[(int)card]);
        private static readonly string[] Names = { "", "查验", "天堂地狱", "错乱之钟", "呕吐之吻",
            "碎杯破局", "恶魔的祝福", "重置一饮", "兴奋剂", "烂醉", "双杯双饮", "冷静", "恶魔之肝" };
        public static bool Passive(Card c) => c==Card.Drunk || c==Card.Liver;
        public static bool Target(Card c) => c == Card.Inspect || c == Card.Heaven || c == Card.Bless;
    }
}
