#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S6 · Formowanie: centrowanie gliny. Bryla gliny, tarcza centrowania, obroty i nacisk.
    /// 6DoF - pozycja narzedzia; RT docisk; LT magnes; A potwierdz; X cofnij; Y prowadnice;
    /// B checkpoint S6; Menu pauza.
    /// P10 (wejscie): bryla gliny, start timera, checkpoint S6.
    /// P11: S6 -&gt; S7, gdy odchylenie srodka &lt; 5 mm przez 2 s + A (zdarzenie ClayCentered z modulu Craft).
    /// </summary>
    public sealed class S6CenteringState : FormingStateBase
    {
        private bool _centered;

        public S6CenteringState() : base(StateId.S6) { }

        protected override string Hint1Key => "s6.hint1";
        protected override string Hint2Key => "s6.hint2";
        protected override string HelpKey => "s6.help";

        protected override void OnEnterForming()
        {
            _centered = false;
            // P10: nowa bryla gliny, start timera sesji
            S.Craft.ResetClay();
            S.Craft.BeginPhase(StateId.S6);
            S.Session.StartTimer();
            S.Craft.ClayCentered += OnClayCentered;
            S.Craft.WallCollapsed += OnWallCollapsed;
            S.Hud.SetPanel(Tr("s6.title"), new[] { Tr("s6.line.body"), Tr("s6.line.waiting") });
        }

        protected override void OnExitForming()
        {
            S.Craft.ClayCentered -= OnClayCentered;
            S.Craft.WallCollapsed -= OnWallCollapsed;
        }

        private void OnClayCentered()
        {
            _centered = true;
            S.Hud.Caption(Tr("s6.caption.centered"), 2f);
            OnRefreshPrompt();
        }

        protected override void OnRefreshPrompt()
        {
            if (_centered)
            {
                S.Hud.ShowPrompt("A", 0f);
                S.Hud.SetPanelLines(new[] { Tr("s6.line.body"), Tr("s6.line.centered") });
            }
            else
            {
                S.Hud.ClearPrompt();
                S.Hud.SetPanelLines(new[] { Tr("s6.line.body"), Tr("s6.line.waiting") });
            }
        }

        protected override void OnConfirm()
        {
            if (_centered) Fire(GameEvent.Centered);
            else S.Hud.Caption(Tr("s6.caption.waiting"), 2f);
        }
    }
}
