using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace HoonTown
{
    /// <summary>
    /// One finger or the mouse, read the same way whichever input system the project uses.
    /// Call Tick once at the start of every frame.
    /// </summary>
    public static class PointerInput
    {
        public static Vector2 Position;
        public static bool Down, Up, Held;      // pressed this frame, released this frame, currently down
        public static float Scroll;             // mouse wheel, positive is up
        public static bool Pinching;
        public static float PinchRatio = 1f;    // above 1 when two fingers move together
        public static bool Back;                // Android back button or Escape

        static float lastPinch;

        public static void Tick()
        {
            int fingers = 0;
            Vector2 a = Vector2.zero, b = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Touchscreen screen = Touchscreen.current;
            if (screen != null)
            {
                for (int i = 0; i < screen.touches.Count; i++)
                {
                    TouchControl t = screen.touches[i];
                    if (!t.press.isPressed) continue;
                    if (fingers == 0) a = t.position.ReadValue(); else if (fingers == 1) b = t.position.ReadValue();
                    fingers++;
                }
            }
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                Position = pointer.position.ReadValue();
                Down = pointer.press.wasPressedThisFrame; Up = pointer.press.wasReleasedThisFrame; Held = pointer.press.isPressed;
            }
            else { Down = Up = Held = false; }
            Scroll = Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) : 0f;
            Back = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            fingers = Input.touchCount;
            if (fingers > 0) a = Input.GetTouch(0).position;
            if (fingers > 1) b = Input.GetTouch(1).position;
            Position = Input.mousePosition;
            Down = Input.GetMouseButtonDown(0); Up = Input.GetMouseButtonUp(0); Held = Input.GetMouseButton(0);
            Scroll = Mathf.Clamp(Input.mouseScrollDelta.y, -1f, 1f);
            Back = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (fingers >= 2)
            {
                float dist = Mathf.Max(1f, Vector2.Distance(a, b));
                PinchRatio = Pinching ? lastPinch / dist : 1f;
                Pinching = true;
                lastPinch = dist;
            }
            else { Pinching = false; PinchRatio = 1f; }
        }
    }
}
