namespace SaturdayTrick
{
    // Both shots use a single 16:9 stage, measured from its centre, positive Y up.
    internal static class HellBarLayout
    {
        internal const int Width = 2336, Height = 1314;
        internal const int ActorX = -21, ActorY = -35, ActorW = 524, ActorH = 538;
        internal const int BackX = -1006, BackY = 553, BackW = 234, BackH = 76;
        internal const int FaceX = 384, FaceY = -46, FaceW = 1760, FaceH = 1318;
        internal const int LineX = 0, LineY = 547, LineW = 1250, LineH = 124;
        internal const int RibbonX = 790, RibbonY = 380, RibbonW = 606, RibbonH = 50;
        internal const int ChallengeY = 56, SipY = -62, ChoiceW = 584, ChoiceH = 102;
        internal const int ValueY = -188, ValueW = 550, ValueH = 68;
        internal static (float zoom, float x, float y) Camera(float approach)
        {
            float t = approach * approach * (3 - 2 * approach);
            return (1 + .27f * t, -3 * t, -80 * t);
        }
    }
}
