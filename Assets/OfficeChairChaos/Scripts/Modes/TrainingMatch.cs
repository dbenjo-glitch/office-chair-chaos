using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Training Office, seven short steps: push, steer while rolling, brake to a stop, the WOBBLE meter (and lean), a fast
    /// turn without tipping, items, then a short practice run to a marker and back. Each step shows one device-correct
    /// instruction (InputPrompts), highlights its touch control, fills a progress bar and says "NICE!" when done. A
    /// wipeout retries only the current step (you are put back where you crashed). The last step ends the match, so
    /// GameRoot shows the training results and marks SaveData.trainingRewarded. GameRoot picks the chair (the default
    /// one): nothing here reads the saved loadout.
    /// </summary>
    public class TrainingMatch : MatchBase
    {
        public override GameMode Mode => GameMode.Training;
        const int StepCount = 7;
        const float StepTimeout = 60f;      // a step nobody can finish (or a bot playtest) moves on by itself
        const float PracticeTimeout = 120f;

        int step;
        float stepTime;                     // seconds in the current attempt (a retry starts it again)
        float stepStartedAt;                // Time.time the step first appeared: retries never reset the timeout
        int stepCrashes;                    // wipeouts on this step; MaxStepCrashes moves on (never trapped on a step)
        const int MaxStepCrashes = 3;
        float prog;                         // 0..1 progress of the current step (HUD bar)
        float yawAccum, leanTime, peakSpeed;
        bool sawFast;
        int marker;                         // practice: 0 = the far marker, 1 = back to the start
        bool retryPending, retryWasCrash;
        float nextStepAt = -1f;             // short beat after "NICE!" before the next step appears
        bool finishing;
        float finishAt;
        string stepText = "";
        readonly string[] infoLines = new string[StepCount];

        // practice markers (world positions in the Training Office; see MapBuilder.BuildTraining)
        static readonly Vector3 MarkerFar = new Vector3(1.5f, 0f, 20f);    // through the doorway, clear of the bumps
        static readonly Vector3 MarkerHome = new Vector3(0f, 0f, -17f);    // just ahead of the spawn
        const float MarkerRadius = 2.3f;
        readonly Transform[] markerVis = new Transform[2];
        readonly Collider[] clearProbe = new Collider[16]; // recovery only (not per frame)

        System.Func<Participant, Pose> recoveryFn; // cached: no delegate allocation per frame
        System.Action promptsChanged;
        bool hooked;

        public override void Begin()
        {
            recoveryFn = TrainingRecovery;
            for (int i = 0; i < StepCount; i++) infoLines[i] = "TRAINING " + (i + 1) + "/" + StepCount;
            base.Begin();
            hud.SetSide("TRAINING");
            hud.SetStepProgress(-1f);
            hud.HighlightControl(null);
            hud.SetNextTurn(float.NaN, 0f);
            BuildMarkers();
            // the wording follows the device in use: rewrite the current step when it (or the control preset) changes
            promptsChanged = OnPromptsChanged;
            InputPrompts.Changed += promptsChanged;
            ControlPrefs.Changed += promptsChanged;
            hooked = true;
        }

        public override void Teardown()
        {
            Unhook();
            base.Teardown();
        }

        void OnDestroy() { Unhook(); }

        void Unhook()
        {
            if (ItemHolder.OfflineUse == (System.Func<ItemHolder, ItemType, bool>)TrainingUse) ItemHolder.OfflineUse = null;
            if (!hooked) return;
            hooked = false;
            InputPrompts.Changed -= promptsChanged;
            ControlPrefs.Changed -= promptsChanged;
        }

        protected override string ModeTip() => "Training: 7 quick steps. Follow the tips!";
        protected override string RestingTip() => finishing ? "You know the basics. Time to race!" : stepText;

        protected override void OnRunningStart() { ShowStep(false); }

        /// <summary>Lean is the player's job unless the touch HUD's assisted presets do it (LEAN buttons hidden).</summary>
        static bool LeanByHand => !(InputPrompts.IsTouch && ControlPrefs.AssistLean);

        string StepText(int s)
        {
            switch (s)
            {
                case 0:
                    return ControlPrefs.AutoPush && InputPrompts.IsTouch
                        ? "EASY controls push for you. Just get rolling!"
                        : "Get moving: " + InputPrompts.Push + " to kick off with your feet.";
                case 1: return "Steer while rolling: " + InputPrompts.Steer + ". Turn a full circle.";
                case 2: return "Pick up speed, then stop: " + InputPrompts.Brake + ".";
                case 3:
                    return LeanByHand
                        ? "The WOBBLE bar shows how close you are to tipping. Lean into turns: " + InputPrompts.Lean + "."
                        : RaceMatch.WobbleTip;
                case 4: return "Fast turn: get up to speed and turn hard without tipping. Brake a little first!";
                case 5: return itemUsed ? "Boost! In races, grab items from the cardboard boxes."
                                        : "Items! Here is a PROTEIN BAR. " + InputPrompts.UseItem + " for a speed boost.";
                default:
                    return marker == 0 ? "Practice: ride through the doorway to the yellow marker!" : "Now ride back to the marker at the start!";
            }
        }

        static string HighlightFor(int s)
        {
            switch (s)
            {
                case 0: return ControlPrefs.AutoPush && InputPrompts.IsTouch ? null : "push";
                case 1: return "stick";
                case 2: return "brake";
                case 3: return LeanByHand ? "lean" : null;
                case 4: return "stick";
                case 5: return "item";
                default: return null;
            }
        }

        void OnPromptsChanged()
        {
            if (Phase != MatchPhase.Running || finishing || step >= StepCount) return;
            stepText = StepText(step);
            if (!WipeoutTipShowing) SetTipLine(stepText);
            hud.HighlightControl(HighlightFor(step));
        }

        void ShowStep(bool sound, bool retry = false)
        {
            int keepMarker = retry ? marker : 0; // practice retry: the marker already reached stays reached
            ResetStepState();
            if (!retry) { stepStartedAt = Time.time; stepCrashes = 0; } // a new step: fresh timeout and crash count
            marker = keepMarker;
            stepText = StepText(step);
            hud.SetWarning("");
            hud.SetInfo(infoLines[Mathf.Min(step, StepCount - 1)], "");
            if (!WipeoutTipShowing) SetTipLine(stepText);
            hud.HighlightControl(HighlightFor(step));
            hud.SetStepProgress(0f);
            if (step != 6) hud.SetNextTurn(float.NaN, 0f);
            ShowMarkers();
            if (step == 3 && GameRoot.AutopilotSkill < 0f) SaveSystem.Data.seenWobbleTip = true; // the meter is explained here
            if (sound) Sfx.Play2D("coin", 0.6f);
        }

        void ResetStepState()
        {
            stepTime = 0f; prog = 0f;
            yawAccum = 0f; leanTime = 0f; peakSpeed = 0f; sawFast = false;
            marker = 0;
            itemUsed = false; itemUsedTime = 0f;
            if (step == 5) GiveTrainingItem(); else TakeTrainingItem();
        }

        // ---- the items step: Training has no item boxes or RaceItemsRuntime, so it hands the rider a protein bar and handles
        // the use itself (ItemHolder.OfflineUse), with the same boost a race gives ----
        bool itemUsed;
        float itemUsedTime;

        void GiveTrainingItem()
        {
            if (human == null || !human.rig) return;
            var h = ItemHolder.For(human.rig);
            if (!h) h = human.rig.gameObject.AddComponent<ItemHolder>();
            h.owner = human;
            h.StopBoost();
            h.held = ItemType.None;
            h.Give(ItemType.ProteinBar);
            ItemHolder.OfflineUse = TrainingUse;
        }

        void TakeTrainingItem()
        {
            if (ItemHolder.OfflineUse == (System.Func<ItemHolder, ItemType, bool>)TrainingUse) ItemHolder.OfflineUse = null;
            var h = human != null && human.rig ? ItemHolder.For(human.rig) : null;
            if (h) { h.held = ItemType.None; h.StopBoost(); }
        }

        bool TrainingUse(ItemHolder h, ItemType item)
        {
            if (Phase != MatchPhase.Running || step != 5 || h.owner != human || item != ItemType.ProteinBar) return false;
            var occ = human.Occ;
            if (occ == null || !occ.Active || human.Motor.controlsLocked) return false;
            h.StartBoost(true);
            Sfx.Play("whoosh", human.Pos, 0.8f, 1.25f);
            Haptics.Pulse(50);
            itemUsed = true; itemUsedTime = 0f;
            hud.Flash("BOOST!", 0.8f);
            stepText = StepText(step);
            if (!WipeoutTipShowing) SetTipLine(stepText);
            hud.HighlightControl(null);
            return true;
        }

        /// <summary>Every wipeout (or RESET) during a step: retry that step once the rider is back in the seat.</summary>
        protected override void OnHumanWipeout(Participant p, Occupant o, bool manual)
        {
            if (p != human || finishing || step >= StepCount) return;
            if (nextStepAt > 0f) return; // the step was already done: the "NICE!" beat finishes once re-seated
            retryPending = true;
            retryWasCrash = !manual;
        }

        /// <summary>A tip-over puts you back where it happened (upright, same heading; in practice facing the marker). A
        /// RESET, a hit ("impact"), or a crash near the walls or any furniture (doorway, ramp, cones) goes back to the
        /// start, so you are never re-seated facing the thing you just hit or on the ramp slope.</summary>
        Pose TrainingRecovery(Participant p)
        {
            var home = map.recovery[0];
            if (p.lastEjectManual || !p.rig) return home;
            if (p.Occ != null && p.Occ.LastEjectReason == "impact") return home;
            Vector3 c = p.rig.transform.position;
            Bounds inner = map.bounds;
            inner.Expand(new Vector3(-4f, 0f, -4f)); // 2 m in from every wall
            if (!inner.Contains(new Vector3(c.x, inner.center.y, c.z))) return home;
            if (FurnitureNear(c)) return home;
            Vector3 f = p.rig.transform.forward; f.y = 0f;
            if (!finishing && step == 6)
            {
                Vector3 to = (marker == 0 ? MarkerFar : MarkerHome) - c; to.y = 0f;
                if (to.sqrMagnitude > 0.25f) f = to;
            }
            Quaternion rot = f.sqrMagnitude > 0.05f ? Quaternion.LookRotation(f.normalized) : home.rotation;
            return new Pose(new Vector3(c.x, Mathf.Clamp(c.y, 0.05f, 1.2f), c.z), rot);
        }

        /// <summary>Static furniture (Default layer: walls, doorway, ramp, cones, couch) within 1.2 m of the crash spot. The
        /// floor, stripes and the 12 cm humps (top below the chair base + 25 cm), anything overhead, and anything on a
        /// rigidbody (chairs, knockable clutter) do not count.</summary>
        bool FurnitureNear(Vector3 c)
        {
            int n = Physics.OverlapSphereNonAlloc(c + Vector3.up * 0.8f, 1.2f, clearProbe, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = clearProbe[i];
                if (!col || col.attachedRigidbody) continue;
                Bounds b = col.bounds;
                if (b.max.y < c.y + 0.25f || b.min.y > c.y + 1.9f) continue;
                return true;
            }
            return false;
        }

        protected override void RunningUpdate()
        {
            HandleFalls(recoveryFn, 2f);
            if (human.Occ.Active && RecoverRequested(human)) TryManualReset(human, "reset", human.bot == null);
            hud.SetClock(Clock);

            if (finishing)
            {
                if (Time.time >= finishAt)
                {
                    var r = new MatchResult { title = "Training Complete", summary = "You know the basics. Time to race!", humanWon = true, humanPlace = 1, winner = human };
                    r.rows.Add(new ResultRow { name = human.name, detail = "Finished in " + Time2(Clock), isHuman = true });
                    SetTipLine("");
                    hud.SetStepProgress(-1f);
                    hud.HighlightControl(null);
                    hud.SetNextTurn(float.NaN, 0f);
                    Finish(r);
                }
                return;
            }

            // back in the seat after a wipeout: this step starts again (never the whole tutorial)
            if (retryPending && human.Occ.Active)
            {
                retryPending = false;
                nextStepAt = -1f;
                if (retryWasCrash && ++stepCrashes >= MaxStepCrashes)
                {
                    // the third wipeout on one step: move on instead of looping TRY AGAIN forever
                    hud.Flash("MOVING ON", 1f);
                    if (step == 6) hud.SetNextTurn(float.NaN, 0f);
                    nextStepAt = Time.time + 0.9f;
                    return;
                }
                if (retryWasCrash) hud.Flash("TRY AGAIN", 1f);
                ShowStep(false, true);
                return;
            }
            if (!human.Occ.Active) return;

            // "NICE!" beat, then the next step
            if (nextStepAt > 0f)
            {
                hud.SetStepProgress(1f);
                if (Time.time < nextStepAt) return;
                nextStepAt = -1f;
                step++;
                if (step >= StepCount) { BeginFinish(); return; }
                ShowStep(true);
                return;
            }

            var m = human.Motor;
            float dt = Time.deltaTime;
            stepTime += dt;
            bool done = false;
            switch (step)
            {
                case 0: // push: speed toward 2.6 m/s
                    prog = m.Speed / 2.6f;
                    done = m.Speed >= 2.6f;
                    break;
                case 1: // steer: degrees turned while rolling and steering (a wobble or a spin after a bump does not count)
                    if (m.Speed > 1.8f && Mathf.Abs(m.command.steer) > 0.25f) yawAccum += Mathf.Abs(m.YawRate) * dt * Mathf.Rad2Deg;
                    prog = yawAccum / 300f;
                    done = yawAccum >= 300f;
                    break;
                case 2: // brake: build speed, then come to a full stop on the brake
                    peakSpeed = Mathf.Max(peakSpeed, m.Speed);
                    if (m.Speed > 3.5f) sawFast = true;
                    prog = !sawFast ? 0.5f * m.Speed / 3.5f : 0.5f + 0.5f * (1f - m.Speed / Mathf.Max(3.5f, peakSpeed));
                    done = sawFast && m.Speed < 0.3f && m.command.brake;
                    break;
                case 3: // wobble meter (+ lean by hand): hold a lean, or just read and ride when lean is automatic
                    if (LeanByHand)
                    {
                        if (Mathf.Abs(m.command.lean) > 0.5f) leanTime += dt;
                        prog = leanTime / 1.5f;
                        done = leanTime >= 1.5f;
                    }
                    else
                    {
                        prog = stepTime / 4.5f;
                        done = stepTime >= 4.5f;
                    }
                    break;
                case 4: // a turn at speed without tipping (a wipeout retries the step)
                    if (m.Speed > 3.2f && Mathf.Abs(m.command.steer) > 0.4f) yawAccum += Mathf.Abs(m.YawRate) * dt * Mathf.Rad2Deg;
                    prog = yawAccum / 120f;
                    done = yawAccum >= 120f;
                    break;
                case 5: // items: a real protein bar in the ITEM slot; use it (the boost runs), then a short beat to feel it
                    if (itemUsed) { itemUsedTime += dt; prog = 0.5f + 0.5f * Mathf.Clamp01(itemUsedTime / 1.5f); done = itemUsedTime >= 1.5f; }
                    else
                    {
                        prog = 0.1f;
                        // a player who cannot find the button still moves on after a while (no dead end)
                        done = stepTime >= 25f;
                    }
                    break;
                default: // practice: to the far marker, then back to the start
                {
                    Vector3 target = marker == 0 ? MarkerFar : MarkerHome;
                    Vector3 to = target - human.Pos; to.y = 0f;
                    float dist = to.magnitude;
                    Vector3 heading = human.rig.transform.forward; heading.y = 0f;
                    if (heading.sqrMagnitude > 1e-4f) hud.SetNextTurn(Vector3.SignedAngle(heading, to, Vector3.up), dist);
                    prog = marker * 0.5f + 0.5f * Mathf.Clamp01(1f - dist / 40f); // each leg is about 40 m
                    if (dist < MarkerRadius)
                    {
                        if (marker == 0)
                        {
                            marker = 1;
                            hud.Flash("NICE!", 0.8f);
                            Sfx.Play2D("coin", 0.5f, 1.2f);
                            stepText = StepText(step);
                            if (!WipeoutTipShowing) SetTipLine(stepText);
                            ShowMarkers();
                        }
                        else done = true;
                    }
                    break;
                }
            }
            hud.SetStepProgress(Mathf.Clamp01(prog));

            // measured from when the step first appeared, so retries after wipeouts cannot hold it open forever
            if (!done && Time.time - stepStartedAt > (step == 6 ? PracticeTimeout : StepTimeout))
            {
                hud.Flash("MOVING ON", 1f); // nobody gets stuck on one step
                if (step == 6) hud.SetNextTurn(float.NaN, 0f);
                nextStepAt = Time.time + 0.9f;
                return;
            }
            if (done)
            {
                hud.Flash("NICE!", 0.9f);
                Sfx.Play2D("coin", 0.6f, 1.2f);
                Haptics.Pulse(40);
                hud.SetStepProgress(1f);
                nextStepAt = Time.time + 0.9f;
                if (step == 6) hud.SetNextTurn(float.NaN, 0f);
            }
        }

        void BeginFinish()
        {
            finishing = true;
            finishAt = Time.time + 2.2f;
            stepText = "";
            ShowMarkers();
            hud.HighlightControl(null);
            hud.SetStepProgress(-1f);
            hud.SetNextTurn(float.NaN, 0f);
            hud.SetInfo("TRAINING DONE", "");
            hud.Flash("TRAINING COMPLETE!", 2f);
            if (!WipeoutTipShowing) SetTipLine("You know the basics. Time to race!");
            Sfx.Play2D("cheer", 0.7f);
        }

        // ------------------------------------------------------------------ practice markers
        void BuildMarkers()
        {
            if (map == null || !map.root) return;
            var col = new Color(1f, 0.85f, 0.15f);
            var mat = Mats.Unlit(col);
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "TrainingMarkerFar" : "TrainingMarkerHome");
                go.transform.SetParent(map.root.transform, false);
                go.transform.position = i == 0 ? MarkerFar : MarkerHome;
                var t = go.transform;
                var post = Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 1.1f, 0f), new Vector3(0.35f, 1.1f, 0.35f), col);
                var ring = Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0.012f, 0f), new Vector3(MarkerRadius * 2f, 0.01f, MarkerRadius * 2f), col);
                foreach (var g in new[] { post, ring })
                {
                    g.layer = 2; // Ignore Raycast: the chase camera's wall cast never bumps into a marker
                    var r = g.GetComponent<Renderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                go.SetActive(false);
                markerVis[i] = t;
            }
        }

        void ShowMarkers()
        {
            bool practice = !finishing && step == 6;
            for (int i = 0; i < markerVis.Length; i++)
            {
                if (!markerVis[i]) continue;
                bool on = practice && marker == i;
                if (markerVis[i].gameObject.activeSelf != on) markerVis[i].gameObject.SetActive(on);
            }
        }
    }
}
