// Turns the keyboard, mouse and gamepad into the plain snapshot of controls
// the core plays from. Uses the Input System package when it is active and
// falls back to the classic Input class when it is not.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && FG_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
#endif

namespace Farrowgate.Platform
{
    public sealed class InputReader
    {
        public readonly InputState State = new InputState();
        readonly bool[] now = new bool[(int)Act.Count];
        readonly bool[] before = new bool[(int)Act.Count];
        readonly System.Text.StringBuilder typed = new System.Text.StringBuilder();
        Vector2 lastMouse;
        bool pad;
        /// The player's keyboard bindings (the game's settings); null: the defaults.
        public Settings settings;

        string KeyName(Act a) => settings != null ? settings.Key(a) : Settings.DefaultKey(a);

        void Set(Act a, bool down)
        {
            if (down) now[(int)a] = true;
        }

#if ENABLE_INPUT_SYSTEM && FG_INPUT_SYSTEM
        Keyboard hooked;

        void OnText(char c) { typed.Append(c); }

        public void Dispose()
        {
            if (hooked != null) hooked.onTextInput -= OnText;
            hooked = null;
            StopRumble();
        }

        /// How far the mouse must move in one frame (screen pixels) to take over from a controller.
        public const float MouseWakePixels = 14f;

        static bool MouseButton(Mouse m, string name)
        {
            if (m == null) return false;
            switch (name)
            {
                case "MouseMiddle": return m.middleButton.isPressed;
                case "MouseBack": return m.backButton.isPressed;
                case "MouseForward": return m.forwardButton.isPressed;
            }
            return false;
        }

        float lastLow = -1f, lastHigh = -1f;
        Gamepad rumbling;

        /// Set the controller's motors (only when they change). Any pad that
        /// supports it rumbles: Xbox, DualShock 4 and DualSense alike.
        public void Rumble(float low, float high)
        {
            var gp = Gamepad.current;
            if (gp != rumbling && rumbling != null) StopRumble();
            if (gp == null || (low == lastLow && high == lastHigh && gp == rumbling)) return;
            gp.SetMotorSpeeds(low, high);
            rumbling = gp;
            lastLow = low;
            lastHigh = high;
        }

        public void StopRumble()
        {
            if (rumbling != null) rumbling.ResetHaptics();
            rumbling = null;
            lastLow = lastHigh = -1f;
        }

