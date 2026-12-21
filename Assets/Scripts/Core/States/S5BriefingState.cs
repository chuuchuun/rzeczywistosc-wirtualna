#nullable enable
using System.Collections.Generic;
using System.Globalization;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S5 · Briefing zadania. Zadanie n/4, profil, wymagania (wysokosc 24-28 cm, scianki 6-12 mm,
    /// symetria &gt;= 85%), Start. Telefon P4: wzor i narzedzia.
    /// Kontrolery: LS Start/Wroc; A start; B wroc; Y legenda; Menu pauza.
    /// P10: S5 -&gt; S6 (A: Start; konfiguracja z telefonu lub wartosci domyslne).
    /// </summary>
    public sealed class S5BriefingState : AppState
    {
        private int _selected; // 0 = Start, 1 = Wroc

        public S5BriefingState() : base(StateId.S5) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            _selected = 0;
            RefreshTaskBar("phase.S5");
            S.Hud.SetHints(Tr("s5.hint1"), Tr("s5.hint2"));
            ShowPanel();
        }

        private void ShowPanel()
        {
            var pattern = S.Tasks.Get(S.Session.TaskIndex);
            string title = string.Format(CultureInfo.InvariantCulture, Tr("s5.title"), S.Session.TaskIndex, S.Session.TaskCount);
            var lines = new List<string>
            {
                string.Format(CultureInfo.InvariantCulture, Tr("s5.line.pattern"), pattern.Name),
                string.Format(CultureInfo.InvariantCulture, Tr("s5.line.req"),
                    pattern.MinHeightCm, pattern.MaxHeightCm, pattern.MinWallMm, pattern.MaxWallMm, pattern.MinSymmetryPercent)
            };
            S.Hud.SetPanel(title, lines, new[] { Tr("s5.opt.start"), Tr("s5.opt.back") }, _selected);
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
                        // P10: konfiguracja z telefonu lub wartosci domyslne
                        S.Session.SetConfig(S.Link.CurrentConfig ?? S.Save.LastConfig ?? ToolConfig.Default);
                        Fire(GameEvent.StartSelected);
                    }
                    else
                    {
                        Fire(GameEvent.BackToMenu);
                    }
                    break;
                case GameAction.Back:
                    Fire(GameEvent.BackToMenu);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s5.caption.legend"), 4f);
                    break;
                case GameAction.Menu:
                    Fire(GameEvent.MenuPressed);
                    break;
            }
        }
    }
}
