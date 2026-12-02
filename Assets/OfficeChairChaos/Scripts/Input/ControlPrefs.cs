using UnityEngine;

namespace OCC
{
    /// <summary>The three touch-control presets offered in Settings.</summary>
    public enum ControlPreset
    {
        /// <summary>The original layout: PUSH, BRAKE and two LEAN buttons on the right thumb. Full manual control.</summary>
        Classic = 0,
        /// <summary>Assisted lean (the rider leans into turns by itself) and no LEAN buttons, so the right thumb only has
        /// PUSH, BRAKE and the item. Tradeoff: no deliberate counter-lean to save a tip or to swing round a tight corner.</summary>
        Simple = 1,
        /// <summary>Simple plus auto-push: the chair kicks on its own while you are not braking, so you only steer, brake and
        /// use items. Tradeoff: no control over the push rhythm (pushes stop while braking or turning very hard).</summary>
        Easy = 2,
    }

    /// <summary>
    /// OWNER: input/UX contract. Read-only view of the player's control settings (stored in SaveData), plus a change event the
    /// HUD listens to so it can lay itself out again. Settings UI writes SaveSystem.Data, saves, then calls <see cref="NotifyChanged"/>.
    /// Party phones and bots ignore all of this (it is the local touch HUD and the local human's input only).
    /// </summary>
    public static class ControlPrefs
    {
        public static event System.Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; }

        static SaveData D => SaveSystem.Data;

        public static ControlPreset Preset => (ControlPreset)Mathf.Clamp(D.controlPreset, 0, 2);
        /// <summary>Lean comes from the steering (and speed) instead of the LEAN buttons, which are hidden.</summary>
        public static bool AssistLean => Preset != ControlPreset.Classic;
        /// <summary>The chair pushes by itself unless braking (Easy preset).</summary>
        public static bool AutoPush => Preset == ControlPreset.Easy;
        /// <summary>Mirror the HUD: steering stick on the right, PUSH/BRAKE/ITEM cluster on the left.</summary>
        public static bool LeftHanded => D.leftHanded;
        /// <summary>Size of the touch controls, 0.8 to 1.3 (1 = the reference layout).</summary>
        public static float Scale => Mathf.Clamp(D.controlScale <= 0f ? 1f : D.controlScale, 0.8f, 1.3f);
        /// <summary>Opacity of the touch controls, 0.35 to 1 (labels stay readable at every step).</summary>
        public static float Opacity => Mathf.Clamp(D.controlOpacity <= 0f ? 1f : D.controlOpacity, 0.35f, 1f);
        /// <summary>How far the button cluster sits in from the screen edge, in reference-canvas units (0, 40 or 80).</summary>
        public static float Inset => Mathf.Clamp(D.controlInset, 0f, 120f);

        public static string PresetName(ControlPreset p) => p == ControlPreset.Classic ? "CLASSIC" : p == ControlPreset.Simple ? "SIMPLE" : "EASY";
        public static string PresetBlurb(ControlPreset p) =>
            p == ControlPreset.Classic ? "You push, brake and lean yourself. Most control."
          : p == ControlPreset.Simple ? "Leaning is automatic. No LEAN buttons: push, brake, steer."
          : "Pushing and leaning are automatic. Just steer, brake and use items.";

        public static void NotifyChanged() { Changed?.Invoke(); }
    }
}
