using System;
using System.Collections.Generic;

namespace SaturdayTrick
{
    internal enum Trick { None, Double, Triple, Water, Spirit, Astar, Chaos, Sudden, Fog, Final,
        Limit, Decree, Last, Hangover, Blessing, Tax }

    internal sealed class Proposal
    {
        public readonly Trick Kind;
        private readonly string nameKey, effectKey, lineKey;
        public string Name => Loc.T(nameKey);
        public string Effect => Loc.T(effectKey);
        public string Line => Loc.T(lineKey);
        public readonly int Price, Min, Max;
        public Proposal(Trick kind, string name, int min, int max, int price, string effect, string line)
        {
            Kind=kind; nameKey=name; Min=min; Max=max; Price=price; effectKey=effect; lineKey=line;
        }
        public static readonly Proposal[] List = {
            new Proposal(Trick.Double,"双倍",1,2,100,"信用点收支、酒的度数都翻倍。\n梵每喝一杯，梵诡进度增加两格。","你喜欢浓一点的对吧？\n一起享受2倍的快乐吧！"),
            new Proposal(Trick.Triple,"三倍",3,5,100,"信用点收支和酒的度数都变为三倍。\n下一杯就会触发梵诡。","你喜欢浓一点的吧？！\n一起享受3倍的快乐吧！"),
            new Proposal(Trick.Water,"酒后水",1,2,50,"候选酒瓶中混入了水。\n喝下它，醉酒度减少 3 点。","你想要的就是这个对吧？\n给～你～水～！"),
            new Proposal(Trick.Spirit,"地狱生命之水",1,1,100,"地狱生命之水加入酒单。\n一杯就能让醉酒度增加 9 点。","你喜欢刺激的，对吧？\n打开地狱之门！"),
            new Proposal(Trick.Astar,"阿斯塔龙舌兰",3,5,200,"梵的醉酒度立即减半。\n新加的龙舌兰，度数等于她减半后的醉酒度。","来好好品尝我吧！"),
            new Proposal(Trick.Chaos,"混沌诡计",1,5,100,"立即随机更换手里的酒诡卡。\n恶魔之肝与烂醉不受影响。","我要把你折腾得一塌糊涂！"),
            new Proposal(Trick.Sudden,"殊死一搏",2,5,100,"度数不足 5 的酒全部撤下。\n这次连一瓶淡酒也没有了。","求生还是赴死？不如喝到死吧！"),
            new Proposal(Trick.Fog,"脑雾",2,5,200,"使用酒诡卡的醉酒度要求提高 20 点。\n醉酒度不足时，仍然可以直接选杯。","咱俩再喝得更晕乎一点吧？"),
            new Proposal(Trick.Final,"末日决战",3,5,200,"只剩下水与地狱生命之水。\n一杯减 3 点，或是加 9 点。","天堂与地狱的末日之战！！"),
            new Proposal(Trick.Limit,"限制",3,5,200,"每轮从手牌里随机挑一种酒诡卡。\n这一轮只准用这种牌。","让我把你绑起来，好吗？"),
            new Proposal(Trick.Decree,"恶魔谕令",3,5,200,"梵喝下的酒会从她的醉酒度里扣除。\n要是喝到水，反倒会让她更醉。","我就是规则！"),
            new Proposal(Trick.Last,"终杯宣告",3,5,300,"梵的醉酒度必须比上限高出至少 10 点才会输。\n只到上限却未超醉，她就会恢复到上限减 6。","最后的干杯！\n细细品味着喝吧！"),
            new Proposal(Trick.Hangover,"宿醉",4,5,200,"一张随机手牌变成「烂醉」。\n这轮你喝下的酒会多添 1 点醉意。","宿醉是幸福的调味料！"),
            new Proposal(Trick.Blessing,"梵的祝福",4,5,300,"你喝的酒必须比梵的度数高。\n否则本次来访，你的醉酒度上限降低 10 点。","为你献上女神的祈祷。"),
            new Proposal(Trick.Tax,"诡计税",2,5,200,"每用一张酒诡卡，就要付 10 点。\n直接选杯无需付费。","地狱里也是有钱能使鬼推磨呢。")
        };
    }

    internal sealed partial class Duel
    {
        public Proposal Pending { get; private set; }
        public Proposal Active { get; private set; }
        public Trick Current => Active?.Kind ?? Trick.None;
        public int Factor => Current == Trick.Double ? 2 : Current == Trick.Triple ? 3 : 1;
        public int RulePrice => (Pending?.Price ?? 0) * Factor;
        public int Progress { get; private set; }
        public int Proposals { get; private set; }
        public int Tier => Math.Min(5,1+Math.Max(NextStep,(Level-1)/4));
        private int astar;

