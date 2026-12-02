using UnityEngine;
using UnityEngine.InputSystem;

namespace OCC
{
    /// <summary>Shared on-screen control state written by the touch widgets.</summary>
    public static class TouchInput
    {
        public static float steer;
        public static float stickY;
        public static bool push;
        public static bool brake;
        public static float lean;
        public static bool bracePressed;
        public static bool recoverPressed;
        public static bool itemPressed;   // USE ITEM (race power-ups), edge
        public static bool holdToPush = true;

        // domain reload is off: no stale press (PUSH held, ITEM tapped) survives into the next play session.
        // holdToPush is a setting (applied from the save at startup), so it is left alone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();

        public static void Clear()
        {
            steer = 0; stickY = 0; push = false; brake = false; lean = 0; bracePressed = false; recoverPressed = false; itemPressed = false;
        }
    }

    /// <summary>Human input (touch, keyboard, gamepad) to ChairCommand. Never moves the chair itself.</summary>
    public class PlayerInputAdapter : MonoBehaviour
    {
        public ChairMotor motor;
        public Occupant occupant;
        public bool acceptInput = true;
        public bool RecoverRequested { get; private set; }

        public void ConsumeRecover() => RecoverRequested = false;

        ItemHolder items; // race power-ups: only exists in Race (added by RaceItems.Setup after this component)

        // touch stick: push / brake from the stick only when mostly vertical (|y| > 0.7 and |y| > 1.4 |x|)
        const float StickVertical = 0.7f, StickRatio = 1.4f;
        // assisted lean (Simple / Easy presets): lean = steer * k(speed), k from 0 at 1 m/s to 0.8 at 6 m/s
        const float AssistLeanFromSpeed = 1f, AssistLeanFullSpeed = 6f, AssistLeanMax = 0.8f;
        // auto-push (Easy preset): off while tilting past 20 deg or wobbling past 0.6, then held off for a moment
        const float AutoPushMaxTilt = 20f, AutoPushMaxWobble = 0.6f, AutoPushHoldOff = 0.35f;
        const float AutoPushMaxSteer = 0.9f, AutoPushHardTurnSpeed = 4f; // Easy: no auto-kick into a full-lock turn at speed
        float autoPushHoldUntil;
        bool pausedLastFrame; // Nov 29 QA: the resume press (pad A on RESUME, pad B) must not also brace / fire an item
        const float PadDeadZone = 0.35f;
        bool padWasActive;

        void OnDisable()
        {
            if (motor) motor.command = ChairCommand.None;
            TouchInput.Clear();
        }

        void Update()
        {
            if (!motor) return;
            NoteDevice();
            // Nov 29 QA: GameRoot / the EventSystem may resume earlier in this same frame (Start, pad B, A submitting RESUME):
            // the presses that did it are dropped below, never read as BRACE / ITEM / RESET
            bool resumedThisFrame = pausedLastFrame;
            pausedLastFrame = Time.timeScale == 0f;
            if (!acceptInput || occupant == null || !occupant.Active || Time.timeScale == 0f)
            {
                motor.command = ChairCommand.None;
                TouchInput.bracePressed = false;
                TouchInput.itemPressed = false; // drop, never buffer: no item fires the moment you are re-seated
                // Drop (never buffer) recover presses while seated-inactive/paused: a buffered press would re-fire
                // right after auto-recovery and stack a second penalty.
                TouchInput.recoverPressed = false;
                RecoverRequested = false;
                return;
            }

            var cmd = new ChairCommand();
            float steer = TouchInput.steer;
            // stick up / down push / brake only when the deflection is mostly vertical (more than ~55 deg from horizontal):
            // a thumb steering hard and a little low must not brake by accident
            float sx = TouchInput.steer, sy = TouchInput.stickY;
            bool push = TouchInput.push || (sy > StickVertical && sy > StickRatio * Mathf.Abs(sx));
            bool brake = TouchInput.brake || (sy < -StickVertical && -sy > StickRatio * Mathf.Abs(sx));
            float lean = TouchInput.lean;
            bool brace = TouchInput.bracePressed;
            bool recover = TouchInput.recoverPressed;
            bool useItem = TouchInput.itemPressed;
            TouchInput.bracePressed = false; TouchInput.recoverPressed = false; TouchInput.itemPressed = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1;
                if (kb.wKey.isPressed || kb.spaceKey.isPressed || kb.upArrowKey.isPressed) push = true;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brake = true;
                if (kb.qKey.isPressed) lean -= 1;
                if (kb.eKey.isPressed) lean += 1;
                if (kb.fKey.wasPressedThisFrame) brace = true;
                if (kb.rKey.wasPressedThisFrame) recover = true;
                if (kb.xKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame) useItem = true;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                steer += gp.leftStick.x.ReadValue();
                if (gp.rightTrigger.ReadValue() > 0.3f) push = true;
                if (gp.leftTrigger.ReadValue() > 0.3f) brake = true;
                if (gp.leftShoulder.isPressed) lean -= 1;
                if (gp.rightShoulder.isPressed) lean += 1;
                if (gp.buttonSouth.wasPressedThisFrame) brace = true;
                if (gp.buttonNorth.wasPressedThisFrame) recover = true;
                if (gp.buttonEast.wasPressedThisFrame) useItem = true; // right shoulder is lean, so B / Circle
            }
            if (resumedThisFrame) { brace = false; recover = false; useItem = false; } // Nov 29 QA: see resumedThisFrame

