using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Invisible raycast target for a touch control whose face scales (the 0.94 press shrink, the PUSH punch, the item
    /// pickup pop). It is a child of the control, stretched over the control's UNSCALED rect, and cancels the parent's
    /// localScale every frame, so the area a finger must leave stays put while the face animates. Without it a finger
    /// resting in the outer few percent of a button loops press -> shrink -> raycast misses -> exit -> release -> grow
    /// -> enter -> press at frame rate. While held the area grows by <see cref="heldGrow"/> units (hysteresis: a finger on
    /// the exact edge does not chatter). Draws nothing (empty mesh), so it costs no fill rate.
    /// Pointer events bubble from this child to the HoldButton / TouchHoldAction on the parent.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TouchHitArea : Graphic
    {
        public float heldGrow = 8f;
        RectTransform owner;
        bool held;
        float shownK = float.NaN, shownGrow = float.NaN;

        /// <summary>Adds the hit area under <paramref name="ownerRt"/> and turns the owner's own Graphic into a non-target.</summary>
        public static TouchHitArea Attach(RectTransform ownerRt)
        {
            var go = new GameObject("HitArea", typeof(RectTransform));
            go.layer = ownerRt.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(ownerRt, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = ownerRt.pivot; // scale about the same point as the owner, so the two cancel exactly
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var h = go.AddComponent<TouchHitArea>();
            h.owner = ownerRt;
            h.color = Color.clear;
            h.raycastTarget = true;
            var g = ownerRt.GetComponent<Graphic>();
            if (g && g != h) g.raycastTarget = false;
            h.Sync();
            return h;
        }

        public void SetHeld(bool on) { if (held == on) return; held = on; Sync(); }

        protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); }

        void LateUpdate() { Sync(); }

        /// <summary>Re-applies the inverse of the owner's scale (and the held margin). Cheap; no allocations.</summary>
        public void Sync()
        {
            if (!owner) return;
            var rt = rectTransform;
            if (rt.pivot != owner.pivot) rt.pivot = owner.pivot; // layout code may re-pivot the owner
            float s = owner.localScale.x;
            float k = Mathf.Abs(s) > 1e-4f ? 1f / s : 1f;
            if (k != shownK) { shownK = k; rt.localScale = new Vector3(k, k, 1f); }
            float g = held ? heldGrow : 0f;
            if (g != shownGrow)
            {
                shownGrow = g;
                rt.offsetMin = new Vector2(-g, -g);
                rt.offsetMax = new Vector2(g, g);
            }
        }
    }
}
