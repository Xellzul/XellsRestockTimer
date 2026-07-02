using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace XellsRestockTimer
{
    [HarmonyPatch(typeof(ExpandableWorldObjectsUtility), nameof(ExpandableWorldObjectsUtility.ExpandableWorldObjectsOnGUI))]
    public static class RestockOverlayPatch
    {
        private static readonly MethodInfo DrawTextureRotatedMethod = AccessTools.Method(
            typeof(Widgets),
            nameof(Widgets.DrawTextureRotated),
            new[] { typeof(Rect), typeof(Texture), typeof(float), typeof(Material) });

        private static readonly MethodInfo DrawRestockIndicatorMethod = AccessTools.Method(
            typeof(RestockOverlayPatch),
            nameof(DrawRestockIndicator));

        private static Texture2D innerColonistMarker;
        private static Texture2D InnerColonistMarker => innerColonistMarker ??= ContentFinder<Texture2D>.Get("InnerColonistMarker");

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            bool foundInjection = false;
            for (int i = 0; i < codes.Count; i++)
            {
                if (!foundInjection && codes[i].opcode == OpCodes.Call && codes[i].OperandIs(DrawTextureRotatedMethod))
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_3);
                    yield return new CodeInstruction(OpCodes.Call, DrawRestockIndicatorMethod);
                    foundInjection = true;
                    continue;
                }
                yield return codes[i];
            }

            if (!foundInjection)
            {
                Log.Error("[Xell's Restock Timer] Failed to find injection point in ExpandableWorldObjectsOnGUI — restock overlay will not be drawn.");
            }
        }

        // Replaces (not supplements) the vanilla DrawTextureRotated call the transpiler removes above,
        // so every world object icon — not just settlements — still gets drawn.
        public static void DrawRestockIndicator(Rect rect, Texture texture, float angle, Material material, WorldObject worldObject)
        {
            Widgets.DrawTextureRotated(rect, texture, angle, material);

            if (Current.ProgramState != ProgramState.Playing)
            {
                // World map is also used for starting-site selection before a game exists —
                // no colony to visit yet, so a restock overlay there is meaningless.
                return;
            }
            if (!(worldObject is Settlement settlement))
            {
                return;
            }
            if (settlement.Faction.IsPlayer)
            {
                return;
            }
            if (settlement.trader == null)
            {
                return;
            }
            if (settlement.Tile.LayerDef.isSpace)
            {
                // Trading with space settlements happens via other means, not by visiting — restock
                // countdown/state is meaningless there, so skip the overlay entirely.
                return;
            }
            if (!settlement.Faction.CanEverGiveGoodwillRewards)
            {
                return;
            }

            var prevColor = GUI.color;
            var prevAnchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleCenter;

            var indicatorRect = new Rect(
                new Vector2(rect.max.x - rect.size.x / 2f, rect.max.y - rect.size.y / 2f),
                rect.size);

            int currentTick = Find.TickManager.TicksGame;

            if (!settlement.Faction.AllyOrNeutralTo(Faction.OfPlayer))
            {
                GUI.color = Color.red;
                GUI.DrawTexture(indicatorRect, InnerColonistMarker);
            }
            else if (settlement.RestockedSinceLastVisit || settlement.NextRestockTick <= currentTick)
            {
                GUI.color = Color.green;
                GUI.DrawTexture(indicatorRect, InnerColonistMarker);
            }
            else
            {
                GUI.color = new Color(192f / 255f, 96f / 255f, 0f);
                GUI.DrawTexture(indicatorRect, InnerColonistMarker);

                var daysRemaining = Math.Ceiling((settlement.NextRestockTick - currentTick).TicksToDays());
                var labelStyle = new GUIStyle(Text.CurFontStyle) { normal = { textColor = Color.black } };
                GUI.Label(indicatorRect, daysRemaining.ToString(), labelStyle);
            }

            GUI.color = prevColor;
            Text.Anchor = prevAnchor;
        }
    }
}
