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
        public static string Describe(Duel d, bool demo, int balance, int payment, bool saved)
        {
            if (d.Phase == Stage.Left) return "";
            string units = demo ? "筹码" : "信用点";
            string notes = $"第 {d.Round} 轮   梵诡 {Math.Min(3,d.Progress)}/3";
            if (d.Active != null && d.Phase != Stage.Rule) notes += "   " + d.Active.Name;
            if (d.Phase == Stage.Rule) notes = $"梵诡   更改 {d.RulePrice}   余 {balance}";
            if (payment > 0) notes += $"\n已付 {payment} {units}";
            if (d.Phase == Stage.Bottles && d.Round == 1 && d.Changes == 0 && !demo)
                notes += "\n你先醉或同醉将结束本局";
            if (d.Phase == Stage.Cups && d.Notice.Length > 0) notes += "\n" + d.Notice;
            if (d.Liver > 0) notes += $"\n恶魔之肝   −{d.Liver}";
            if (d.Phase == Stage.Win || d.Phase == Stage.Perdition || d.Phase == Stage.Reveal)
            {
                notes += $"\n{units} +{d.Reward}";
                if (d.LastBonus > 0) notes += $"   喝吐 +{d.LastBonus}";
                if (d.Phase != Stage.Reveal)
                {
                    notes += d.XP == d.Rules.MaxXP && d.LastXP == 0 ? "\n已满级" : $"\n经验 +{d.LastXP}";
                    if (d.LevelUp) notes += $"   Lv.{d.Level}   酒量 {d.PlayerLimit}";
                    if (!saved) notes += "\n经验仅保存在本局";
                }
            }
            if (demo) notes += $"\n预演 · 余 {balance} · 不存进度";
            return notes;
        }
    }
}
