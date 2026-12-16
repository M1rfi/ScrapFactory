using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace ScrapFactory
{
    public sealed class FactoryInput : MonoBehaviour
    {
        private FactoryGame game;
        [SerializeField] private RectTransform buttonArea;
        [Tooltip("Fraction of the screen width needed to drag across the full track.")]
        [SerializeField, Range(0.2f, 1f)] private float dragDistance = 0.65f;

        private enum Gesture { Waiting, Horizontal, Vertical }
        private Gesture gesture;
        private bool startedOnPlayfield;
        private Vector2 dragOrigin;
        private float cartStartX;
        private bool steeringWithKeyboard;

        public void Bind(FactoryGame factory) => game = factory;

        private void Update()
        {
            if (!game || !game.IsPlaying)
            {
                startedOnPlayfield = false;
                return;
            }

            if (game.SandboxControls)
                ReadKeyboard();

            ReadTouch();
        }

        private void ReadKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            bool left = keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed;
            bool right = keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed;
            if (left != right)
                game.Cart.SteerTo(left ? -game.Cart.Travel : game.Cart.Travel);
            else if (steeringWithKeyboard)
                game.Cart.SteerTo(game.Cart.LocalPosition.x);

            steeringWithKeyboard = left != right;

            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                game.Cart.SelectTrack(true);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                game.Cart.SelectTrack(false);
            if (keyboard.spaceKey.wasPressedThisFrame)
                game.Assemble();
            if (keyboard.fKey.wasPressedThisFrame)
                game.DropOverCart();
            if (keyboard.tKey.wasPressedThisFrame)
                game.ToggleAutoDrop();
            if (game.IsPractice && keyboard.rKey.wasPressedThisFrame)
                game.ResetRun();
        }

        private void ReadTouch()
        {
            var touch = Touchscreen.current?.primaryTouch;

            bool useTouch = touch != null && (touch.press.isPressed || touch.press.wasReleasedThisFrame);
            var mouse = Mouse.current;
            bool allowMouse = game.SandboxControls;
#if UNITY_EDITOR
            allowMouse = true;
#endif
            if (!useTouch && (!allowMouse || mouse == null)) return;
            Vector2 point = useTouch ? touch.position.ReadValue() : mouse.position.ReadValue();
            bool pressed = useTouch ? touch.press.wasPressedThisFrame : mouse.leftButton.wasPressedThisFrame;
            bool held = useTouch ? touch.press.isPressed : mouse.leftButton.isPressed;
            if (pressed)
            {
                startedOnPlayfield = !RectTransformUtility.RectangleContainsScreenPoint(buttonArea, point)
                    && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject(useTouch ? touch.touchId.ReadValue() : -1));
                dragOrigin = point;
                cartStartX = game.Cart.LocalPosition.x;
                gesture = Gesture.Waiting;
            }

            if (!held || !startedOnPlayfield)
                return;

            Vector2 delta = point - dragOrigin;
            if (gesture == Gesture.Waiting)
            {
                float threshold = Mathf.Min(Screen.width, Screen.height) * 0.05f;
                if (Mathf.Abs(delta.y) > threshold && Mathf.Abs(delta.y) > Mathf.Abs(delta.x) * 1.2f)
                {
                    gesture = Gesture.Vertical;
                    game.Cart.SelectTrack(delta.y > 0f);
                }
                else if (Mathf.Abs(delta.x) > threshold && Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                {
                    gesture = Gesture.Horizontal;
                }
            }

            if (gesture == Gesture.Horizontal)
                game.Cart.SteerTo(cartStartX + delta.x * (2f * game.Cart.Travel / (Screen.width * dragDistance)));
        }
    }
}
