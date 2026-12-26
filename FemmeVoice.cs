using System;
using System.Collections.Generic;
using L = SaturdayTrick.FemmeLines;

namespace SaturdayTrick
{
    // One instance for normal play, one for rehearsals. Never draw from Duel's deck.
    internal sealed class FemmeVoice
    {
        private readonly Random rng;
        private sealed class Bag { public int[] Order; public int Left; public int Previous = -1; }
        private readonly Dictionary<string[], Bag> bags = new Dictionary<string[], Bag>();
        private int lastSeat = -1, consecutive;
        private bool commentedOnSeat;
        private static readonly string[] Seats = { "左边", "中间", "右边" };
        public FemmeVoice(Random rng) { this.rng = rng; }

        internal string Draw(string[] lines)
        {
            if (!bags.TryGetValue(lines, out var bag))
            {
                bag = new Bag { Order = new int[lines.Length] };
                bags.Add(lines, bag);
            }
            if (bag.Left == 0)
            {
                bag.Left = lines.Length;
                for (int i=0; i<bag.Left; i++) bag.Order[i] = i;
                for (int i=bag.Left-1; i>0; i--)
                {
                    int j = rng.Next(i+1);
                    (bag.Order[i],bag.Order[j]) = (bag.Order[j],bag.Order[i]);
                }
                int end = bag.Left - 1;
                if (end > 0 && bag.Order[end] == bag.Previous)
                    (bag.Order[0],bag.Order[end]) = (bag.Order[end],bag.Order[0]);
            }
            bag.Previous = bag.Order[--bag.Left];
            return Loc.T(lines[bag.Previous]);
        }

        public string Arrive(Duel d, bool practice, bool returning)
        {
            lastSeat = -1;
            consecutive = 0;
            commentedOnSeat = false;
            if (practice) return Draw(L.Rehearse);
            if (!returning && d.NextStep == 0) return Loc.T(L.First);
            if (d.NextStep == 0) return Draw(L.Waited);
            if (d.NextStep >= 3 && rng.Next(4) != 0) return Draw(L.Familiar);
            return Draw(L.Welcome);
        }

        public string Swap(Duel d, int oldRack)
        {
            if (d.Changes >= 3 && d.Changes % 2 == 1) return Draw(L.Fussy);
            if (oldRack == d.RackKey) return Draw(L.Same);
            return Draw(d.LastChangeFree ? L.Free : L.Paid);
        }

        public string Pour(Duel d)
        {
            if (d.Current == Trick.Final) return Loc.T("这杯是水。唔……\n咦？刚刚指的是哪杯来着？");
            if (d.PlayerLimit - d.Player == 1) return Draw(L.LastSip);
            if (d.StrongCount == 0) return Draw(L.Gentle);
            if (d.StrongCount == 3) return Draw(L.Fierce);
            return Draw(d.Round == 1 ? L.FirstGlass : L.Pick);
        }

        public string React(Duel d, bool practice)
        {
            if (d.Phase==Stage.Tie) return Loc.T("咦，我们一起醉倒了？\n那就再来一局吧！");
            if (d.Phase == Stage.Perdition)
                return Draw(practice ? L.DemoLoss : L.Yours);
            if (d.Phase == Stage.Win)
            {
                if (d.LevelUp) return Draw(L.Stronger);
                if (d.NextStep>1 && rng.Next(2)==0) return Draw(L.LostAgain);
                return Draw(d.Round == 1 ? L.OneGlass : L.Lost);
            }
            if(d.Pair)return Loc.T("咕嘟……欸？\n你还真一口气喝光了呀！");
            consecutive = d.MyCup == lastSeat ? consecutive + 1 : 1;
            lastSeat = d.MyCup;
            bool her = d.Guest * 5 >= d.GuestLimit * 4;
            bool you = d.Player * 5 >= d.PlayerLimit * 4;
            if (her && you) return Draw(L.CloseTogether);
            if (you && d.PlayerLimit - d.Player != 1) return Draw(L.YourLimit);
            if (her) return Draw(L.HerLimit);
            if (consecutive >= 3 && !commentedOnSeat)
            {
                commentedOnSeat = true;
                string side = Loc.T(Seats[d.MyCup]);
                return Loc.F("又是{0}……\n好！下次我也站在{0}。这样你就会选我了吧？", side);
            }
            if (d.Skipped) return Loc.T("啊——！我的杯子！\n……那你下次就用我的喝吧？");
            if (d.Transferred) return Loc.T("唔……刚才那口，\n明明是你喝下去的呀……");
            if (d.ExtraCup >= 0) return Loc.T("一杯、两杯……欸？\n怎么两杯都让我给喝了？");
            if (d.Current == Trick.Decree) return Loc.T("奇怪……我刚才明明都有点晕了的。");
            if (d.StrengthAt(d.HerCup) < 0) return Loc.T("咕嘟……\n水？谁往我的酒里兑了水呀？！");
            if (d.StrengthAt(d.MyCup) < 0) return Loc.T("好喝吗？\n……噗，你那杯是水啦！");
            bool mineStrong = d.VisibleBottle(d.MyCup).Strong;
            bool hersStrong = d.VisibleBottle(d.HerCup).Strong;
            if (mineStrong) return Draw(hersStrong ? L.StrongStrong : L.StrongMild);
            if (hersStrong) return Draw(L.MildStrong);
            return Draw(d.StrongCount == 1 && rng.Next(2) == 0 ? L.LeftStrong : L.MildMild);
        }

        public string Continue(Duel d)
        {
            if (d.PlayerLimit - d.Player == 1) return Draw(L.BeforeLast);
            return Draw(d.Round >= 4 && (d.Round % 3 == 1 || rng.Next(5) == 0) ? L.Quiet : L.More);
        }
        public string Leave(Duel d, bool practice)
        {
            if (practice) return Loc.T(L.DemoBye);
            if (d.Wins > 0) return Draw(L.Goodbye);
            return Draw(d.Changes > 0 ? L.PutBack : L.Decline);
        }
    }
}
