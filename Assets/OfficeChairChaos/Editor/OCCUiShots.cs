using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// UI screenshot sweep for small and wide landscape screens (Play mode). Switches the Game view to each test resolution, opens
    /// every menu screen (main, other modes, race setup, joust setup, garage, settings), then starts a race and captures the HUD
    /// with each control preset (Classic, Simple, Easy, left-handed + large + inward), then Training. Files go to
    /// RaceMapDevelopment/evidence/shots/ui/&lt;size&gt;_&lt;screen&gt;.png and ui_done.txt. Control settings are changed in memory only
    /// for the HUD captures and restored afterwards (the save file is not written). Uses editor reflection for the Game view size
    /// and GameRoot's private screen methods. Menu: Tools > Office Chair Chaos > UI Screenshot Sweep.
    /// </summary>
    public static class OCCUiShots
    {
        public static (int w, int h, string name)[] Sizes =
        {
            (2400, 1080, "phone20x9"), (1920, 1080, "16x9"), (2560, 1080, "wide21x9"), (1600, 1200, "tablet4x3"), (1334, 750, "small16x9"),
        };
        const string Dir = "RaceMapDevelopment/evidence/shots/ui/";
        static readonly List<Action> steps = new List<Action>();
        static int stepIdx, wait;
        static EditorApplication.CallbackFunction tick;
        static string log = "";
        static (int preset, bool left, float scale, float opacity, float inset) saved;

        [MenuItem("Tools/Office Chair Chaos/UI Screenshot Sweep")]
        public static void Run() { Run(false); }

        /// <param name="menusOnly">Only the menu screens (no race, no training): quicker.</param>
        public static void Run(bool menusOnly)
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("[UiShots] enter Play mode first"); return; }
            Directory.CreateDirectory(Dir);
            log = "";
            var d = SaveSystem.Data;
            saved = (d.controlPreset, d.leftHanded, d.controlScale, d.controlOpacity, d.controlInset);
            steps.Clear();
            foreach (var s in Sizes)
            {
                var size = s;
                steps.Add(() => { SetGameViewSize(size.w, size.h, "OCC " + size.name); wait = 8; });
                steps.Add(() => { Invoke("ShowMainMenu"); wait = 90; }); // the menu camera glides back from a race: let it settle
                Shot(size.name, "1main");
                Menu(size.name, "2othermodes", "ShowOtherModes");
                steps.Add(() => { Invoke("ShowSetup", GameMode.Race); wait = 6; });
                Shot(size.name, "3setup_race");
                steps.Add(() => { Invoke("ShowSetup", GameMode.Joust); wait = 6; });
                Shot(size.name, "4setup_joust");
                steps.Add(() => { Invoke("ShowGarage", (Action)(() => Invoke("ShowMainMenu"))); wait = 6; });
                Shot(size.name, "5garage");
                Menu(size.name, "6settings", "ShowSettings");
                if (menusOnly) continue;
                steps.Add(() => { TrackCatalog.ForceId = "mail_room"; GameRoot.AutopilotSkill = -1f; RaceItems.Enabled = true; GameRoot.Instance.StartMatch(GameMode.Race); wait = 30; });
                steps.Add(() => { WaitRunning(); });
                Hud(size.name, "7hud_classic", 0, false, 1f, 1f, 0f);
                Hud(size.name, "8hud_simple", 1, false, 1f, 1f, 0f);
                Hud(size.name, "9hud_easy_left_big", 2, true, 1.3f, 0.65f, 80f);
                steps.Add(() => { Restore(); Invoke("QuitCurrent"); wait = 10; });
                steps.Add(() => { GameRoot.Instance.StartTraining(); wait = 60; });
                Shot(size.name, "10training");
                steps.Add(() => { Invoke("QuitCurrent"); TrackCatalog.ForceId = null; wait = 10; });
            }
            steps.Add(() => { Restore(); Invoke("ShowMainMenu"); File.WriteAllText(Dir + "ui_done.txt", log + "done " + DateTime.Now + "\n"); });
            stepIdx = 0; wait = 0;
            if (tick != null) EditorApplication.update -= tick;
            tick = Tick; EditorApplication.update += tick;
        }

        static void Menu(string size, string name, string method)
        {
            steps.Add(() => { Invoke(method); wait = 6; });
            Shot(size, name);
        }

        static void Shot(string size, string name)
        {
            steps.Add(() => { ScreenCapture.CaptureScreenshot(Dir + size + "_" + name + ".png"); log += size + "_" + name + "\n"; wait = 4; });
        }

        static void Hud(string size, string name, int preset, bool left, float scale, float opacity, float inset)
        {
            steps.Add(() =>
            {
                var d = SaveSystem.Data;
                d.controlPreset = preset; d.leftHanded = left; d.controlScale = scale; d.controlOpacity = opacity; d.controlInset = inset;
                ControlPrefs.NotifyChanged();
                // an item in the slot so the ITEM button is laid out too
                var m = GameRoot.Instance.CurrentMatch;
                var h = m && m.human != null ? ItemHolder.For(m.human.rig) : null;
                if (h) { h.held = ItemType.None; h.Give(ItemType.Leftovers); }
                wait = 10;
            });
            Shot(size, name);
        }

        static void Restore()
        {
            var d = SaveSystem.Data;
            d.controlPreset = saved.preset; d.leftHanded = saved.left; d.controlScale = saved.scale; d.controlOpacity = saved.opacity; d.controlInset = saved.inset;
            ControlPrefs.NotifyChanged();
        }

        static void WaitRunning()
        {
            var m = GameRoot.Instance.CurrentMatch;
            if (m == null || m.Phase != MatchPhase.Running) { stepIdx--; wait = 5; } // retry this step
            else wait = 20;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            if (wait > 0) { wait--; return; }
            if (stepIdx >= steps.Count) { EditorApplication.update -= tick; return; }
            try { steps[stepIdx++](); }
            catch (Exception e) { log += "step " + stepIdx + " failed: " + e.Message + "\n"; Debug.LogException(e); }
        }

        static void Invoke(string method, params object[] args)
        {
            var gr = GameRoot.Instance;
            if (!gr) return;
            foreach (var mi in typeof(GameRoot).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (mi.Name != method || mi.GetParameters().Length != args.Length) continue;
                mi.Invoke(gr, args);
                return;
            }
            log += "no method " + method + "\n";
        }

        /// <summary>Selects (adding if needed) a fixed-resolution size in the Game view's current size group.</summary>
        public static void SetGameViewSize(int w, int h, string label)
        {
            var asm = typeof(Editor).Assembly;
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = single.GetProperty("instance").GetValue(null);
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new object[] { (int)sizesType.GetProperty("currentGroupType").GetValue(sizes) });
            var gType = group.GetType();
            int total = (int)gType.GetMethod("GetTotalCount").Invoke(group, null);
            int found = -1;
            for (int i = 0; i < total; i++)
            {
                var gs = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                var t = gs.GetType();
                if ((int)t.GetProperty("width").GetValue(gs) == w && (int)t.GetProperty("height").GetValue(gs) == h) { found = i; break; }
            }
            if (found < 0)
            {
                var sizeType = asm.GetType("UnityEditor.GameViewSize");
                var enumType = asm.GetType("UnityEditor.GameViewSizeType");
                var ctor = sizeType.GetConstructor(new[] { enumType, typeof(int), typeof(int), typeof(string) });
                var gs = ctor.Invoke(new object[] { Enum.ToObject(enumType, 1), w, h, label }); // 1 = FixedResolution
                gType.GetMethod("AddCustomSize").Invoke(group, new[] { gs });
                found = (int)gType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var gvType = asm.GetType("UnityEditor.GameView");
            var gv = EditorWindow.GetWindow(gvType);
            var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null) prop.SetValue(gv, found);
            else gvType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(gv, new object[] { found, null });
            gv.Repaint();
        }
    }
}