        private Proposal DrawRule()
        {
            var options = new List<Proposal>();
            foreach (var p in Proposal.List)
            {
                if (Tier < p.Min || Tier > p.Max || p == Pending || p == Active) continue;
                if (hand.Count == 0 && (p.Kind==Trick.Chaos || p.Kind==Trick.Hangover ||
                    p.Kind==Trick.Limit || p.Kind==Trick.Tax || p.Kind==Trick.Fog)) continue;
                if (p.Kind==Trick.Astar && Guest < 2) continue;
                options.Add(p);
            }
            return options[rng.Next(options.Count)];
        }

        public bool Reroll(int cash, out int delta)
        {
            delta = 0;
            if (Phase != Stage.Rule || Pending == null || cash < RulePrice) return false;
            var fresh = DrawRule();
            delta = -RulePrice;
            Net += delta;
            Pending = fresh;
            return true;
        }

        public bool Accept()
        {
            if (Phase != Stage.Rule || Pending == null) return false;
            Active = Pending;
            Pending = null;
            if (Current == Trick.Astar) astar = Guest /= 2;
            if (Current == Trick.Chaos) RandomizeHand();
            if (Current == Trick.Hangover) hand[rng.Next(hand.Count)] = Card.Drunk;
            StartRound();
            return true;
        }

        private readonly List<Card> hand = new List<Card>(3) {Card.Inspect};
        public IReadOnlyList<Card> Hand => hand;
        public int Tax => Current == Trick.Tax ? 10 : 0;
        public int Minimum => Current==Trick.Fog ? 20 : 0;
        public Card Allowed { get; private set; }
        public string Notice { get; private set; } = "";
        public int Liver { get; private set; }
        public bool Skipped { get; private set; }
        public bool Transferred { get; private set; }
        public bool MustPick { get; private set; }
        public bool Pair { get; private set; }
        public int FirstCup { get; private set; }=-1;
        public int HandPage=0;
        public int PageSize=3;
        public bool CoinPending { get; private set; }
        public int CoinLevel { get; private set; }
        public int CoinCup { get; private set; }
        public bool Heads;
        private bool twice, half;
        private int penalty, boost, kiss, shards;

        private void StartRound()
        {
            Skipped = Transferred = twice = Pair = half = MustPick = false;
            FirstCup=-1;
            extraFree=Powers.Free;
            boost=kiss=shards=0;
            Allowed = Current == Trick.Limit && hand.Count > 0 ? hand[rng.Next(hand.Count)] : Card.None;
            Deal();
        }

        private Card RandomCard()
        {
            var pool=new List<Card>{Card.Inspect,Card.Pair,Card.Cool};
            for(int i=0;i<7;i++) if(Powers.Rank[i]>0)pool.Add((Card)((int)Card.Heaven+i));
            return pool[rng.Next(pool.Count)];
        }

        private void RandomizeHand()
        {
            for(int i=0; i<hand.Count; i++)
                if (hand[i] != Card.Drunk) hand[i] = RandomCard();
        }

        public int Need(Card c,int level=1)
        {
            int n=c==Card.Clock || c==Card.Bless ? 10 : c==Card.Inspect || c==Card.Boost ? 1 : 2;
            n=c==Card.Kiss?PlayerLimit-5+level:n+12*(level-1);
            return Math.Max(0,n+Minimum-3*Powers.Rank[Souls.Blessed]);
        }
        public int Power(Card c)
        {
            int rank=Powers.Unlocked(c);
            while(rank>1 && Player<Need(c,rank))rank--;
            return rank;
        }
        public string CardLabel(Card c)
        {
            if(c==Card.Drunk)return Loc.T("烂醉   本轮多醉一点");
            int p=Power(c);
            string label=Tricks.Name(c)+" Lv."+(p==4?"MAX":p.ToString());
            return label+"  "+(Player<Need(c)?Loc.T("需醉 ")+Need(c):Loc.T("可用"));
        }
        public string DescribeCard(Card c)
        {
            int p=Power(c);
            switch(c)
            {
                case Card.Inspect:return p==1?Loc.T("看一杯的酒名和度数"):Loc.F("查一杯，{0}% 再查一杯", (p-1)*30);
                case Card.Pair:return p==1?Loc.T("选两杯喝，梵喝第三杯"):Loc.F("喝两杯，{0}% 醉意减半", new[]{0,0,10,25,50}[p]);
                case Card.Cool:return Loc.F("醉意 −{0}，酒量 −{1}", (p==4?10:8), Math.Max(1,4-p));
                case Card.Bless:return Loc.F("选一杯，度数 ×{0}", p+1);
                case Card.Clock:return Loc.F("{0}% 让梵喝两杯", Math.Min(100,30+p*20));
                case Card.Kiss:return Loc.F("转移醉意，清手牌后留 {0} 张查验", p-1);
                case Card.Smash:return Loc.T("砸杯免喝")+new[]{"","", Loc.T("，一半机会得查验"),Loc.T("，得一张查验"),Loc.T("，得两张查验")}[p];
                case Card.Boost:return Loc.F("这轮每喝一杯，以后少醉 {0} 点", p);
                case Card.Heaven:return Loc.T("停下硬币变酒，速度 ")+new[]{"","100%","50%","25%","10%"}[p];
                case Card.Reset:return Loc.T("重抽手牌")+new[]{"","",Loc.T("，25% 得查验"),Loc.T("，50% 得查验"),Loc.T("，再得查验")}[p];
                default:return Loc.T("本轮多醉一点");
            }
        }

