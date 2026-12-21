#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S7 · Formowanie: ksztaltowanie wazonu. Profil docelowy, mapa grubosci, wysokosc; wzor zablokowany.
    /// 6DoF - ksztaltowanie; RT praca; LT magnes; RG doklej gline; A potwierdz; X cofnij;
    /// Y profil/grubosc/siatka; B checkpoint S6; Menu pauza.
    /// P12: S7 -&gt; S8, gdy profil &lt;= 8% i grubosc 6-12 mm na &gt;= 90% powierzchni + A.
    /// </summary>
    public sealed class S7ShapingState : FormingStateBase
    {
        private bool _shapeOk;

        public S7ShapingState() : base(StateId.S7) { }

        protected override string Hint1Key => "s7.hint1";
        protected override string Hint2Key => "s7.hint2";
        protected override string HelpKey => "s7.help";

        protected override void OnEnterForming()
        {
            S.Craft.BeginPhase(StateId.S7);
            _shapeOk = S.Craft.ShapeAcceptable;
            S.Craft.ShapeAcceptabilityChanged += OnShapeAcceptabilityChanged;
            S.Craft.WallCollapsed += OnWallCollapsed;
            S.Hud.SetPanel(Tr("s7.title"), new[] { Tr("s7.line.body"), _shapeOk ? Tr("s7.line.ok") : Tr("s7.line.progress") });
        }

        protected override void OnExitForming()
        {
            S.Craft.ShapeAcceptabilityChanged -= OnShapeAcceptabilityChanged;
            S.Craft.WallCollapsed -= OnWallCollapsed;
        }

        private void OnShapeAcceptabilityChanged(bool ok)
        {
            _shapeOk = ok;
            if (ok) S.Hud.Caption(Tr("s7.caption.ok"), 2f);
            OnRefreshPrompt();
        }

        protected override void OnRefreshPrompt()
        {
            if (_shapeOk)
            {
                S.Hud.ShowPrompt("A", 0f);
                S.Hud.SetPanelLines(new[] { Tr("s7.line.body"), Tr("s7.line.ok") });
            }
            else
            {
                S.Hud.ClearPrompt();
                S.Hud.SetPanelLines(new[] { Tr("s7.line.body"), Tr("s7.line.progress") });
            }
        }

        protected override void OnConfirm()
        {
            if (_shapeOk) Fire(GameEvent.ShapeAccepted);
            else S.Hud.Caption(Tr("s7.caption.notready"), 2.5f);
        }
    }
}
