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
            new Proposal(Trick.Double,"双倍",1,2,100,"信用点收支和酒单度数翻倍，硬币换酒除外。\n梵每喝一杯，梵诡进度增加两格。","你喜欢浓一点的对吧？\n一起享受2倍的快乐吧！"),
            new Proposal(Trick.Triple,"三倍",3,5,100,"信用点收支和酒单度数变三倍，硬币换酒除外。\n下一杯就会触发梵诡。","你喜欢浓一点的吧？！\n一起享受3倍的快乐吧！"),
            new Proposal(Trick.Water,"酒后水",1,2,50,"候选酒瓶中混入了水。\n喝下它，醉酒度减少 3 点。","你想要的就是这个对吧？\n给～你～水～！"),
            new Proposal(Trick.Spirit,"地狱生命之水",1,1,100,"地狱生命之水加入酒单。\n一杯就能让醉酒度增加 9 点。","你喜欢刺激的，对吧？\n打开地狱之门！"),
            new Proposal(Trick.Astar,"阿斯塔龙舌兰",4,5,200,"梵的醉酒度立即减半。\n新加的龙舌兰，度数等于她减半后的醉酒度。","来好好品尝我吧！"),
            new Proposal(Trick.Chaos,"混沌诡计",1,5,100,"立即随机更换手里的酒诡卡。\n恶魔之肝与烂醉不受影响。","我要把你折腾得一塌糊涂！"),
            new Proposal(Trick.Sudden,"殊死一搏",2,5,100,"度数不足 5 的酒全部撤下。\n这次连一瓶淡酒也没有了。","求生还是赴死？不如喝到死吧！"),
            new Proposal(Trick.Fog,"脑雾",2,5,200,"使用酒诡卡的醉酒度要求提高 20 点。\n醉酒度不足时，仍然可以直接选杯。","咱俩再喝得更晕乎一点吧？"),
            new Proposal(Trick.Final,"末日决战",3,5,200,"只剩下水与地狱生命之水。\n一杯减 3 点，或是加 9 点。","天堂与地狱的末日之战！！"),
            new Proposal(Trick.Limit,"限制",3,5,200,"每轮从手牌里随机挑一种酒诡卡。\n这一轮只准用这种牌。","让我把你绑起来，好吗？"),
            new Proposal(Trick.Decree,"恶魔谕令",3,5,200,"梵喝下的酒会从她的醉酒度里扣除。\n要是喝到水，反倒会让她更醉。","我就是规则！"),
            new Proposal(Trick.Last,"终杯宣告",3,5,300,"梵的醉酒度必须比上限高出至少 10 点才会输。\n只到上限却未超醉，她就会恢复到上限减 6。","最后的干杯！\n细细品味着喝吧！"),
            new Proposal(Trick.Hangover,"宿醉",4,5,200,"一张随机手牌变成「烂醉」。\n两轮内，每杯酒多添 1 点醉意。","宿醉是幸福的调味料！"),
            new Proposal(Trick.Blessing,"梵的祝福",4,5,300,"计入被动牌后，你喝的总度数必须高于梵。\n否则本场酒量上限降低 10 点。","为你献上女神的祈祷。"),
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

        // Each late-game trick gets its own two percentage points. Removing a
        // candidate never increases the odds of the other, even on a reroll.
        private Proposal DrawRule()
        {
            var options = new List<Proposal>();
            int rareRoll = Story==4 ? rng.Next(100) : -1;
            foreach (var p in Proposal.List)
            {
                if (Tier < p.Min || Tier > p.Max || p == Pending || p == Active) continue;
                if (hand.Count == 0 && (p.Kind==Trick.Chaos || p.Kind==Trick.Hangover ||
                    p.Kind==Trick.Limit || p.Kind==Trick.Tax || p.Kind==Trick.Fog)) continue;
                if (p.Kind==Trick.Astar)
                {
                    if (Guest>=2 && rareRoll>=98) return p;
                    continue;
                }
                if (p.Kind==Trick.Blessing)
                {
                    if (rareRoll>=96 && rareRoll<98) return p;
                    continue;
                }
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

        private readonly CardHand hand = new CardHand();
        public IReadOnlyList<Card> Hand => hand;
        public int Tax => Current == Trick.Tax ? 10 : 0;
        public int Minimum => Current==Trick.Fog ? 20 : 0;
        public Card Allowed { get; private set; }
        public string Notice { get; private set; } = "";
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
        private int penalty, kiss, shards;
        readonly List<int> stimulants = new List<int>();

        private void StartRound()
        {
            Skipped = Transferred = twice = Pair = half = MustPick = false;
            FirstCup=-1;
            stimulants.Clear();
            kiss=shards=0;
            Allowed=Card.None;
            if (Current==Trick.Limit)
            {
                var options=new List<Card>();
                foreach(var c in hand) if (!Tricks.Passive(c)) options.Add(c);
                if(options.Count>0) Allowed=options[rng.Next(options.Count)];
            }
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
                if (!Tricks.Passive(hand[i])) hand[i] = RandomCard();
        }

        public int Need(Card c,int level=1)
        {
            int n=c==Card.Clock || c==Card.Bless ? 10 : c==Card.Inspect || c==Card.Boost ? 1 : 2;
            n=c==Card.Kiss?PlayerLimit-5+level:n+12*(level-1);
            return Math.Max(0,n+Minimum-3*Powers.Rank[Souls.Blessed]);
        }
        // F9 grants are local to this duel. Don't unlock souls or alter reward draws.
        readonly HashSet<Card> debugCards = new HashSet<Card>();
        bool debugOverflow;
        internal bool GiveDebugCard(Card card)
        {
            if ((Phase!=Stage.Bottles && Phase!=Stage.Cups) || CoinPending ||
                card<=Card.None || card>Card.Liver) return false;
            hand.Add(card);
            debugCards.Add(card);
            debugOverflow=hand.Count>HandLimit;
            return true;
        }

        public int Power(Card c)
        {
            int rank=Powers.Unlocked(c);
            if (rank==0 && debugCards.Contains(c)) rank=1;
            while(rank>1 && Player<Need(c,rank))rank--;
            return rank;
        }
        internal string PassiveBadge(int i) => hand.Delta(i).ToString("+0;-0;0")+" · "+Loc.F("{0}轮",hand.Turns(i));

        public string SlotLabel(int i) => Tricks.Passive(hand[i])
            ? Loc.F("{0} · 剩 {1} 轮",Tricks.Name(hand[i]),hand.Turns(i)) : CardLabel(hand[i]);

        public string SlotEffect(int i) => Tricks.Passive(hand[i])
            ? Loc.F("被动 · 每杯醉意 {0}",hand.Delta(i).ToString("+0;-0;0")) : DescribeCard(hand[i]);

        public string CardLabel(Card c)
        {
            if(Tricks.Passive(c)) return Tricks.Name(c);
            int p=Power(c);
            int unlocked=Powers.Unlocked(c);
            string label=Tricks.Name(c)+" Lv."+(p==4?"MAX":p.ToString());
            if(unlocked>p)label+="/"+(unlocked==4?"MAX":unlocked.ToString());
            return label+"  "+(Player<Need(c)?Loc.T("需醉 ")+Need(c):Loc.T("可用"));
        }
        public string DescribeCard(Card c)
        {
            int p=Power(c);
            switch(c)
            {
                case Card.Inspect:return p==1?Loc.T("看一杯的酒名和度数"):Loc.F("查一杯，{0}% 再查一杯", (p-1)*30);
                case Card.Pair:return p==1?Loc.T("选两杯喝，梵喝第三杯"):Loc.F("喝两杯，{0}% 醉意减半", new[]{0,0,10,25,50}[p]);
                case Card.Cool:return Loc.F("醉意 −{0}，酒量 −{1}", (p==4?10:8), Math.Max(0,3-p));
                case Card.Bless:return Loc.F("选一杯，度数 ×{0}", p+1);
                case Card.Clock:return Loc.F("{0}% 让梵喝两杯", Math.Min(100,30+p*20));
                case Card.Kiss:return Loc.F("转移醉意，清手牌后留 {0} 张查验", p-1);
                case Card.Smash:return Loc.T("砸杯免喝")+new[]{"","", Loc.T("，一半机会得查验"),Loc.T("，得一张查验"),Loc.T("，得两张查验")}[p];
                case Card.Boost:return Loc.F("本轮每杯获得恶魔之肝，随后两轮每杯 −{0}", p);
                case Card.Heaven:return Loc.T("停下硬币变酒，速度 ")+new[]{"","100%","50%","25%","10%"}[p];
                case Card.Reset:return Loc.T("重抽手牌")+new[]{"","",Loc.T("，25% 得查验"),Loc.T("，50% 得查验"),Loc.T("，再得查验")}[p];
                case Card.Drunk: return Loc.F("被动 · 每杯醉意 {0}","+1");
                case Card.Liver: return Loc.F("被动 · 每杯醉意 {0}","-1");
                default:return "";
            }
        }

        public bool Usable(int index, int cash)
        {
            if (Phase != Stage.Cups || MustPick || CoinPending || index < 0 || index >= hand.Count ||
                (Tax > 0 && cash < Tax)) return false;
            var card = hand[index];
            return Excess==0 && !Tricks.Passive(card) && Power(card)>0 && Player>=Need(card) && (Allowed == Card.None || Allowed == card);
        }

        public bool StopCoin()
        {
            if(!CoinPending)return false;
            CoinPending=false;
            cups[CoinCup]=Bottle.Coin(Heads);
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
                    penalty+=Math.Max(0,3-p);
                    PlayerLimit=Math.Max(1,BaseLimit-penalty);
                    break;
                case Card.Heaven:
                    CoinCup=target;
                    CoinLevel=p;
                    coinElapsed=0;
                    CoinPending=true;
                    Heads=rng.Next(2)==0;
                    break;
                case Card.Bless:
                    weights[target] = (int)Math.Min(1000000L,(long)weights[target]*(p+1));
                    var side=Loc.T(target==0?"左":target==1?"中":"右");
                    Notice=(DrinkFactor(cups[target])>1 ? Loc.F("全局 ×{0}   ",Factor) : "") +
                        Loc.F("{0}杯祝福 ×{1}",side,weights[target]);
                    break;
                case Card.Clock:
                    twice = rng.Next(100)<30+20*p;
                    Notice += twice ? Loc.T(" · 梵喝两杯") : Loc.T(" · 没响");
                    MustPick = true;
                    break;
                case Card.Kiss: MustPick = Transferred = KissUsed = true; kiss=p-1; break;
                case Card.Smash:
                    MustPick=Skipped=true;
                    shards=p==4?2:p==3||p==2&&rng.Next(2)==0?1:0;
                    break;
                case Card.Boost: stimulants.Add(p); break;
                case Card.Reset:
                    if (hand.Count == 0) hand.Add(Card.Inspect);
                    RandomizeHand();
                    for (int i=0; i<hand.Count; i++) if (hand[i]==Card.Reset) hand[i]=Card.Inspect;
                    if(rng.Next(100)<new[]{0,0,25,50,100}[p])Give(Card.Inspect);
                    break;
            }
            return true;
        }

        // One face lasts 0.32 / 0.64 / 1.28 / 3.2 seconds. Pause freezes the face.
        float coinElapsed;
        public void AdvanceCoin(float dt)
        {
            if (!CoinPending || dt <= 0) return;
            float seconds = CoinLevel == 4 ? 3.2f : .32f * (1 << (CoinLevel - 1));
            coinElapsed += Math.Min(.1f,dt);
            if (coinElapsed >= seconds) { coinElapsed -= seconds; Heads = !Heads; }
        }

        readonly List<Card> draws = new List<Card>(3);
        public IReadOnlyList<Card> Draws => draws;
        readonly List<int> sources = new List<int>();
        const int SkillDraw=-1, BasicDraw=0;
        internal string DrawSource(int i) => sources[i]==BasicDraw ? Loc.T("随机基础牌") :
            sources[i]==SkillDraw ? Loc.T("技能赠牌") : Loc.F("{0}赠牌",Bottle.Get(sources[i]).Name);
        void ClearDraws(){draws.Clear();sources.Clear();}

        internal string GiftPreview(int index)
        {
            if(Phase!=Stage.Bottles || index<0 || index>=3 || At(index).Gift==Card.None)return "";
            var drink=At(index);
            return drink.Name+" · "+Tricks.Name(drink.Gift)+"\n"+DescribeCard(drink.Gift);
        }

        public int HandLimit => Powers.HandSize + (Level >= 20 ? 5 : Level >= 16 ? 4 :
            Level >= 11 ? 3 : Level >= 6 ? 2 : Level >= 2 ? 1 : 0);
        public int Excess => (Phase == Stage.Reveal || debugOverflow) ? Math.Max(0,hand.Count-HandLimit) : 0;
        public const int DiscardCredit = 20;
        internal static int CandleCapacity(int level) => level>=10 ? 3 : level>=6 ? 2 : level>=3 ? 1 : 0;
        internal int CandlesSpent {get;set;}
        internal int CandleLimit => CandleCapacity(Phase==Stage.Win ? Level : EntryLevel);
        internal int Candles => Math.Max(0,CandleLimit-CandlesSpent);
        internal LossState Loss {get;set;}
        internal bool CanExitRestroom => Loss==LossState.Restroom || Loss==LossState.Tainted;
        internal bool VisitMirror(bool enter)
        {
            if (Phase!=Stage.Perdition || Loss!=(enter?LossState.Restroom:LossState.Mirror)) return false;
            Loss=enter?LossState.Mirror:LossState.Restroom;
            return true;
        }

        internal string Stakes => Loc.F("玩家 Lv.{0}   ",EntryLevel) +
            (Powers.Rank[Souls.Curse]>=3 ? Loc.T("诅咒已满，败北无法续命") :
             Casual && Candles==0 ? Loc.T("休闲模式 · 败北可安全返回当铺") :
             CandleLimit==0 ? Loc.T("3 级解锁蜡烛，败北将结束本局") :
             Candles==0 ? Loc.T("没有蜡烛，败北将结束本局") : Loc.F("蜡烛 {0}   先醉消耗一根，同醉免费重赛",Candles));
        internal string Rescue => Loc.F("一根蜡烛熄灭了。还剩 {0} 根。",Candles);
        internal string MirrorPrice => Loc.F("购买{0}（{1} 点）",Powers.Name(Souls.Curse),Souls.Price(Souls.Curse));
        internal string LossReason => Loss==LossState.SafeReturn ? Loc.T("休闲模式 · 败北可安全返回当铺") :
            Loss==LossState.Frozen ? Loc.T("门把手结了冰。") : Loc.T("没有可用的蜡烛。");

        static string Say(string cn, string tw, string en) => Loc.Current == Language.English ? en :
            Loc.Current == Language.Traditional ? tw : cn;
        public static string Drop => Say("弃牌","棄牌","Discard");
        public static string Back => Say("返回","返回","Back");
        public static string Restroom => Say("洗手间","洗手間","Restroom");
        public static string Mirror => Say("你的灵魂将被玷污。仍要与镜中的灵魂交易吗？",
            "你的靈魂將被玷污。仍要與鏡中的靈魂交易嗎？","Your soul will be tainted. Make a deal with the soul in the mirror?");
        public static string Tainted => Say("你的灵魂被玷污了。","你的靈魂被玷污了。","Your soul has been tainted.");
        public string Offer => Excess == 0 ? Drop : $"{hand.Count}/{HandLimit} · " +
            Say($"还需弃 {Excess} 张",$"還需棄 {Excess} 張",$"Discard {Excess}");
        public string DropLabel => $"{Drop} (+{DiscardCredit})";
        internal static Card BasicReward(int roll) => roll < 70 ? Card.Inspect : roll < 90 ? Card.Pair : Card.Cool;

        // Preserve the original roll intervals when no duplicate weights apply.
        internal (double pair,double cool) BasicWeights()
        {
            double pair=20,cool=10;
            foreach(var c in hand)
                if(c==Card.Pair)pair*=.7;
                else if(c==Card.Cool)cool*=.7;
            return (pair,cool);
        }

        private Card DrawBasic()
        {
            var (pair,cool)=BasicWeights();
            if(pair==20 && cool==10)return BasicReward(rng.Next(100));
            double ticket=rng.Next(1000000)*(70+pair+cool)/1000000;
            return ticket<70 ? Card.Inspect : ticket<70+pair ? Card.Pair : Card.Cool;
        }

        public bool Discard(int slot, out int delta)
        {
            delta = 0;
            if (Excess == 0 || slot < 0 || slot >= hand.Count) return false;
            delta = DiscardCredit;
            hand.RemoveAt(slot);
            if (hand.Count<=HandLimit) debugOverflow=false;
            Net += delta;
            HandPage = 0;
            return true;
        }

        private void Give(Card c,int rank=1,int source=SkillDraw)
        {
            draws.Add(c);
            sources.Add(source);
            hand.Add(c,rank);
        }

        private void DrawCup(int index)
        {
            Give(DrawBasic(),source:BasicDraw);
            Card gift = cups[index].Gift;
            if (gift != Card.None) Give(gift,source:cups[index].Id);
            foreach(int rank in stimulants) Give(Card.Liver,rank);
        }

        private void FinishHand()
        {
            ClearDraws();
            hand.FinishRound();
            if(Transferred){
                hand.Clear();
                for(int n=0;n<kiss;n++)Give(Card.Inspect);
                return;
            }
            if (!Skipped)
            {
                if (Pair) DrawCup(FirstCup);
                DrawCup(MyCup);
            }
            for(int i=0;i<shards;i++)Give(Card.Inspect);
        }
    }
}
