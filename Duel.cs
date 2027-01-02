using System;

namespace SaturdayTrick
{
    internal enum Stage { Bottles, Cups, Reveal, Win, Tie, Perdition, Left, Rule }

    internal enum LossState { Pending, NoCandle, SafeReturn, Frozen, Restroom, Mirror, Tainted }

    // One instance per visit. Never consume the base game's global random stream.
    internal sealed partial class Duel
    {
        public Progression Rules { get; }
        public int XP { get; private set; }
        public int PendingXP { get; private set; }
        public int LastXP { get; private set; }
        public int Level => Rules.LevelAt(XP);
        // Final XP is awarded after the drink. It cannot retroactively save a loss.
        internal int EntryLevel { get; private set; }
        internal bool Finished => Phase==Stage.Win || Phase==Stage.Perdition || Phase==Stage.Tie;
        internal int Rematches { get; private set; }
        internal bool Casual { get; set; }
        internal bool Addicted { get; private set; }
        internal int XPFraction { get; private set; }
        internal int AlcoholCover { get; private set; }
        internal int BaseLimit => 14 + Level + Powers.Capacity + (Addicted ? 10 : 0);

        internal void EnableAddiction(int fraction)
        {
            Addicted=true;
            XPFraction=Math.Max(0,Math.Min(99,fraction));
            PlayerLimit=BaseLimit;
        }

        private void EarnXP(int amount)
        {
            if(amount<=0)return;
            if(Addicted)
            {
                int scaled=amount*115+XPFraction;
                XPFraction=scaled%100;
                amount=scaled/100;
            }
            PendingXP=Math.Min(Rules.MaxXP-XP,PendingXP+amount);
        }

        private static int Cover(Bottle drink) => drink.Degree>=9 ? 6 : drink.Degree>=5 ? 4 : drink.Degree>0 ? 1 : 0;
        public bool LevelUp { get; private set; }
        public int PlayerLimit { get; private set; }
        public int GuestLimit { get; private set; }
        public int NextStep { get; private set; }
        public readonly int Story;
        public bool Practice {get;internal set;}
        internal bool KissUsed { get; private set; }
        internal bool DropsFragment => !Practice && Phase==Stage.Win && Story==3 &&
            Powers.Rank[Souls.ThirdKey]==0 && (KissUsed || Powers.KissVictory);
        internal string ChallengeTitle => Phase==Stage.Bottles && Round==1 && !Practice &&
            NextStep==Souls.FourthStage-1 && Powers.Rank[Souls.ThirdKey]==0
            ? Loc.T(Powers.KissVictory ? "回店领取女神碎片" : "用过「呕吐之吻」后赢下本场")
            : Loc.T("挑战加成");
        public bool Overkill => Phase==Stage.Win && Guest-GuestLimit>=10;
        public bool BackRoom => !Practice && Story>=3 && Overkill;
        public int NextGuestLimit => Rules.GuestCap(NextStep);
        public string ProgressText
        {
            get
            {
                if (Level == Progression.LevelCap) return $"Lv.{Level}   MAX";
                int threshold = Rules.Threshold(Level);
                string pending = PendingXP == 0 ? "" : $"  +{PendingXP}";
                return $"Lv.{Level}   XP {XP-threshold}/{Rules.Threshold(Level+1)-threshold}{pending}";
            }
        }
        public static readonly string[] MixNames = { "三淡", "一烈两淡", "两烈一淡", "三烈" };
        private readonly Random rng;
        private readonly int fee;
        private readonly Bottle[] rack = new Bottle[3], cups = new Bottle[3];
        private readonly bool[] known = new bool[3];
        private readonly int[] weights = new int[3];
        public Bottle At(int i) => rack[i];

        // Only read the unshuffled rack. Never reveal or reconstruct the cup mapping.
        internal string RoundBottle(int i)
        {
            var bottle=rack[i];
            return bottle.Name+"  "+Strength(bottle,1).ToString("+0;-0;0");
        }

