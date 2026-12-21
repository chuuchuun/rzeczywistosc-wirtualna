#nullable enable
using System.Collections.Generic;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S13 · Pauza (nakladka). Wznow, Ustawienia, Sterowanie, Zapisz i wyjdz; scena zatrzymana.
    /// Telefon: baner pauzy.
    /// Kontrolery: LS nawigacja; A wybor; B/Menu wznow; Y pomoc.
    /// P15/P18 (wejscie): pauza, timer i animacje zatrzymane.
    /// P23: S13 -&gt; poprzedni (A: Wznow, odliczanie 3-2-1); P24: S13 -&gt; S3 (A: Zapisz i wyjdz).
    /// </summary>
    public sealed class S13PauseState : OverlayState
    {
        private const int OptionCount = 4;
        private int _selected;
        private string _info = "";

        public S13PauseState() : base(StateId.S13) { }

        public override void Enter()
        {
            _selected = 0;
            _info = "";
            S.Hud.SetHints(Tr("s13.hint1"), Tr("s13.hint2"));
            ShowPanel();
        }

        private void ShowPanel()
        {
            var lines = new List<string> { Tr("s13.line.body") };
            if (_info.Length > 0) lines.Add(_info);
            S.Hud.SetPanel(Tr("s13.title"), lines, new[]
            {
                Tr("s13.opt.resume"), Tr("s13.opt.settings"), Tr("s13.opt.controls"), Tr("s13.opt.saveexit")
            }, _selected);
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
                            Fire(GameEvent.ResumeSelected); // P23
                            break;
                        case 1:
                            _info = _info == Tr("s13.caption.settings") ? "" : Tr("s13.caption.settings");
                            ShowPanel();
                            break;
                        case 2:
                            _info = _info == Tr("s13.caption.controls") ? "" : Tr("s13.caption.controls");
                            ShowPanel();
                            break;
                        case 3:
                            Fire(GameEvent.SaveAndExit); // P24
                            break;
                    }
                    break;
                case GameAction.Back:
                case GameAction.Menu:
                    // B/Menu wznow
                    Fire(GameEvent.ResumeSelected);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s13.help"), 4f);
                    break;
            }
        }
    }
}
