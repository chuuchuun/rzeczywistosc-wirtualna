#nullable enable
using System;
using Glinianka.Input;
using UnityEngine;

namespace Glinianka.Unity
{
    /// <summary>
    /// Podgladowe zrodlo wejscia na klawiaturze (zastepuje Meta Quest Touch w edytorze):
    /// Enter = A, Backspace = B, X = X, Y = Y, Tab = Menu, strzalki/LS = nawigacja,
    /// Shift = RT (docisk), Ctrl = LT (magnes), G = RG (uchwyt).
    /// </summary>
    public sealed class KeyboardInputProvider : IInputFrameProvider
    {
        public InputFrame ReadFrame(float deltaTime)
        {
            var frame = new InputFrame();
            try
            {
                frame.A = UnityEngine.Input.GetKey(KeyCode.Return) || UnityEngine.Input.GetKey(KeyCode.KeypadEnter) || UnityEngine.Input.GetKey(KeyCode.JoystickButton0);
                frame.B = UnityEngine.Input.GetKey(KeyCode.Backspace) || UnityEngine.Input.GetKey(KeyCode.JoystickButton1);
                frame.X = UnityEngine.Input.GetKey(KeyCode.X) || UnityEngine.Input.GetKey(KeyCode.JoystickButton2);
                frame.Y = UnityEngine.Input.GetKey(KeyCode.Y) || UnityEngine.Input.GetKey(KeyCode.JoystickButton3);
                frame.Menu = UnityEngine.Input.GetKey(KeyCode.Tab) || UnityEngine.Input.GetKey(KeyCode.JoystickButton7);
                frame.RT = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift) ? 1f : 0f;
                frame.LT = UnityEngine.Input.GetKey(KeyCode.LeftControl) || UnityEngine.Input.GetKey(KeyCode.RightControl) ? 1f : 0f;
                frame.RG = UnityEngine.Input.GetKey(KeyCode.G);

                float x = 0f, y = 0f;
                if (UnityEngine.Input.GetKey(KeyCode.UpArrow) || UnityEngine.Input.GetKey(KeyCode.W)) y += 1f;
                if (UnityEngine.Input.GetKey(KeyCode.DownArrow) || UnityEngine.Input.GetKey(KeyCode.S)) y -= 1f;
                if (UnityEngine.Input.GetKey(KeyCode.RightArrow) || UnityEngine.Input.GetKey(KeyCode.D)) x += 1f;
                if (UnityEngine.Input.GetKey(KeyCode.LeftArrow) || UnityEngine.Input.GetKey(KeyCode.A)) x -= 1f;
                frame.LeftStick = new StickVector(x, y);
            }
            catch (InvalidOperationException)
            {
                // Legacy Input Manager wylaczony (Active Input Handling = Input System only) - brak wejscia klawiatury.
                return InputFrame.Empty;
            }
            return frame;
        }
    }
}
