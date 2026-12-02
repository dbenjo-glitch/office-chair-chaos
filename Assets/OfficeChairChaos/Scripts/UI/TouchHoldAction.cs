using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Hold-to-confirm touch control (the HUD's RESET): the action fires only after one finger has stayed on the control
    /// for <see cref="holdTime"/> real seconds, while a ring fills around it. Lifting, sliding off, a cancelled touch, pause
    /// (the control is hidden) or focus loss cancels it. Fires once per hold. Unscaled time, so slow-mo does not stretch it.
    /// </summary>
    public class TouchHoldAction : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float holdTime = 0.6f;
        /// <summary>Image.Type.Filled overlay showing the progress (0..1). Optional.</summary>
        public Image fill;
        public Action onComplete;

        int pointerId;
        bool holding, fired;
        float t;
        TouchHitArea hit; // unscaled raycast area, so the 0.94 press shrink cannot make a finger near the edge exit

        void Awake() { hit = TouchHitArea.Attach((RectTransform)transform); }

        public bool Holding => holding;

        public void OnPointerDown(PointerEventData e)
        {
            if (holding) return; // one finger at a time
            InputPrompts.NoteTouch();
            holding = true; fired = false; t = 0f; pointerId = e.pointerId;
            transform.localScale = Vector3.one * 0.94f;
            if (hit) { hit.SetHeld(true); hit.Sync(); }
        }

        public void OnPointerUp(PointerEventData e) { if (holding && e.pointerId == pointerId) Cancel(); }
        public void OnPointerExit(PointerEventData e) { if (holding && e.pointerId == pointerId) Cancel(); }

        /// <summary>Stops the hold without firing (the ring drains back).</summary>
        public void Cancel()
        {
            holding = false; fired = false; // t drains in Update so the ring visibly empties
            transform.localScale = Vector3.one;
            if (hit) { hit.SetHeld(false); hit.Sync(); }
        }

        void Update()
        {
            if (holding)
            {
                if (!fired)
                {
                    t += Time.unscaledDeltaTime;
                    if (t >= holdTime)
                    {
                        fired = true; t = holdTime;
                        Sfx.Play2D("click", 0.6f);
                        onComplete?.Invoke();
                    }
                }
            }
            else if (t > 0f) t = Mathf.Max(0f, t - Time.unscaledDeltaTime * 3f);
            if (fill)
            {
                float f = holdTime > 0f ? Mathf.Clamp01(t / holdTime) : 0f;
                if (fill.fillAmount != f) fill.fillAmount = f;
            }
        }

        void OnDisable()
        {
            Cancel();
            t = 0f;
            if (fill) fill.fillAmount = 0f;
        }
    }
}
