using Cytocoon.Core;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// Placeholder HUD (immediate-mode GUI) from the adapter job: molecules and growth top left, pause and speed
    /// top right, the build menu along the bottom. It reads the <see cref="Observation"/> and sends builds through
    /// <see cref="PlatformInput.Queue"/>, never into the rules directly. The UI jobs replace it (ART.md, living frames).
    /// </summary>
    public static class Hud
    {
        static GUIStyle text, button;
        static readonly string[] Keys = { "1", "2", "3", "4", "5" };

        public static void Draw(GameLoop loop)
        {
            Observation v = loop.Session.View;
            float s = Mathf.Max(1f, Screen.height / 720f);
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = false };
                text.normal.textColor = new Color32(0xF1, 0xE4, 0xD6, 255);
                button = new GUIStyle(GUI.skin.button);
            }
            text.fontSize = button.fontSize = Mathf.RoundToInt(18 * s);

            string status = "Glucose " + v.Glucose + " / " + v.Storage + "\nOxygen " + v.Oxygen + "\nATP " + v.Atp
                            + "\nAmino acids " + v.Amino + "\nGrowth " + v.GrowthPercent + " %  (divisions " + v.Divisions + " of " + v.GoalDivisions + ")"
                            + "\nHealth " + v.Health / 10 + " %" + (v.Starving ? "  starving" : "") + "\nViruses " + v.Viruses
                            + "\nOutside: food " + v.FoodPercent + " %, oxygen " + v.OxygenPercent + " %"
                            + "\nSpace " + v.Organelles + " / " + v.Space;
            GUI.Box(new Rect(10 * s, 10 * s, 380 * s, 230 * s), status, text);

            if (GUI.Button(new Rect(Screen.width - 250 * s, 10 * s, 110 * s, 40 * s), loop.Paused ? "Play" : "Pause", button)) loop.Paused = !loop.Paused;
            if (GUI.Button(new Rect(Screen.width - 130 * s, 10 * s, 120 * s, 40 * s), "Speed " + loop.Speed + "x", button)) loop.CycleSpeed();

            float w = 230 * s, h = 64 * s, x0 = (Screen.width - (w + 8 * s) * Kinds.Count) / 2f;
            for (int i = 0; i < Kinds.Count; i++)
            {
                Kind k = Kinds.All[i];
                string label = Keys[i] + "  " + Kinds.Id(k) + "\n" + v.CostAtp(k) + " ATP, " + v.CostAmino(k) + " amino";
                GUI.enabled = v.CanBuild(k);
                if (GUI.Button(new Rect(x0 + i * (w + 8 * s), Screen.height - h - 10 * s, w, h), label, button)) loop.PlayerInput.Queue(k);
                GUI.enabled = true;
            }
            if (v.Over)
            {
                string end = v.End == Outcome.Complete ? "The cell became multicellular." : "The cell died.";
                GUI.Box(new Rect(Screen.width / 2f - 220 * s, Screen.height / 2f - 50 * s, 440 * s, 100 * s), end, text);
                if (GUI.Button(new Rect(Screen.width / 2f - 80 * s, Screen.height / 2f + 60 * s, 160 * s, 44 * s), "Again", button)) loop.Restart();
            }
        }
    }
}
