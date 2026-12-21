#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S12 · Ocena i wyniki. Symetria, grubosc, zgodnosc z wzorem, gwiazdki i statystyki.
    /// Telefon P7: wynik i zapis zdjecia.
    /// Kontrolery: LS nawigacja; A wybor; B podglad wazonu; Y szczegoly; Menu menu.
    /// P19 (wejscie): obliczenie ocen, zapis wyniku i miniatury.
    /// P20: -&gt; S5 (Nowa sesja), P21: -&gt; S3 (Menu glowne), P22: -&gt; S15 (Zakoncz).
    /// </summary>
    public sealed class S12ResultsState : AppState
    {
        private const int OptionCount = 3;
        private ScoreResult _score = new ScoreResult();
        private int _selected;
        private bool _showDetails;
        private bool _showPreview;

        public S12ResultsState() : base(StateId.S12) { }

        public ScoreResult Score => _score;

        public override void Enter()
        {
            S.SceneFlow.Go(Location.StanowiskoMalarskie);
            // Powrot z S15 (P28 "B: Nie") nie powtarza oceny ani zapisu wyniku.
            if (Machine.PreviousStateId == StateId.S11)
            {
                S.SceneFlow.PlayTransition(SceneFlow.AnimResultsBoard);
                S.Craft.BeginPhase(StateId.S12);
                var pattern = S.Tasks.Get(S.Session.TaskIndex);
                _score = S.Craft.Evaluate(pattern);
                // P19: zapis wyniku i miniatury wazonu do galerii
                S.Save.SaveResult(_score, S.Craft.CaptureThumbnail());
                S.Session.Stop();
            }
            _selected = 0;
            _showDetails = false;
            _showPreview = false;

            RefreshTaskBar("phase.S12");
            S.Hud.SetHints(Tr("s12.hint1"), Tr("s12.hint2"));
            ShowResults();
        }

        private void ShowResults()
        {
            var lines = new List<string>
            {
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.symmetry"), (int)Math.Round(_score.Symmetry * 100f)),
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.thickness"), (int)Math.Round(_score.Thickness * 100f)),
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.pattern"), (int)Math.Round(_score.PatternMatch * 100f)),
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.stars"), StarsText(_score.Stars)),
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.time"), TimeText(S.Session.Timer)),
                string.Format(CultureInfo.InvariantCulture, Tr("s12.line.task"), S.Session.TaskIndex, S.Session.TaskCount)
            };
            if (_showDetails)
            {
                var pattern = S.Tasks.Get(S.Session.TaskIndex);
                lines.Add(string.Format(CultureInfo.InvariantCulture, Tr("s12.line.details"), pattern.Name, pattern.MinSymmetryPercent));
            }
            if (_showPreview) lines.Add(Tr("s12.caption.preview"));

            S.Hud.SetPanel(Tr("s12.title"), lines, new[]
            {
                Tr("s12.opt.new"), Tr("s12.opt.menu"), Tr("s12.opt.quit")
            }, _selected);
        }

        private static string StarsText(int stars)
        {
            if (stars < 0) stars = 0;
            if (stars > 3) stars = 3;
            return new string('★', stars) + new string('☆', 3 - stars);
        }

        private static string TimeText(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", s / 60, s % 60);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.NavigateUp:
                    _selected = (_selected - 1 + OptionCount) % OptionCount;
                    S.Hud.SetSelection(_selected);
                    break;
                case GameAction.NavigateDown:
                    _selected = (_selected + 1) % OptionCount;
                    S.Hud.SetSelection(_selected);
                    break;
                case GameAction.Confirm:
                    switch (_selected)
                    {
                        case 0:
                            // P20: reset sesji z zachowaniem konfiguracji; nastepne zadanie
                            S.Session.AdvanceTask();
                            S.Session.ResetKeepingConfig();
                            Fire(GameEvent.NewSessionSelected);
                            break;
                        case 1:
                            Fire(GameEvent.MainMenuSelected);
                            break;
                        case 2:
                            Fire(GameEvent.QuitSelected);
                            break;
                    }
                    break;
                case GameAction.Back:
                    _showPreview = !_showPreview;
                    ShowResults();
                    break;
                case GameAction.Help:
                    _showDetails = !_showDetails;
                    ShowResults();
                    break;
                case GameAction.Menu:
                    S.Hud.Caption(Tr("s12.caption.menu"), 2f);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
            }
        }
    }
}
