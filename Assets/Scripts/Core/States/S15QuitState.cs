#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S15 · Zakonczenie sesji. Tak/Nie; informacja o zapisie danych. Telefon: "Sesja zakonczona".
    /// Kontrolery: LS wybor; A potwierdz; B/Menu anuluj.
    /// P08/P22 (wejscie): potwierdzenie wyjscia / zakonczenia.
    /// P09: S15 -&gt; koniec (A: Tak - zapis preferencji i zamkniecie aplikacji).
    /// P28: S15 -&gt; S3/S12 (B: Nie - anulowanie zakonczenia).
    /// </summary>
    public sealed class S15QuitState : AppState
    {
        private int _selected; // 0 = Tak, 1 = Nie

        public S15QuitState() : base(StateId.S15) { }

        public override void Enter()
        {
            _selected = 0;
            RefreshTaskBar("phase.S15");
            S.Hud.SetHints(Tr("s15.hint1"), Tr("s15.hint2"));
            ShowPanel();
        }

        private void ShowPanel()
        {
            S.Hud.SetPanel(Tr("s15.title"), new[]
            {
                Tr("s15.line.question"),
                Tr("s15.line.info")
            }, new[] { Tr("s15.opt.yes"), Tr("s15.opt.no") }, _selected);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.NavigateUp:
                case GameAction.NavigateDown:
                    _selected = 1 - _selected;
                    S.Hud.SetSelection(_selected);
                    break;
                case GameAction.Confirm:
                    if (_selected == 0)
                    {
                        // P09: zapis preferencji i zamkniecie aplikacji
                        S.Save.SavePreferences();
                        Fire(GameEvent.Confirmed);
                    }
                    else
                    {
                        Fire(GameEvent.QuitDeclined);
                    }
                    break;
                case GameAction.Back:
                case GameAction.Menu:
                    // P28: B: Nie - anulowanie zakonczenia
                    Fire(GameEvent.QuitDeclined);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s15.help"), 4f);
                    break;
            }
        }
    }
}
