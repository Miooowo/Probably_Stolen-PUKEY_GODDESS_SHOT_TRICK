namespace SaturdayTrick
{
    internal static class SoulInput
    {
        internal static bool YieldToMenu()
        {
            var ui=StoreUIManager.Instance;
            if(ui==null || TableController.Paused())return true;
            var menu=ui.escapeUIManager!=null?ui.escapeUIManager.menuPanel:null;
            // activeSelf also covers the transition before the canvas becomes visible.
            return (menu!=null && menu.activeSelf) || KeyBindHelper.GetBackDown();
        }
    }
}
