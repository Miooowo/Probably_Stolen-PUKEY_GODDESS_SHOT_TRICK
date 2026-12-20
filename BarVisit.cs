namespace SaturdayTrick
{
    internal enum BarPage { Entrance, Approaching, Counter, Choices, Toast, Duel }
    internal enum BarAction { Talk, Arrive, Back, Sip, Continue, Challenge }

    // Keep a single duel for this outing. Closing the dialogue does not re-deal
    // the bottles, redraw a soul card, or discard the opening drink.
    internal sealed class BarVisit
    {
        internal Duel Match { get; }
        internal BarDuel Table { get; private set; }
        internal int LastFrame => lastFrame;
        internal BarPage Page { get; private set; }
        internal bool CanSip => Page == BarPage.Choices && Match.CanSip;
        int lastFrame = -1;

        internal BarVisit(Duel match) => Match = match;

        internal bool GiveCard(Card card)
        {
            if (Table!=null && Table.Target>=0) return false;
            if (!Match.GiveDebugCard(card)) return false;
            Table?.RefreshHand();
            return true;
        }

        internal string Line => Page == BarPage.Toast
            ? Loc.T("小酌一杯，就是只喝一点点的意思对吧？\n那把一点点凑成一大堆……就能喝好多啦！")
            : Match.Player > 0
                ? Loc.T("嘻嘻。亲爱的，准备好干杯了吗？")
                : Loc.T("亲爱的，等不及想要继续了吗？\n还是说，心里有什么顾虑吗？");
        internal string Round => Loc.F("剧情等级 {0}    轮 {1}", Match.Story, Match.Round);
        internal string Values => Loc.F("梵  {0}/{1}       你  {2}/{3}",
            Match.Guest, Match.GuestLimit, Match.Player, Match.PlayerLimit);

        internal bool Apply(BarAction action, int frame)
        {
            if (frame == lastFrame) return false;
            switch (Page, action)
            {
                case (BarPage.Entrance, BarAction.Talk):
                    Page = BarPage.Approaching;
                    break;
                case (BarPage.Approaching, BarAction.Arrive):
                case (BarPage.Counter, BarAction.Talk):
                    Page = BarPage.Choices;
                    break;
                case (BarPage.Choices, BarAction.Sip) when Match.Sip():
                    Page = BarPage.Toast;
                    break;
                case (BarPage.Choices, BarAction.Challenge):
                    Table = new BarDuel(Match);
                    Page = BarPage.Duel;
                    break;
                case (BarPage.Choices, BarAction.Back):
                case (BarPage.Toast, BarAction.Continue):
                    Page = BarPage.Counter;
                    break;
                case (BarPage.Counter, BarAction.Back):
                    Page = BarPage.Entrance;
                    break;
                default: return false;
            }
            lastFrame = frame;
            return true;
        }
    }
}
