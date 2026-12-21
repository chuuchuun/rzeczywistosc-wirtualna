#nullable enable
using Glinianka.Shared.Contracts;

namespace Glinianka.Link
{
    /// <summary>
    /// Modul Link: TutorialController (Etap III, rysunek 3).
    /// - steps: 6, - index: int; + Next(), + Repeat(), + Skip().
    /// Samouczek S4 w szesciu krokach; uzywa tego samego sterowania co formowanie.
    /// </summary>
    public sealed class TutorialController : ITutorialController
    {
        public const int DefaultSteps = 6;

        private readonly int _steps;

        public int TotalSteps => _steps;

        /// <summary>- index: biezacy krok 0..steps (steps = ukonczony).</summary>
        public int StepIndex { get; private set; }

        public bool IsFinished => StepIndex >= _steps;

        public TutorialController(int steps = DefaultSteps)
        {
            _steps = steps < 1 ? 1 : steps;
        }

        /// <summary>+ Next(): nastepny krok (po ostatnim samouczek jest ukonczony).</summary>
        public void Next()
        {
            if (StepIndex < _steps) StepIndex++;
        }

        /// <summary>+ Repeat(): powtorzenie biezacego kroku (Y).</summary>
        public void Repeat()
        {
            // Krok pozostaje bez zmian; metoda istnieje dla pelnej zgodnosci z diagramem.
        }

        /// <summary>+ Skip(): pominiecie samouczka (przytrzymanie B 2 s).</summary>
        public void Skip()
        {
            StepIndex = _steps;
        }

        public void Restart()
        {
            StepIndex = 0;
        }
    }
}
