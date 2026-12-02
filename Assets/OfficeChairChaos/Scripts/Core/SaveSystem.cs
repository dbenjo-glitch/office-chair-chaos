using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OCC
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int chairPoints = 400;
        public List<string> ownedWheels = new List<string> { "W03" };
        public List<string> rewardedMatches = new List<string>();
        public string character = "C01";
        public string chair = "H01";
        public string wheel = "W03";
        public string pusher = ""; // loadout PUSHER (PushStick.PusherIds): "" = the character's own stick
        public bool trainingRewarded;
        public int botDifficulty = 1; // 0 easy, 1 normal, 2 hard
        public float volume = 1f;
        public bool reducedShake;
        public bool haptics = true;
        public float bestRaceTime;
        public int wins;
        public int matches;
        // one-time onboarding cards (JSON: missing fields default to false on old saves)
        public bool seenTrainingPrompt;
        public bool seenRaceIntro;
        public bool seenJoustIntro;
        public bool seenHotSeatIntro;
        // ---- added Nov 22 (UX pass). JSON: missing fields keep these defaults on older saves ----
        public int controlPreset;           // ControlPreset: 0 Classic, 1 Simple (assisted lean), 2 Easy (+ auto-push)
        public bool leftHanded;             // mirror the touch controls
        public float controlScale = 1f;     // 0.8 - 1.3
        public float controlOpacity = 1f;   // 0.35 - 1
        public float controlInset;          // 0 / 40 / 80: cluster distance from the screen edge
        public string lastMode = "";        // the last mode started from the menu ("Race", "Joust", "HotSeat"); recorded only for now, nothing reads it yet
        public bool seenWobbleTip;          // the first-race wobble explanation
        public int raceWins;                // wins in Race only (results breakdown)
    }

    /// <summary>Versioned local JSON with atomic write + backup. Not a trusted entitlement store.</summary>
    public static class SaveSystem
    {
        static SaveData data;
        static string PathMain => System.IO.Path.Combine(Application.persistentDataPath, "occ_save.json");
        static string PathBak => PathMain + ".bak";
        static string PathTmp => PathMain + ".tmp";

        public static SaveData Data { get { if (data == null) Load(); return data; } }

        public static void Load()
        {
            data = TryRead(PathMain) ?? TryRead(PathBak) ?? new SaveData();
            Validate(data);
        }

        static SaveData TryRead(string p)
        {
            try
            {
                if (!File.Exists(p)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(p));
                return d;
            }
            catch (Exception e) { Debug.LogWarning("Save read failed " + p + ": " + e.Message); return null; }
        }

        static void Validate(SaveData d)
        {
            var reg = ContentRegistry.Instance;
            d.chairPoints = Mathf.Clamp(d.chairPoints, 0, 9999999);
            if (d.ownedWheels == null) d.ownedWheels = new List<string>();
            if (!d.ownedWheels.Contains("W03")) d.ownedWheels.Add("W03");
            if (d.rewardedMatches == null) d.rewardedMatches = new List<string>();
            if (reg.Character(d.character)?.id != d.character) d.character = "C01";
            if (reg.Chair(d.chair)?.id != d.chair) d.chair = "H01";
            if (reg.Wheel(d.wheel)?.id != d.wheel || !d.ownedWheels.Contains(d.wheel)) d.wheel = "W03";
            if (d.pusher == null || System.Array.IndexOf(PushStick.PusherIds, d.pusher) < 0) d.pusher = "";
            d.botDifficulty = Mathf.Clamp(d.botDifficulty, 0, 2);
            d.controlPreset = Mathf.Clamp(d.controlPreset, 0, 2);
            if (d.controlScale <= 0f) d.controlScale = 1f;
            d.controlScale = Mathf.Clamp(d.controlScale, 0.8f, 1.3f);
            if (d.controlOpacity <= 0f) d.controlOpacity = 1f;
            d.controlOpacity = Mathf.Clamp(d.controlOpacity, 0.35f, 1f);
            d.controlInset = Mathf.Clamp(d.controlInset, 0f, 120f);
            if (d.lastMode == null) d.lastMode = "";
        }

        public static void Save()
        {
            try
            {
                string json = JsonUtility.ToJson(Data, true);
                File.WriteAllText(PathTmp, json);
                if (File.Exists(PathMain)) File.Copy(PathMain, PathBak, true);
                if (File.Exists(PathMain)) File.Delete(PathMain);
                File.Move(PathTmp, PathMain);
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }

        /// <summary>Grant points once per match id. Returns points granted (0 if already rewarded).</summary>
        public static int Reward(string matchId, int points)
        {
            var d = Data;
            if (GameRoot.AutopilotSkill >= 0f) return 0; // playtest matches never touch the real save
            if (string.IsNullOrEmpty(matchId) || d.rewardedMatches.Contains(matchId)) return 0;
            d.rewardedMatches.Add(matchId);
            if (d.rewardedMatches.Count > 200) d.rewardedMatches.RemoveAt(0);
            d.chairPoints += points;
            Save();
            return points;
        }
    }
}
