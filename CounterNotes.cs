using System;

namespace SaturdayTrick
{
    // Canvas units, centred origin, y increases up. The first native choice
    // is anchored at its top edge. Keep 14 px between its edge and the card.
    internal readonly struct CounterGeometry
    {
        public readonly float X,Y,Scale,Drop;
        public CounterGeometry(float width, float height, float choiceTop, float choiceScale)
        {
            Scale = Math.Min(height/1080f,width/1400f);
            float room = choiceTop + height*.5f - 85*choiceScale;
            Drop = Math.Max(0,Math.Min(room,34*Scale));
            Y = choiceTop + 90*Scale - Drop;
            float hud = Math.Min(height/720f,width/1040f);
            float left = .5f*width - Math.Max(144f*hud,.186f*width) - 142f*hud;
            X = Math.Min(-4*Scale,left-316*Scale);
        }
    }

    internal static class CounterNotes
    {
        internal static string Payout(Duel d) =>
            Loc.F(d.Phase==Stage.Tie?"平局 +{0}":"胜利 +{0}",d.WinBonus) +
            (d.OverkillBonus>0 ? Loc.F("   超醉 +{0}",d.OverkillBonus) : "");

        public static string Describe(Duel d, bool demo, int balance, int payment, bool saved)
        {
            if (d.Phase == Stage.Left) return "";
            string units = demo ? Loc.T("筹码") : Loc.T("信用点");
            string notes = Loc.F("第 {0} 轮   梵诡 {1}/3", d.Round, Math.Min(3,d.Progress));
            if (d.Active != null && d.Phase != Stage.Rule) notes += "   " + d.Active.Name;
            if (d.Phase == Stage.Rule) notes = Loc.F("梵诡   更改 {0}   余 {1}", d.RulePrice, balance);
            if (d.DropsFragment) notes += "   " + Loc.T("回店领取女神碎片");
            if (payment > 0) notes += Loc.F("\n已付 {0} {1}", payment, units);
            if (d.Phase == Stage.Bottles && d.Round == 1 && d.Changes == 0 && !demo)
                notes += "\n"+d.Stakes;
            if (d.Phase == Stage.Cups || d.Phase == Stage.Reveal || d.Finished)
                notes += "\n"+Loc.F("挑战已到账  {0} +{1}",units,d.Reward);
            if (d.Phase == Stage.Cups && d.Notice.Length > 0) notes += "\n" + d.Notice;
            if (d.Finished || d.Phase == Stage.Reveal)
            {
                if (d.LastBonus>0) notes += "\n"+Payout(d)+$"   {units} +{d.LastBonus}";
                if (d.Phase != Stage.Reveal)
                {
                    notes += d.XP == d.Rules.MaxXP && d.LastXP == 0 ? Loc.T("\n已满级") : Loc.F("\n经验 +{0}", d.LastXP);
                    if (d.LevelUp) notes += Loc.F("   Lv.{0}   酒量 {1}", d.Level, d.PlayerLimit);
                    if (!demo && d.Phase==Stage.Win) notes += Loc.F("   蜡烛 {0}",d.Candles);
                    if (!saved) notes += Loc.T("\n经验仅保存在本局");
                }
            }
            if (d.Loss==LossState.Mirror) notes+="\n"+d.Powers.Effect(Souls.Curse);
            if (demo) notes += Loc.F("\n预演 · 余 {0} · 不存进度", balance);
            return notes;
        }
    }
}
