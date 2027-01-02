using System;

namespace SaturdayTrick
{
    internal enum BarMove
    {
        None, Swap, Pour, Pick, Hand, Close, Card, Stop, Next, Agree, Rules, Help,
        Return, Stay, Ice, Bargain, Continue, Follow, Discard, Page, InspectMirror, LeaveMirror, Escape, Preview, BottleInfo, Guide
    }

    // View state only. Duel owns the rack, shuffle, hand, odds and rewards for both venues.
    internal sealed class BarDuel
    {
        internal readonly Duel Match;
        readonly FemmeVoice voice = new FemmeVoice(new Random());
        internal int Revision { get; private set; }
        internal const int CardsPerPage = 5;
        internal int Start { get; private set; }
        bool fromHand;
        internal bool Inline => Match.Phase == Stage.Cups && CanUseHand;
        internal bool Cards { get; private set; }
        internal bool Help { get; private set; }
        internal bool Guide { get; private set; }
        internal bool Saved = true;
        internal int Target { get; private set; } = -1;
        internal string Comment { get; private set; }
        internal Language Spoken { get; private set; }
        internal bool FreeToLeave => Match.Phase == Stage.Bottles && Match.Round == 1 && Match.Rematches==0;
        internal void RefreshLoss() => Revision++;
        internal bool CanUseHand => !Help && !Cards && Target < 0 &&
            (Match.Phase == Stage.Bottles || Match.Phase == Stage.Cups && !Match.MustPick ||
             Match.Phase == Stage.Reveal && Match.Excess > 0) &&
            !Match.CoinPending && Match.Hand.Count != 0;
        int farewell;
        bool FirstWin => Match.Phase == Stage.Win && Match.NextStep == 1;
        internal bool MoreLines => FirstWin && farewell+1 < FemmeStory.FirstLoss.Length;
        internal BarDuel(Duel match)
        {
            Match=match;
            Cards=match.Excess>0;
        }

        internal void RefreshHand()
        {
            if (Match.Excess>0)
            {
                Guide=Help=false;
                Cards=true;
            }
            if (Cards) Start=(Match.Hand.Count-1)/CardsPerPage*CardsPerPage;
            Revision++;
        }

