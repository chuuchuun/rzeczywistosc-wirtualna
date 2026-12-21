#nullable enable
using System;
using System.Globalization;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S4 · Samouczek. Szesc krokow, dlon-wskazowka, licznik krokow. Telefon P4: podswietlone narzedzie.
    /// Kontrolery: jak w formowaniu (ruch kontrolera); A dalej; Y powtorz; B (2 s) pomin; Menu pauza.
    /// P05: S4 -&gt; S3 (ostatni krok lub przytrzymanie B) - zapis flagi ukonczenia samouczka.
    /// </summary>
    public sealed class S4TutorialState : AppState
    {
        public S4TutorialState() : base(StateId.S4) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            S.Tutorial.Restart();
            RefreshTaskBar("phase.S4");
            S.Hud.SetHints(Tr("s4.hint1"), Tr("s4.hint2"));
            ShowStep();
        }

        private void ShowStep()
        {
            int total = S.Tutorial.TotalSteps;
            int step = Math.Min(S.Tutorial.StepIndex + 1, total);
            S.Hud.SetPanel(Tr("s4.title"), new[]
            {
                string.Format(CultureInfo.InvariantCulture, Tr("s4.counter"), step, total),
                Tr("s4.step." + step)
            });
        }

        private void CompleteTutorial()
        {
            // P05: zapis flagi ukonczenia samouczka
            S.Save.SetTutorialCompleted(true);
            S.Save.SavePreferences();
            S.Hud.Caption(Tr("s4.caption.done"), 1.5f);
            Fire(GameEvent.TutorialCompleted);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    S.Tutorial.Next();
                    if (S.Tutorial.IsFinished) CompleteTutorial();
                    else ShowStep();
                    break;
                case GameAction.Help:
                    S.Tutorial.Repeat();
                    S.Hud.Caption(Tr("s4.caption.repeat"), 2f);
                    ShowStep();
                    break;
                case GameAction.HoldBack:
                    S.Tutorial.Skip();
                    CompleteTutorial();
                    break;
                case GameAction.Menu:
                    Fire(GameEvent.MenuPressed);
                    break;
            }
        }
    }
}
