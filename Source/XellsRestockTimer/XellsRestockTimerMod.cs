using HarmonyLib;
using Verse;

namespace XellsRestockTimer
{
    public class XellsRestockTimerMod : Mod
    {
        public XellsRestockTimerMod(ModContentPack content) : base(content)
        {
        }
    }

    [StaticConstructorOnStartup]
    internal static class HarmonyBootstrap
    {
        static HarmonyBootstrap()
        {
            var harmony = new Harmony("Xellzul.XellsRestockTimer");
            harmony.PatchAll();
            Log.Message("[Xell's Restock Timer] Loaded.");
        }
    }
}
