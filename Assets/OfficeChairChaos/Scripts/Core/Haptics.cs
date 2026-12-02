using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace OCC
{
    /// <summary>
    /// Short vibration pulses. Android: Vibrator.vibrate(ms) through a cached AndroidJavaObject, so even the
    /// 8 ms push tick is felt (falls back to Handheld.Vibrate for big moments if the service is unavailable).
    /// iOS: Handheld.Vibrate has no duration (it is one long buzz, about 0.4 s), so it only fires for pulses of 40 ms and up
    /// or pulses flagged important (the wobble danger cue is 20 ms but must not be silent), at most once per 0.5 s.
    /// Short ticks (push, item pop) are skipped on iOS. WebGL: navigator.vibrate (Android browsers; iOS Safari ignores it).
    /// Respects the Vibration setting and is silent during bot playtests.
    /// Rate-limited, but a stronger pulse always overrides a weaker one that is still running
    /// (a joust hit or an eject is never swallowed by the push tick just before it).
    /// </summary>
    public static class Haptics
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OCC_Vibrate(int ms);
#endif
        static float blockUntil;
        static int blockMs;
        static float iosBlockUntil;
        const int IosMinMs = 40;          // shorter pulses map to nothing on iOS unless important
        const float IosCooldown = 0.5f;   // Handheld.Vibrate is one ~0.4 s buzz: never queue them back to back

        // domain reload is off: no rate-limit window (or a dead Android service handle) survives into the next play session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            blockUntil = 0f; blockMs = 0; iosBlockUntil = 0f;
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator = null; vibratorTried = false;
#endif
        }

        /// <param name="ms">Pulse length in milliseconds (Android / WebGL honour it).</param>
        /// <param name="important">A cue the player must feel even where short pulses are impossible (iOS): mapped to one
        /// full Handheld.Vibrate there. Other platforms ignore the flag.</param>
        public static void Pulse(int ms = 30, bool important = false)
        {
            if (!SaveSystem.Data.haptics || GameRoot.AutopilotSkill >= 0f) return;
            float now = Time.unscaledTime;
#if UNITY_IOS && !UNITY_EDITOR
            // iOS: decide first, so a skipped short tick never blocks the important cue right after it
            if (ms < IosMinMs && !important) return;
            if (now < iosBlockUntil) return;
            iosBlockUntil = now + IosCooldown;
            blockUntil = now + Mathf.Max(0.06f, ms / 1000f); blockMs = ms;
            Handheld.Vibrate();
#else
            if (now < blockUntil && ms <= blockMs) return; // same or weaker than the pulse still running
            blockUntil = now + Mathf.Max(0.06f, ms / 1000f);
            blockMs = ms;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { OCC_Vibrate(ms); } catch { }
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidVibrate(ms);
#endif
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool vibratorTried;
        static readonly object[] vibArgs = new object[1];

        static void AndroidVibrate(int ms)
        {
            if (!vibratorTried)
            {
                vibratorTried = true;
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity != null ? activity.Call<AndroidJavaObject>("getSystemService", "vibrator") : null;
                }
                catch { vibrator = null; }
            }
            if (vibrator == null)
            {
                if (ms >= 40) Handheld.Vibrate(); // also keeps the VIBRATE permission in the manifest
                return;
            }
            try
            {
                vibArgs[0] = (long)ms; // Vibrator.vibrate(long milliseconds)
                vibrator.Call("vibrate", vibArgs);
            }
            catch
            {
                if (ms >= 40) Handheld.Vibrate();
            }
        }
#endif
    }
}
