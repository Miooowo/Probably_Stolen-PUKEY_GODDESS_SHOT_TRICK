using System;

namespace SaturdayTrick
{
    internal enum Stage { Bottles, Cups, Reveal, Win, Perdition, Left, Rule }

    internal enum LossState { Pending, NoCandle, Tie, Frozen, Restroom, Mirror, Tainted }

    // One instance per visit. Never consume the base game's global random stream.
    internal sealed partial class Duel
    {
        public Progression Rules { get; }
        public int XP { get; private set; }
        public int PendingXP { get; private set; }
        public int LastXP { get; private set; }
        public int Level => Rules.LevelAt(XP);
        // Final XP is awarded after the drink. It cannot retroactively save a loss.
        internal int EntryLevel { get; }
        public bool LevelUp { get; private set; }
        public int PlayerLimit { get; private set; }
        public int GuestLimit { get; private set; }
        public int NextStep { get; private set; }
        public readonly int Story;
        public bool Practice {get;internal set;}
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
            EntryLevel = Level;
            NextStep = Math.Min(Rules.LastStep, Math.Max(0, step));
            Story = Math.Min(5,1+Math.Max(0,step)/3);
            Powers = powers ?? new Souls();
            PlayerLimit = 14 + Level + Powers.Capacity;
            int startingCards = Level >= 15 ? 2 : Level >= 6 ? 1 : 0;
            for (int i=0;i<startingCards;i++) hand.Add(BasicReward(rng.Next(100)));
            if (Powers.Rank[Souls.Blessed]>0) hand.Add(rng.Next(2)==0?Card.Pair:Card.Cool);
            GuestLimit = NextGuestLimit;
            Deal();
        }

        public static bool Due(int day, int visitedDay, bool inQueue) =>
            day > 0 && day % 7 == 6 && day != visitedDay && !inQueue;

        // The bar's aperitif is not a scored cup: no XP, trick counter or payout.
        internal bool CanSip => Phase == Stage.Bottles && Round == 1 && Changes == 0 &&
            Player == 0 && Guest == 0;

        internal bool Sip()
        {
            if (!CanSip) return false;
            Player++;
            Guest++;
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
                Points += rack[i].Degree * Factor;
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
        public int StrengthAt(int i) => !StrengthKnown(i) ? 0 : Phase==Stage.Bottles ? rack[i].Degree*Factor : Pour(i);
        internal string CupFormula(int i)
        {
            if (!StrengthKnown(i) || Phase==Stage.Bottles || (Factor==1 && weights[i]==1)) return "";
            string global = Factor>1 ? " ×"+Factor : "";
            string local = weights[i]>1 ? " ×"+weights[i] : "";
            return $"{cups[i].Degree}{global}{local} = {Pour(i)}";
        }
        internal string CoinPreview => (Heads ? Loc.T("天堂   水   −3") : Loc.T("地狱   生命之水   +9")) +
            (Factor==1 ? "" : $" ×{Factor} = {(Heads ? -3 : 9)*Factor}");
        public string GlassName(int i) => !Visible(i) ? Loc.T("？") : VisibleBottle(i).Name + " " + StrengthAt(i);
        private int Pour(int i) => cups[i].Degree * Factor * weights[i];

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
            PendingXP = Math.Min(Rules.MaxXP-XP, PendingXP+Math.Max(0,amount));
            HerDrink(HerCup);
            if (twice)
            {
                ExtraCup = 3-MyCup-HerCup;
                HerDrink(ExtraCup);
            }
            if (Current == Trick.Blessing && amount <= Pour(HerCup))
            {
                penalty += 10;
                PlayerLimit = Math.Max(1,14+Level+Powers.Capacity-penalty);
            }
            if (Current == Trick.Last && Guest >= GuestLimit && Guest < GuestLimit+10)
                Guest = Math.Max(0,GuestLimit-6);
            FinishHand();
            // A simultaneous knockout is a loss. The bottle payout is separate.
            Phase = Player >= PlayerLimit ? Stage.Perdition :
                    Guest >= GuestLimit ? Stage.Win : Stage.Reveal;
            if (Phase == Stage.Win)
            {
                Wins++;
                int multiplier = Factor * Powers.Income;
                WinBonus = (Player + Guest) * 2 * multiplier;
                if (Overkill) OverkillBonus = (Guest - GuestLimit) * 5 * multiplier;
                NextStep = Math.Min(Rules.LastStep, NextStep+1);
            }
            delta = LastBonus;
            Net += delta;
            if (Phase == Stage.Win || Phase == Stage.Perdition)
            {
                int before = Level;
                LastXP = PendingXP;
                XP += LastXP;
                PendingXP = 0;
                LevelUp = Level > before;
                if (Phase == Stage.Win) PlayerLimit = Math.Max(1,14 + Level + Powers.Capacity - penalty);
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
            draws.Clear();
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
            if (Phase != Stage.Win && !(Phase == Stage.Bottles && Round == 1)) return false;
            Phase = Stage.Left;
            return true;
        }
    }
}