        public bool Usable(int index, int cash)
        {
            if (Phase != Stage.Cups || MustPick || CoinPending || index < 0 || index >= hand.Count ||
                (Tax > 0 && cash < Tax)) return false;
            var card = hand[index];
            return card != Card.Drunk && Powers.Unlocked(card)>0 && Player>=Need(card) && (Allowed == Card.None || Allowed == card);
        }

        public bool StopCoin()
        {
            if(!CoinPending)return false;
            CoinPending=false;
            cups[CoinCup]=Bottle.Get(Heads?30:40);
            weights[CoinCup]=1;
            known[CoinCup]=true;
            return true;
        }

        public bool Use(int index, int target, int cash, out int delta)
        {
            delta = 0;
            if (!Usable(index,cash)) return false;
            var card = hand[index];
            if (Tricks.Target(card) && (target < 0 || target >= 3)) return false;
            int p=Power(card);
            delta = -Tax;
            Net += delta;
            hand.RemoveAt(index);
            Notice = Tricks.Name(card);
            switch(card)
            {
                case Card.Inspect:
                    known[target]=true;
                    if(rng.Next(100)<30*(p-1)){
                        int other=(target+1+rng.Next(2))%3;
                        known[known[other]?3-target-other:other]=true;
                    }
                    break;
                case Card.Pair:
                    Pair=MustPick=true;
                    half=rng.Next(100)<new[]{0,0,10,25,50}[p];
                    break;
                case Card.Cool:
                    Player=Math.Max(0,Player-(p==4?10:8));
                    penalty+=Math.Max(1,4-p);
                    PlayerLimit=Math.Max(1,14+Level+Powers.Capacity-penalty);
                    break;
                case Card.Heaven:
                    CoinCup=target;
                    CoinLevel=p;
                    CoinPending=true;
                    Heads=rng.Next(2)==0;
                    break;
                case Card.Bless: weights[target] *= p+1; break;
                case Card.Clock:
                    twice = rng.Next(100)<30+20*p;
                    Notice += twice ? Loc.T(" · 梵喝两杯") : Loc.T(" · 没响");
                    MustPick = true;
                    break;
                case Card.Kiss: MustPick = Transferred = true; kiss=p-1; break;
                case Card.Smash:
                    MustPick=Skipped=true;
                    shards=p==4?2:p==3||p==2&&rng.Next(2)==0?1:0;
                    break;
                case Card.Boost: boost+=p; break;
                case Card.Reset:
                    if (hand.Count == 0) hand.Add(Card.Inspect);
                    RandomizeHand();
                    for (int i=0; i<hand.Count; i++) if (hand[i]==Card.Reset) hand[i]=Card.Inspect;
                    if(rng.Next(100)<new[]{0,0,25,50,100}[p])Give(Card.Inspect);
                    break;
            }
            return true;
        }

        private void Give(Card c)
        {
            if(hand.Count>=Powers.HandSize)hand.RemoveAt(0);
            hand.Add(c);
        }
        private void FinishHand()
        {
            hand.Remove(Card.Drunk);
            if(!Skipped)Liver+=boost*(Pair?2:1);
            if(Transferred){
                hand.Clear();
                for(int n=0;n<kiss;n++)Give(Card.Inspect);
                return;
            }
            if(hand.Count<Powers.HandSize)Give(new[]{Card.Inspect,Card.Pair,Card.Cool}[rng.Next(3)]);
            if(!Skipped && cups[MyCup].Gift!=Card.None)Give(cups[MyCup].Gift);
            if(Pair && cups[FirstCup].Gift!=Card.None)Give(cups[FirstCup].Gift);
            for(int i=0;i<shards;i++)Give(Card.Inspect);
        }
    }
}