        internal string RankInfo(Card card)
        {
            if(Tricks.Passive(card))return Loc.T("被动");
            int rank=Powers.Unlocked(card);
            if(rank==0)return Loc.T("未解锁");
            int active=Power(card);
            string level=rank==4 ? "MAX" : "Lv."+rank;
            if(Player<Need(card))return level+"  "+Loc.F("需醉酒度 {0}",Need(card));
            return active==rank ? level : level+"  "+Loc.F("生效 Lv.{0}",active);
        }

        internal string RackHint => Phase==Stage.Bottles ? Loc.T("本轮酒单") : Loc.T("选酒时的顺序，洗杯后位置已打乱");
        public int RackKey => (rack[0].Id*128 + rack[1].Id)*128 + rack[2].Id;
        public int Points { get; private set; }
        public int Matches { get; private set; }
        public int Specials { get; private set; }
        public string Multiplier => Matches == 3 ? "2" : Matches == 2 ? "1.5" : "1";
        public int ExtraCup { get; private set; } = -1;

        public Stage Phase { get; private set; }
        public int Round { get; private set; } = 1;
        public int Changes { get; private set; }
        public bool LastChangeFree { get; private set; }
        public int Wins { get; private set; }
        public int StrongCount { get; private set; }
        public int Player { get; private set; }
        public int Guest { get; private set; }
        public int MyCup { get; private set; } = -1;
        public int HerCup { get; private set; } = -1;
        public int Net { get; private set; }
        public readonly Souls Powers;
        public int ChangePrice => Changes <= Powers.Free ? 0 : fee * Factor;
        public int Reward => Bottle.Payout(Points, Matches)*Powers.Income;
        public int WinBonus { get; private set; }
        public int OverkillBonus { get; private set; }
        public int LastBonus => WinBonus + OverkillBonus;
        public string Mix => Loc.T(MixNames[StrongCount]);

        public Duel(Random rng, int fee, Progression rules, int xp, int step, Souls powers=null)
        {
            if (rng == null || fee <= 0)
                throw new ArgumentException("Invalid duel settings");
            this.rng = rng;
            this.fee = fee;
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            XP = Math.Min(Rules.MaxXP, Math.Max(0, xp));
            Powers = powers ?? new Souls();
            int battleStep=Powers.BattleStep(step);
            NextStep = Math.Min(Rules.LastStep,battleStep);
            Story = Math.Min(5,1+battleStep/3);
            StartMatch();
        }

        // Reuse the visit's soul snapshot and cash ledger. Only match-local state resets.
        private void StartMatch()
        {
            EntryLevel=Level;
            PlayerLimit=BaseLimit;
            Round=1;
            Player=Guest=Changes=Progress=Proposals=WinBonus=OverkillBonus=LastXP=AlcoholCover=0;
            LastChangeFree=LevelUp=debugOverflow=KissUsed=false;
            Active=Pending=null;
            astar=penalty=HandPage=0;
            Loss=LossState.Pending;
            hand.Clear();
            ClearDraws();
            int startingCards = Level >= 15 ? 2 : Level >= 6 ? 1 : 0;
            for (int i=0;i<startingCards;i++) hand.Add(DrawBasic());
            if (Powers.Rank[Souls.Blessed]>0) hand.Add(rng.Next(2)==0?Card.Pair:Card.Cool);
            GuestLimit = NextGuestLimit;
            StartRound();
        }

        internal bool Rematch()
        {
            if(Phase!=Stage.Tie)return false;
            Rematches++;
            StartMatch();
            return true;
        }

        public static bool Due(int day, int visitedDay, bool inQueue) =>
            day > 0 && day % 7 == 6 && day != visitedDay && !inQueue;

        // The bar's aperitif is not a scored cup: no XP, trick counter or payout.
        internal bool CanSip => Phase == Stage.Bottles && Round == 1 && Changes == 0 &&
            Player == 0 && Guest == 0 && Rematches==0;

        internal bool Sip()
        {
            if (!CanSip) return false;
            Player++;
            Guest++;
            AlcoholCover=1;
            return true;
        }

