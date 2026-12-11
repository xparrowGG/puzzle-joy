using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AnimeMaze
{
    /// <summary>Keyboard / mouse / gamepad input in one place (new Input System, legacy fallback).</summary>
    public static class GameInput
    {
        /// <summary>Degrees of camera turn per pixel of mouse movement (mouse captured).</summary>
        public static float MouseSensitivity = 0.13f;

        public static Vector2 Move()
        {
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
            }
            var g = Gamepad.current;
            if (g != null) v += g.leftStick.ReadValue();
#else
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            v += TouchControls.Move;
            return Vector2.ClampMagnitude(v, 1f);
        }

        public static bool Run()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return TouchControls.Move.magnitude > 0.92f ||
                   (k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed)) ||
                   (g != null && (g.leftStickButton.isPressed || g.rightTrigger.ReadValue() > 0.5f));
#else
            return Input.GetKey(KeyCode.LeftShift);
#endif
        }

        public static bool Jump()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return TouchControls.JumpPressed || (k != null && k.spaceKey.wasPressedThisFrame) || (g != null && g.buttonSouth.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Space);
#endif
        }

        /// <summary>Camera orbit in degrees for this frame (x = yaw, y = pitch).</summary>
        public static Vector2 Look()
        {
            Vector2 l = Vector2.zero;
            float dt = Time.unscaledDeltaTime;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current; var k = Keyboard.current; var g = Gamepad.current;
            if (m != null)
            {
                // normal third-person controls: while the mouse is captured, just moving it turns the camera
                if (GameManager.MouseCaptured) l += m.delta.ReadValue() * MouseSensitivity;
                else if (m.rightButton.isPressed) l += m.delta.ReadValue() * 0.18f;
            }
            if (k != null)
            {
                if (k.qKey.isPressed) l.x -= 110f * dt;
                if (k.eKey.isPressed) l.x += 110f * dt;
            }
            if (g != null) l += g.rightStick.ReadValue() * 130f * dt;
            l += TouchControls.Look;
#else
            if (Input.GetMouseButton(1)) l += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 3f;
            if (Input.GetKey(KeyCode.Q)) l.x -= 110f * dt;
            if (Input.GetKey(KeyCode.E)) l.x += 110f * dt;
#endif
            return l;
        }

        public static float Zoom()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null ? Mathf.Clamp(m.scroll.ReadValue().y, -1f, 1f) : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        public static bool MapToggle()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return TouchControls.MapPressed || (k != null && (k.mKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame)) || (g != null && g.buttonNorth.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        public static bool Restart()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && k.rKey.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        public static bool Tip()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && (k.hKey.wasPressedThisFrame || k.tKey.wasPressedThisFrame)) || (g != null && g.buttonWest.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.T);
#endif
        }

        public static bool Confirm()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) ||
                   (g != null && (g.startButton.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame));
#else
            return Input.GetKeyDown(KeyCode.Return);
#endif
        }

        public static bool Pause()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)) || (g != null && g.startButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
        }
    }
}
