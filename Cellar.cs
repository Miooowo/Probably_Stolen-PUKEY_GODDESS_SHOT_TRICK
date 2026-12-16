using System;

namespace SaturdayTrick
{
    internal enum Card { None, Inspect, Heaven, Clock, Kiss, Smash, Bless, Reset, Boost, Drunk, Pair, Cool }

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
        private Bottle(int id, string name, int degree, Card gift = Card.None)
        { Id = id; nameKey = name; Degree = degree; Gift = gift; }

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
            "碎杯破局", "恶魔的祝福", "重置一饮", "兴奋剂", "烂醉", "双杯双饮", "冷静" };
        public static bool Target(Card c) => c == Card.Inspect || c == Card.Heaven || c == Card.Bless;
    }
}
