#nullable enable
using System.Collections.Generic;

namespace Glinianka.Core.States
{
    /// <summary>Fabryka wszystkich stanow S1-S15 (ConcreteStates z rysunku 2 Etapu III).</summary>
    public static class CoreStates
    {
        public static IEnumerable<AppState> CreateAll()
        {
            return new AppState[]
            {
                new S1BootState(),
                new S2PairingState(),
                new S3MainMenuState(),
                new S4TutorialState(),
                new S5BriefingState(),
                new S6CenteringState(),
                new S7ShapingState(),
                new S8DecoratingState(),
                new S9TransferState(),
                new S10FiringState(),
                new S11PaintingState(),
                new S12ResultsState(),
                new S13PauseState(),
                new S14ConnectionLostState(),
                new S15QuitState()
            };
        }
    }
}