        public static int MixFor(int roll)
        {
            if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException(nameof(roll));
            return roll < 45 ? 1 : roll < 90 ? 2 : roll < 95 ? 0 : 3;
        }

        private Bottle PickBottle(bool strong)
        {
            if (Current == Trick.Final) return Bottle.Get(strong ? 40 : 30);
            if (Current == Trick.Water && !strong && rng.Next(2)==0) return Bottle.Get(30);
            if (Current == Trick.Spirit && strong && rng.Next(2)==0) return Bottle.Get(40);
            if (Current == Trick.Astar && strong == (astar >= 5) && rng.Next(2)==0)
                return Bottle.Get(120, astar);
            return Bottle.Get(Powers.BottleId(strong,rng));
        }

        private void Deal()
        {
            StrongCount = Current == Trick.Sudden ? 3 : MixFor(rng.Next(100));
            MyCup = HerCup = ExtraCup = -1;
            Points = Specials = 0;
            Notice = "";
            for (int i=0; i<3; i++)
            {
                rack[i] = PickBottle(i < StrongCount);
                Points += Strength(rack[i],1);
                if (rack[i].Gift != Card.None) Specials++;
                weights[i] = 1;
                known[i] = false;
            }
            Matches = Bottle.Matches(rack[0],rack[1],rack[2]);
            Phase = Stage.Bottles;
        }

        // All credit changes are returned to the caller exactly once.
        public bool Change(int cash, out int delta)
        {
            delta = 0;
            int price = ChangePrice;
            if (Phase != Stage.Bottles || (price != 0 && cash < price)) return false;
            LastChangeFree=price==0;
            delta = -price;
            Net += delta;
            Changes++;
            Deal();
            return true;
        }

        public bool Lock(out int delta)
        {
            delta = 0;
            if (Phase != Stage.Bottles) return false;
            Array.Copy(rack, cups, 3);
            for (int i = 2; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (cups[i], cups[j]) = (cups[j], cups[i]);
            }
            Phase = Stage.Cups;
            // Commit the displayed rack once, independent of later cup changes and the outcome.
            delta = Reward;
            Net += delta;
            return true;
        }

        public bool Visible(int i) => i >= 0 && i < 3 && Phase != Stage.Rule && Phase != Stage.Left &&
            (Phase != Stage.Cups || known[i]);

        public Bottle VisibleBottle(int i) => !Visible(i) ? default : Phase == Stage.Bottles ? rack[i] : cups[i];
        // Bless exposes the new strength, but only Inspect exposes the drink's identity.
        public bool StrengthKnown(int i) => Visible(i) || (Phase==Stage.Cups && i>=0 && i<3 && weights[i]>1);
        public int StrengthAt(int i) => !StrengthKnown(i) ? 0 : Phase==Stage.Bottles ? Strength(rack[i],1) : Pour(i);
        internal string CupFormula(int i)
        {
            if (!StrengthKnown(i) || Phase==Stage.Bottles) return "";
            int factor=DrinkFactor(cups[i]);
            if(factor==1 && weights[i]==1)return cups[i].FromCoin ? Loc.T("硬币换酒")+" "+Pour(i).ToString("+0;-0;0") : "";
            string global = factor>1 ? " ×"+factor : "";
            string local = weights[i]>1 ? " ×"+weights[i] : "";
            string op=(long)cups[i].Degree*factor*weights[i]>99 ? " → " : " = ";
            return $"{cups[i].Degree}{global}{local}{op}{Pour(i)}";
        }
        internal string CoinPreview => Heads ? Loc.T("天堂   水   −3") : Loc.T("地狱   生命之水   +9");
        public string GlassName(int i) => !Visible(i) ? Loc.T("？") : VisibleBottle(i).Name + " " + StrengthAt(i);
        private int DrinkFactor(Bottle bottle) => bottle.FromCoin ? 1 : Factor;
        private int Strength(Bottle bottle,int weight) => (int)Math.Min(99L,(long)bottle.Degree*DrinkFactor(bottle)*weight);
        private int Pour(int i) => Strength(cups[i],weights[i]);

