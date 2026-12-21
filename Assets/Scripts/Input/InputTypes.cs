#nullable enable
using System;

namespace Glinianka.Input
{
    /// <summary>Przyciski kontrolerow Meta Quest Touch uzywane przez aplikacje (Etap II, tabela 2).</summary>
    public enum InputButton
    {
        A,
        B,
        X,
        Y,
        Menu,
        LT,
        RT,
        RG
    }

    /// <summary>Wektor galki analogowej (bez zaleznosci od UnityEngine).</summary>
    public struct StickVector
    {
        public float X;
        public float Y;

        public StickVector(float x, float y) { X = x; Y = y; }
        public static StickVector Zero => new StickVector(0f, 0f);
    }

    /// <summary>Pozycja w przestrzeni (zamiennik UnityEngine.Vector3 dla czystego C#).</summary>
    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec3 Zero => new Vec3(0f, 0f, 0f);
    }

    /// <summary>Kwaternion orientacji (zamiennik UnityEngine.Quaternion dla czystego C#).</summary>
    public struct Quat
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public Quat(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static Quat Identity => new Quat(0f, 0f, 0f, 1f);
    }

    /// <summary>Poza kontrolera (ControllerPose z diagramu modulu Input).</summary>
    public struct ControllerPose
    {
        public Vec3 Position;
        public Quat Rotation;

        public ControllerPose(Vec3 position, Quat rotation) { Position = position; Rotation = rotation; }
        public static ControllerPose Identity => new ControllerPose(Vec3.Zero, Quat.Identity);
    }

    /// <summary>
    /// Wynik odczytu kontrolerow w jednej klatce (InputFrame, Etap III, rysunek 3):
    /// leftStick, rightStick, LT, RT, RG, A, B, X, Y, Menu, rightPose (+ leftPose).
    /// </summary>
    public struct InputFrame
    {
        public StickVector LeftStick;
        public StickVector RightStick;
        public float LT;
        public float RT;
        public bool RG;
        public bool A;
        public bool B;
        public bool X;
        public bool Y;
        public bool Menu;
        public ControllerPose LeftPose;
        public ControllerPose RightPose;

        public static InputFrame Empty => default;

        public bool IsPressed(InputButton button)
        {
            switch (button)
            {
                case InputButton.A: return A;
                case InputButton.B: return B;
                case InputButton.X: return X;
                case InputButton.Y: return Y;
                case InputButton.Menu: return Menu;
                case InputButton.LT: return LT > 0.5f;
                case InputButton.RT: return RT > 0.5f;
                case InputButton.RG: return RG;
                default: return false;
            }
        }
    }

    /// <summary>Zrodlo klatek wejsciowych (OVRInput / Meta XR SDK w goglach, klawiatura w edytorze).</summary>
    public interface IInputFrameProvider
    {
        InputFrame ReadFrame(float deltaTime);
    }
}
