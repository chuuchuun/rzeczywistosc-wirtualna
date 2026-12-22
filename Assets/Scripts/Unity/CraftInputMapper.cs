#nullable enable
using Glinianka.Craft;
using Glinianka.Input;

namespace Glinianka.Unity
{
    /// <summary>
    /// Przepisuje klatke modulu Input (InputFrame) na wejscie modulu Craft (CraftInput).
    /// Craft i Input nie znaja sie nawzajem, wiec laczy je dopiero warstwa Unity.
    /// </summary>
    public static class CraftInputMapper
    {
        /// <summary>
        /// Poza kontrolera jest w ukladzie sledzenia, a Craft oczekuje ukladu gliny (srodek kola).
        /// Dopoki widok gliny (CraftView) nie poda polozenia kola, poza nie jest przekazywana (HasPose = false).
        /// </summary>
        public static CraftInput Map(in InputFrame frame, float? forcedTrigger = null)
        {
            ControllerPose pose = frame.RightPose;
            return CraftInput.FromController(
                rightTrigger: forcedTrigger ?? frame.RT,
                leftTrigger: frame.LT,
                leftStickY: frame.LeftStick.Y,
                rightStickY: frame.RightStick.Y,
                hasPose: false,
                toolPosition: new System.Numerics.Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z),
                toolRotation: new System.Numerics.Quaternion(pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W),
                addClay: frame.RG);
        }
    }
}