            steer = Mathf.Clamp(steer, -1f, 1f);
            lean = Mathf.Clamp(lean, -1f, 1f);

            // ---- control presets (Settings). Classic skips both blocks: input is exactly as before ----
            // Nov 29 QA: the presets are TOUCH presets (Settings "TOUCH CONTROLS", and every tip / Training step gates on
            // InputPrompts.IsTouch): keyboard and gamepad stay manual. NoteDevice above already switched the mode to the
            // device used this frame, so a key / pad press drops the assists at once.
            bool touch = InputPrompts.IsTouch;
            if (touch && ControlPrefs.AssistLean && lean == 0f)
            {
                // lean into the turn, more with speed: none at walking pace, 0.8 of full lean from 6 m/s.
                // Manual lean (keys, shoulder buttons) always wins.
                float k = AssistLeanMax * Mathf.InverseLerp(AssistLeanFromSpeed, AssistLeanFullSpeed, motor.Speed);
                lean = Mathf.Clamp(steer * k, -1f, 1f);
            }
            if (touch && ControlPrefs.AutoPush && !push)
            {
                // kick automatically unless braking, or the chair is tilting / wobbling hard: the assist must never be the
                // thing that pushes you over. A short hold-off after a scare stops it flickering at the threshold.
                // PUSH (button, stick up, W, RT) still pushes whenever held.
                // (and while turning very hard at speed, as the Easy preset blurb promises)
                bool scary = motor.TiltDeg > AutoPushMaxTilt || motor.Wobble01 > AutoPushMaxWobble
                    || (Mathf.Abs(steer) > AutoPushMaxSteer && motor.Speed > AutoPushHardTurnSpeed);
                if (scary) autoPushHoldUntil = Time.time + AutoPushHoldOff;
                push = !brake && Time.time >= autoPushHoldUntil;
            }

            cmd.steer = steer;
            cmd.push = push;
            cmd.brake = brake;
            cmd.lean = lean;
            motor.command = cmd;
            if (brace) motor.TryBrace();
            if (useItem)
            {
                if (!items) items = GetComponent<ItemHolder>(); // looked up on press only, never per frame
                if (items) items.TryUse();                      // TryUse refuses while locked / ejected / finished
            }
            if (motor.controlsLocked) RecoverRequested = false; // countdown / respawn lock: drop, don't buffer
            else if (recover) RecoverRequested = true;
        }

        /// <summary>
        /// Tells InputPrompts which device the player is actually using: a gameplay key press means Keyboard, gamepad
        /// stick / trigger movement past a dead zone or a button press means Gamepad (touch is noted by the HUD widgets).
        /// Edge-triggered, so a resting, slightly drifting stick never steals the mode back from touch. No allocations.
        /// </summary>
        void NoteDevice()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame
                || kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame
                || kb.spaceKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame
                || kb.rKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame))
                InputPrompts.NoteKeyboard();

            var gp = Gamepad.current;
            if (gp == null) { padWasActive = false; return; }
            bool active = gp.leftStick.ReadValue().sqrMagnitude > PadDeadZone * PadDeadZone
                       || gp.rightTrigger.ReadValue() > 0.3f || gp.leftTrigger.ReadValue() > 0.3f;
            bool button = gp.buttonSouth.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame
                       || gp.buttonWest.wasPressedThisFrame || gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame
                       || gp.startButton.wasPressedThisFrame;
            if (button || (active && !padWasActive)) InputPrompts.NoteGamepad();
            padWasActive = active;
        }
    }
}