        /// Read the devices. `scale` is how many screen pixels one picture pixel covers.
        public void Read(int scale)
        {
            System.Array.Clear(now, 0, now.Length);
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var gp = Gamepad.current;
            if (kb != hooked)
            {
                if (hooked != null) hooked.onTextInput -= OnText;
                hooked = kb;
                if (kb != null) kb.onTextInput += OnText;
            }

            Vector2 move = Vector2.zero, aim = Vector2.zero;
            float wheel = 0f;
            bool keyActivity = false, padActivity = false;

            if (kb != null)
            {
                if (kb[Key.A].isPressed) move.x -= 1f;
                if (kb[Key.D].isPressed) move.x += 1f;
                if (kb[Key.W].isPressed) move.y -= 1f;
                if (kb[Key.S].isPressed) move.y += 1f;
                Set(Act.Melee, kb[Key.F].isPressed);
                Set(Act.Pause, kb[Key.Escape].isPressed);
                // the rest come from the player's bindings (Settings), defaults where unchanged
                foreach (var a in Settings.Rebindable)
                {
                    string name = KeyName(a);
                    if (name.StartsWith("Mouse")) Set(a, MouseButton(mouse, name));
                    else if (System.Enum.TryParse<Key>(name, out var k) && k != Key.None) Set(a, kb[k].isPressed);
                }
                // which key went down this frame (for rebinding)
                string down = "";
                foreach (var kc in kb.allKeys)
                    if (kc != null && kc.wasPressedThisFrame) { down = kc.keyCode.ToString(); break; }
                if (down == "" && mouse != null)
                {
                    if (mouse.middleButton.wasPressedThisFrame) down = "MouseMiddle";
                    else if (mouse.backButton.wasPressedThisFrame) down = "MouseBack";
                    else if (mouse.forwardButton.wasPressedThisFrame) down = "MouseForward";
                }
                State.lastKey = down;
                Set(Act.Slot1, kb[Key.Digit1].isPressed);
                Set(Act.Slot2, kb[Key.Digit2].isPressed);
                Set(Act.Slot3, kb[Key.Digit3].isPressed);
                Set(Act.Slot4, kb[Key.Digit4].isPressed);
                Set(Act.Slot5, kb[Key.Digit5].isPressed);
                Set(Act.Slot6, kb[Key.Digit6].isPressed);
                Set(Act.Slot7, kb[Key.Digit7].isPressed);
                Set(Act.UiUp, kb[Key.UpArrow].isPressed);
                Set(Act.UiDown, kb[Key.DownArrow].isPressed);
                Set(Act.UiLeft, kb[Key.LeftArrow].isPressed);
                Set(Act.UiRight, kb[Key.RightArrow].isPressed);
                Set(Act.UiAccept, kb[Key.Enter].isPressed || kb[Key.NumpadEnter].isPressed);
                Set(Act.Backspace, kb[Key.Backspace].isPressed);
                Set(Act.Fullscreen, kb[Key.F11].isPressed);
                keyActivity = kb.anyKey.isPressed;
            }

            Vector2 mousePos = lastMouse;
            if (mouse != null)
            {
                mousePos = mouse.position.ReadValue();
                Set(Act.Fire, mouse.leftButton.isPressed);
                Set(Act.Click, mouse.leftButton.isPressed);
                Set(Act.Melee, mouse.rightButton.isPressed);
                float s = mouse.scroll.ReadValue().y;
                if (s > 0.01f) { wheel = -1f; Set(Act.SlotPrev, true); }
                else if (s < -0.01f) { wheel = 1f; Set(Act.SlotNext, true); }
                // with a controller in use, a nudge of the mouse on the desk does not take the prompts away from it
                float wake = pad ? MouseWakePixels : 2f;
                if ((mousePos - lastMouse).sqrMagnitude > wake * wake || mouse.leftButton.isPressed || mouse.rightButton.isPressed) keyActivity = true;
            }

            if (gp != null)
            {
                // which controller: PlayStation 5 (DualSense), PlayStation 4 (DualShock 4),
                // or Xbox (every Xbox pad, and anything else, uses Xbox names)
                State.padKind = gp is DualSenseGamepadHID ? "ps5" : gp is DualShockGamepad ? "ps4" : "xbox";
                Vector2 ls = gp.leftStick.ReadValue(), rs = gp.rightStick.ReadValue();
                if (ls.magnitude > 0.25f)
                {
                    move = new Vector2(ls.x, -ls.y);
                    padActivity = true;
                }
                // the game applies the player's own dead zone; anything past a hair goes through
                if (rs.magnitude > 0.1f) aim = new Vector2(rs.x, -rs.y);
                if (rs.magnitude > 0.25f) padActivity = true;
                bool a = gp.buttonSouth.isPressed, b = gp.buttonEast.isPressed, x = gp.buttonWest.isPressed, y = gp.buttonNorth.isPressed;
                bool fire = gp.rightTrigger.ReadValue() > 0.5f;
                // holding the left trigger turns X, Y and B into the three ability buttons
                bool shift = gp.leftTrigger.ReadValue() > 0.5f;
                Set(Act.Fire, fire);
                Set(Act.Melee, gp.rightShoulder.isPressed && !(gp.leftTrigger.ReadValue() > 0.5f));
                Set(Act.Dodge, b && !shift);
                Set(Act.Sprint, gp.leftStickButton.isPressed);
                Set(Act.Reload, x && !shift);
                Set(Act.Interact, a && !shift);
                Set(Act.Swap, y && !shift);
                Set(Act.Ability1, shift && x);
                Set(Act.Ability2, shift && y);
                Set(Act.Ability3, shift && b);
                // the left trigger also holds the class powers: A, the right shoulder, and the right of the D-pad
                Set(Act.Power, shift && a);
                Set(Act.Ultimate, shift && gp.rightShoulder.isPressed);
                Set(Act.Hybrid, shift && gp.dpad.right.isPressed);
                Set(Act.ClassSwitch, gp.dpad.left.isPressed && !shift);
                Set(Act.Heal, gp.dpad.up.isPressed && !shift);
                Set(Act.Anchor, gp.dpad.down.isPressed && !shift);
                // and the rest of the D-pad: companion orders, fusion, the awakened form
                Set(Act.Command, shift && gp.dpad.down.isPressed);
                Set(Act.Fusion, shift && gp.dpad.up.isPressed);
                Set(Act.Form, shift && gp.dpad.left.isPressed);
                Set(Act.Build, gp.dpad.right.isPressed && !shift);
                // the pack: View (Xbox), Share or Create, and on PlayStation the touchpad too
                bool touch = gp is DualShockGamepad ds && ds.touchpadButton != null && ds.touchpadButton.isPressed;
                Set(Act.Inventory, gp.selectButton.isPressed || touch);
                Set(Act.Pause, gp.startButton.isPressed);
                Set(Act.SlotNext, gp.leftShoulder.isPressed);
                Set(Act.UiUp, gp.dpad.up.isPressed || ls.y > 0.6f);
                Set(Act.UiDown, gp.dpad.down.isPressed || ls.y < -0.6f);
                Set(Act.UiLeft, gp.dpad.left.isPressed || ls.x < -0.6f);
                Set(Act.UiRight, gp.dpad.right.isPressed || ls.x > 0.6f);
                Set(Act.UiAccept, a);
                Set(Act.UiCancel, b);
                if (a || b || x || y || fire || touch || gp.rightShoulder.isPressed || gp.leftShoulder.isPressed || gp.startButton.isPressed || gp.selectButton.isPressed
                    || gp.dpad.up.isPressed || gp.dpad.down.isPressed || gp.dpad.left.isPressed || gp.dpad.right.isPressed) padActivity = true;
            }

            Finish(move, aim, mousePos, wheel, keyActivity, padActivity, scale);
        }
#else
        public void Dispose() { }
        public void Rumble(float low, float high) { }
        public void StopRumble() { }

