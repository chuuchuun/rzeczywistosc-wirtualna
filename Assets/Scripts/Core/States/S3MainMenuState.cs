#nullable enable
using System.Collections.Generic;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S3 · Menu glowne. Pozycje: Kontynuuj (gdy istnieje zapis), Nowa sesja, Samouczek,
    /// Ustawienia, O aplikacji, Zakoncz; status polaczen.
    /// Kontrolery: LS nawigacja; A wybor; B powrot; Y pomoc.
    /// P04: -&gt; S4, P06: -&gt; S5 (nowa sesja), P07: -&gt; S6-S11 (kontynuuj), P08: -&gt; S15.
    /// </summary>
    public sealed class S3MainMenuState : AppState
    {
        private readonly List<string> _optionKeys = new List<string>();
        private int _selected;
        private bool _hasSave;
        private string _infoKey = "";

        public S3MainMenuState() : base(StateId.S3) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            _selected = 0;
            _infoKey = "";
            _hasSave = S.Save.LoadCheckpoint();
            RefreshTaskBar("phase.S3");
            S.Hud.SetHints(Tr("s3.hint1"), Tr("s3.hint2"));
            ShowMenu();
        }

        private ToolConfig ActiveConfig() => S.Link.CurrentConfig ?? S.Save.LastConfig ?? ToolConfig.Default;

        private void ShowMenu()
        {
            _optionKeys.Clear();
            if (_hasSave) _optionKeys.Add("continue");
            _optionKeys.Add("new");
            _optionKeys.Add("tutorial");
            _optionKeys.Add("settings");
            _optionKeys.Add("about");
            _optionKeys.Add("quit");
            if (_selected >= _optionKeys.Count) _selected = 0;

            var labels = new List<string>();
            foreach (var key in _optionKeys) labels.Add(Tr("s3.opt." + key));

            var lines = new List<string> { Tr("s3.line.status") };
            if (_infoKey.Length > 0) lines.Add(Tr(_infoKey));

            S.Hud.SetPanel(Tr("s3.title"), lines, labels, _selected);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.NavigateUp:
                    Move(-1);
                    break;
                case GameAction.NavigateDown:
                    Move(+1);
                    break;
                case GameAction.Confirm:
                    Activate();
                    break;
                case GameAction.Back:
                    if (_infoKey.Length > 0)
                    {
                        _infoKey = "";
                        ShowMenu();
                    }
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s3.help"), 4f);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
            }
        }

        private void Move(int delta)
        {
            if (_optionKeys.Count == 0) return;
            _selected = (_selected + delta + _optionKeys.Count) % _optionKeys.Count;
            S.Hud.SetSelection(_selected);
        }

        private void Activate()
        {
            if (_selected < 0 || _selected >= _optionKeys.Count) return;
            switch (_optionKeys[_selected])
            {
                case "continue":
                    if (!_hasSave) { ShowMenu(); return; }
                    // P07: odtworzenie checkpointu (konfiguracja z checkpointu)
                    S.Session.RestoreFromCheckpoint(S.Save.CheckpointState!.Value, S.Save.CheckpointElapsed, S.Save.CheckpointTaskIndex, S.Save.CheckpointConfig);
                    Fire(GameEvent.ContinueSelected);
                    break;
                case "new":
                    // P06: nowa sesja
                    S.Session.NewSession(ActiveConfig());
                    Fire(GameEvent.NewSessionSelected);
                    break;
                case "tutorial":
                    Fire(GameEvent.TutorialSelected);
                    break;
                case "settings":
                    _infoKey = _infoKey == "s3.settings.body" ? "" : "s3.settings.body";
                    ShowMenu();
                    break;
                case "about":
                    _infoKey = _infoKey == "s3.about.body" ? "" : "s3.about.body";
                    ShowMenu();
                    break;
                case "quit":
                    Fire(GameEvent.QuitSelected);
                    break;
            }
        }
    }
}