        private int PlayerPour(int i)
        {
            int amount=Pour(i);
            return amount>0 ? Math.Max(0,amount+hand.PerCup) : amount;
        }

        private void HerDrink(int i)
        {
            Guest = Math.Max(0, Guest + (Current == Trick.Decree ? -1 : 1) * Pour(i));
            Progress += Factor;
        }

        public bool Drink(int i, out int delta)
        {
            delta = 0;
            if (Phase != Stage.Cups || CoinPending || i < 0 || i > 2) return false;
            if (Pair && FirstCup<0) { FirstCup=i; return true; }
            if (i==FirstCup) return false;
            MyCup = i;
            HerCup = Pair ? 3-i-FirstCup : (i + 1 + rng.Next(2)) % 3;
            int amount = Skipped ? 0 : Pour(i) + (Pair ? Pour(FirstCup) : 0);
            if(Pair && half && amount>0) amount/=2;
            int gain = Skipped ? 0 : PlayerPour(i) + (Pair ? PlayerPour(FirstCup) : 0);
            if(Pair && half && gain>0) gain/=2;
            if (Transferred && gain > 0) Guest += gain;
            else Player = Math.Max(0,Player+gain);
            EarnXP(amount);
            AlcoholCover=Skipped || Transferred ? 0 : Math.Max(Cover(cups[i]),Pair ? Cover(cups[FirstCup]) : 0);
            HerDrink(HerCup);
            if (twice)
            {
                ExtraCup = 3-MyCup-HerCup;
                HerDrink(ExtraCup);
            }
            // XP uses the drink's strength. The challenge compares the adjusted pours.
            if (Current == Trick.Blessing && gain <= Pour(HerCup) + (twice ? Pour(ExtraCup) : 0))
            {
                penalty += 10;
                PlayerLimit = Math.Max(1,BaseLimit-penalty);
            }
            if (Player < PlayerLimit && Current == Trick.Last && Guest >= GuestLimit && Guest < GuestLimit+10)
                Guest = Math.Max(0,GuestLimit-6);
            Phase = Player >= PlayerLimit && Guest >= GuestLimit ? Stage.Tie :
                    Player >= PlayerLimit ? Stage.Perdition :
                    Guest >= GuestLimit ? Stage.Win : Stage.Reveal;
            if (Phase==Stage.Reveal) FinishHand();
            else ClearDraws();
            if (Phase==Stage.Win || Phase==Stage.Tie)
            {
                int multiplier = Factor * Powers.Income;
                WinBonus = (Player + Guest) * 2 * multiplier;
                if (Overkill) OverkillBonus = (Guest - GuestLimit) * 5 * multiplier;
                if(Phase==Stage.Win)
                {
                    Wins++;
                    int last=Powers.Rank[Souls.ThirdKey]>0 ? Rules.LastStep : Souls.FourthStage-1;
                    NextStep = Math.Min(last,NextStep+1);
                }
            }
            delta = LastBonus;
            Net += delta;
            if (Finished)
            {
                int before = Level;
                LastXP = PendingXP;
                XP += LastXP;
                PendingXP = 0;
                LevelUp = Level > before;
                if (Phase == Stage.Win) PlayerLimit = Math.Max(1,BaseLimit - penalty);
            }
            return true;
        }

        public bool Next()
        {
            if (Phase != Stage.Reveal || Excess > 0) return false;
            LastXP = 0;
            LevelUp = false;
            Round++;
            Changes = 0;
            LastChangeFree = false;
            Active = null;
            Allowed = Card.None;
            ClearDraws();
            if (Progress >= 3)
            {
                Progress -= 3;
                Proposals++;
                Pending = DrawRule();
                Phase = Stage.Rule;
            }
            else StartRound();
            return true;
        }

        public bool Leave()
        {
            if (Phase != Stage.Win && !(Phase == Stage.Bottles && Round == 1 && Rematches==0)) return false;
            Phase = Stage.Left;
            return true;
        }
    }
}