        internal bool Choose(BarMove move, int slot, int cash, out int delta)
        {
            delta = 0;
            var d = Match;
            if (Cards && d.Excess>0 && move!=BarMove.Discard && move!=BarMove.Page) return false;
            if (Guide)
            {
                if(move!=BarMove.Close)return false;
                Guide=false;
                Revision++;
                return true;
            }
            if (Help && move != BarMove.Close) return false;
            if(move==BarMove.Guide)
            {
                if(Cards || d.CoinPending || (d.Phase!=Stage.Bottles && d.Phase!=Stage.Cups))return false;
                Guide=true;
                Revision++;
                return true;
            }
            if (Cards && move != BarMove.Close && move != BarMove.Card && move != BarMove.Discard && move != BarMove.Page) return false;
            if (d.Phase==Stage.Perdition) return false;
            if (Target >= 0 && move != BarMove.Close && move != BarMove.Pick) return false;
            if (d.CoinPending && move != BarMove.Stop) return false;
            string line = null;
            switch (move)
            {
                case BarMove.Help:
                    Help = true;
                    break;
                case BarMove.Swap:
                    int oldRack = d.RackKey;
                    if (!d.Change(cash, out delta)) return false;
                    line = voice.Swap(d, oldRack);
                    break;
                case BarMove.Pour:
                    if (!d.Lock(out delta)) return false;
                    line = voice.Pour(d);
                    break;
                case BarMove.Hand:
                    if (!CanUseHand) return false;
                    Start = 0;
                    Cards = true;
                    break;
                case BarMove.Close:
                    if (!Help && !Cards && Target < 0) return false;
                    Cards = Target >= 0 && fromHand;
                    Target = -1;
                    Help = false;
                    break;
                case BarMove.Page:
                    if ((!Cards && !Inline) || d.Hand.Count<=CardsPerPage) return false;
                    Start = Start+CardsPerPage >= d.Hand.Count ? 0 : Start+CardsPerPage;
                    break;
                case BarMove.Discard:
                    if (!Cards || slot<Start || slot>=Start+CardsPerPage || !d.Discard(slot,out delta)) return false;
                    if (Start>=d.Hand.Count) Start=0;
                    Cards = d.Excess>0;
                    break;
                case BarMove.Card:
                    if ((!Cards && !Inline) || slot<Start || slot>=Start+CardsPerPage || !d.Usable(slot,cash)) return false;
                    fromHand=Cards;
                    if (Tricks.Target(d.Hand[slot])) Target = slot;
                    else if (!d.Use(slot,-1,cash,out delta)) return false;
                    Cards = false;
                    break;
                case BarMove.Pick:
                    if (d.Phase != Stage.Cups || slot < 0 || slot > 2 || d.FirstCup == slot) return false;
                    if (Target >= 0)
                    {
                        if (!d.Use(Target,slot,cash,out delta)) return false;
                        Target = -1;
                    }
                    else
                    {
                        if (!d.Drink(slot,out delta)) return false;
                        if (d.Phase != Stage.Cups) line = voice.React(d,false);
                    }
                    break;
                case BarMove.Stop:
                    if (!d.StopCoin()) return false;
                    break;
                case BarMove.Next:
                    if(d.Phase==Stage.Tie)
                    {
                        if(!d.Rematch())return false;
                        line=Loc.T("这局算平手，再来！");
                        break;
                    }
                    if (!d.Next()) return false;
                    if (d.Phase == Stage.Bottles) line = voice.Continue(d);
                    break;
                case BarMove.Continue:
                    if (!MoreLines) return false;
                    farewell++;
                    break;
                case BarMove.Rules:
                    if (!d.Reroll(cash,out delta)) return false;
                    break;
                case BarMove.Agree:
                    if (!d.Accept()) return false;
                    line = voice.Continue(d);
                    break;
                default: return false;
            }
            if (Start >= d.Hand.Count || move == BarMove.Next || move == BarMove.Pour) Start=0;
            if (line != null || move == BarMove.Next)
            {
                Comment = line;
                Spoken = Loc.Current;
            }
            Revision++;
            return true;
        }

        internal string Speech()
        {
            if (Match.Phase==Stage.Tie) return Loc.T("咦，我们一起醉倒了？\n那就再来一局吧！");
            if (Match.Loss==LossState.SafeReturn) return Loc.T("休闲模式 · 败北可安全返回当铺");
            if (FirstWin) return Loc.T(FemmeStory.FirstLoss[farewell]);
            if (Match.BackRoom) return Loc.T("……腿使不上劲了。\n亲爱的，扶我回房间，好不好？");
            if (Match.Phase == Stage.Rule) return Match.Pending.Line;
            if (Match.CoinPending) return Loc.T("猜猜看，落在我手里的是哪一面？");
            if (Cards) return Loc.T("藏了什么好东西呀？\n给我也看一眼嘛～");
            if (Target >= 0) return Loc.T("嗯？你指的是哪杯？");
            if (Match.Phase == Stage.Cups)
            {
                if (Match.FirstCup >= 0) return Loc.T("再挑一杯嘛。剩下的归我。");
                if (Match.Skipped) return Loc.T("喂，等等！你想拿我的杯子干嘛？");
                if (Match.Pair) return Loc.T("欸，亲爱的要喝两杯？那你先挑。");
            }
            if (Comment != null && Loc.Current == Spoken) return Comment;
            if (Match.Phase == Stage.Win) return Loc.T("胜利");
            if (Match.Phase == Stage.Perdition) return Loc.T("“这样就能永远在一起了吧？”");
            return Loc.T("我们两人永远干杯下去吧？");
        }
    }
}
