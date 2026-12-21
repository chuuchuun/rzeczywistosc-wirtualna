#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S8 · Formowanie: zdobienie. Szablon zdobienia, licznik naciec i uchwytow, ostrzezenie o peknieciu.
    /// 6DoF - ciecie i zdobienie; RT ciecie; LT magnes; RG uchwyt; A zakoncz; X cofnij;
    /// Y szablon/symetria; B checkpoint S7; Menu pauza.
    /// P13: S8 -&gt; S9, gdy wymagane zdobienia (lub 1 w trybie swobodnym) + A.
    /// </summary>
    public sealed class S8DecoratingState : FormingStateBase
    {
        private bool _decorOk;

        public S8DecoratingState() : base(StateId.S8) { }

        protected override string Hint1Key => "s8.hint1";
        protected override string Hint2Key => "s8.hint2";
        protected override string HelpKey => "s8.help";

        protected override void OnEnterForming()
        {
            S.Craft.BeginPhase(StateId.S8);
            _decorOk = S.Craft.DecorationsSatisfied;
            S.Craft.DecorationsSatisfiedChanged += OnDecorationsChanged;
            S.Craft.WallCollapsed += OnWallCollapsed;
            S.Hud.SetPanel(Tr("s8.title"), new[] { Tr("s8.line.body"), _decorOk ? Tr("s8.line.ok") : Tr("s8.line.progress") });
        }

        protected override void OnExitForming()
        {
            S.Craft.DecorationsSatisfiedChanged -= OnDecorationsChanged;
            S.Craft.WallCollapsed -= OnWallCollapsed;
        }

        private void OnDecorationsChanged(bool ok)
        {
            _decorOk = ok;
            if (ok) S.Hud.Caption(Tr("s8.caption.ok"), 2f);
            OnRefreshPrompt();
        }

        protected override void OnRefreshPrompt()
        {
            if (_decorOk)
            {
                S.Hud.ShowPrompt("A", 0f);
                S.Hud.SetPanelLines(new[] { Tr("s8.line.body"), Tr("s8.line.ok") });
            }
            else
            {
                S.Hud.ClearPrompt();
                S.Hud.SetPanelLines(new[] { Tr("s8.line.body"), Tr("s8.line.progress") });
            }
        }

        protected override void OnConfirm()
        {
            if (_decorOk) Fire(GameEvent.DecorationAccepted);
            else S.Hud.Caption(Tr("s8.caption.notready"), 2.5f);
        }
    }
}