        public void Read(int scale)
        {
            System.Array.Clear(now, 0, now.Length);
            Vector2 move = Vector2.zero, aim = Vector2.zero;
            float wheel = 0f;
            bool keyActivity = false, padActivity = false;
            Vector2 mousePos = lastMouse;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.A)) move.x -= 1f;
            if (Input.GetKey(KeyCode.D)) move.x += 1f;
            if (Input.GetKey(KeyCode.W)) move.y -= 1f;
            if (Input.GetKey(KeyCode.S)) move.y += 1f;
            Set(Act.Fire, Input.GetMouseButton(0));
            Set(Act.Click, Input.GetMouseButton(0));
            Set(Act.Melee, Input.GetMouseButton(1) || Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.JoystickButton5));
            Set(Act.Dodge, Input.GetKey(KeyCode.JoystickButton1));
            Set(Act.Sprint, Input.GetKey(KeyCode.JoystickButton8));
            Set(Act.Reload, Input.GetKey(KeyCode.JoystickButton2));
            Set(Act.Interact, Input.GetKey(KeyCode.JoystickButton0));
            Set(Act.Swap, Input.GetKey(KeyCode.JoystickButton3));
            Set(Act.Inventory, Input.GetKey(KeyCode.JoystickButton6));
            // the keyboard's rebindable actions, from the player's bindings
            foreach (var a in Settings.Rebindable)
                if (System.Enum.TryParse<KeyCode>(KeyName(a), out var kc)) Set(a, Input.GetKey(kc));
            string down = "";
            if (Input.anyKeyDown)
                foreach (KeyCode kc in System.Enum.GetValues(typeof(KeyCode)))
                    if (kc < KeyCode.Mouse0 && Input.GetKeyDown(kc)) { down = kc.ToString(); break; }
            State.lastKey = down;
            Set(Act.Pause, Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.JoystickButton7));
            Set(Act.SlotNext, Input.GetKey(KeyCode.JoystickButton4));
            for (int i = 0; i < 7; i++) Set(Act.Slot1 + i, Input.GetKey(KeyCode.Alpha1 + i));
            Set(Act.UiUp, Input.GetKey(KeyCode.UpArrow));
            Set(Act.UiDown, Input.GetKey(KeyCode.DownArrow));
            Set(Act.UiLeft, Input.GetKey(KeyCode.LeftArrow));
            Set(Act.UiRight, Input.GetKey(KeyCode.RightArrow));
            Set(Act.UiAccept, Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.JoystickButton0));
            Set(Act.UiCancel, Input.GetKey(KeyCode.JoystickButton1));
            Set(Act.Backspace, Input.GetKey(KeyCode.Backspace));
            Set(Act.Fullscreen, Input.GetKey(KeyCode.F11));
            float s = Input.mouseScrollDelta.y;
            if (s > 0.01f) { wheel = -1f; Set(Act.SlotPrev, true); }
            else if (s < -0.01f) { wheel = 1f; Set(Act.SlotNext, true); }
            mousePos = Input.mousePosition;
            foreach (char c in Input.inputString) typed.Append(c);
            for (int i = 0; i < 10; i++)
                if (Input.GetKey(KeyCode.JoystickButton0 + i)) padActivity = true;
            if (Input.anyKey && !padActivity) keyActivity = true;
            if ((mousePos - lastMouse).sqrMagnitude > 4f) keyActivity = true;
#endif
            Finish(move, aim, mousePos, wheel, keyActivity, padActivity, scale);
        }
#endif

        void Finish(Vector2 move, Vector2 aim, Vector2 mousePos, float wheel, bool keyActivity, bool padActivity, int scale)
        {
            if (padActivity) pad = true;
            else if (keyActivity) pad = false;
            lastMouse = mousePos;
            if (move.sqrMagnitude > 1f) move.Normalize();
            var st = State;
            st.move = new Vec2(move.x, move.y);
            st.aimStick = new Vec2(aim.x, aim.y);
            st.mouseUi = new Vec2(mousePos.x / Mathf.Max(1, scale), (Screen.height - mousePos.y) / Mathf.Max(1, scale));
            st.usingGamepad = pad;
            st.wheel += wheel;
            if (typed.Length > 0)
            {
                st.text += typed.ToString();
                typed.Length = 0;
            }
            for (int i = 0; i < now.Length; i++)
            {
                st.held[i] = now[i];
                if (now[i] && !before[i]) st.pressed[i] = true;
                before[i] = now[i];
            }
        }
    }
}
