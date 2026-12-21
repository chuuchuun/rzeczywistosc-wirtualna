#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S11 · Malowanie. Kolor, narzedzie, pokrycie, tryb symetrii. Telefon P6: paleta 12 kolorow i 4 narzedzia.
    /// 6DoF - pociagniecia pedzla; RT nakladanie; LT symetria; RG farba; A zakoncz; X cofnij;
    /// Y szablon/pokrycie; Menu pauza.
    /// P17 (wejscie): biskwit, checkpoint S11, odblokowanie malowania.
    /// P19: S11 -&gt; S12, gdy pokrycie &gt;= 50% (wzor) lub &gt;= 20 s (swobodny) + A.
    /// </summary>
    public sealed class S11PaintingState : AppState
    {
        private bool _paintOk;

        public S11PaintingState() : base(StateId.S11) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.StanowiskoMalarskie);
            S.Craft.BeginPhase(StateId.S11);
            _paintOk = S.Craft.PaintingSatisfied;
            RefreshTaskBar("phase.S11");
            S.Hud.SetHints(Tr("s11.hint1"), Tr("s11.hint2"));
            S.Craft.PaintingSatisfiedChanged += OnPaintingSatisfiedChanged;
            S.Hud.SetPanel(Tr("s11.title"), new[] { Tr("s11.line.body"), _paintOk ? Tr("s11.line.ok") : Tr("s11.line.progress") });
            RefreshPrompt();
        }

        public override void Exit()
        {
            S.Craft.PaintingSatisfiedChanged -= OnPaintingSatisfiedChanged;
        }

        public override void Tick(float dt)
        {
            S.Hud.SetTelemetry(S.Craft.Telemetry);
        }

        private void OnPaintingSatisfiedChanged(bool ok)
        {
            _paintOk = ok;
            if (ok) S.Hud.Caption(Tr("s11.caption.ok"), 2f);
            RefreshPrompt();
        }

        private void RefreshPrompt()
        {
            if (_paintOk)
            {
                S.Hud.ShowPrompt("A", 0f);
                S.Hud.SetPanelLines(new[] { Tr("s11.line.body"), Tr("s11.line.ok") });
            }
            else
            {
                S.Hud.ClearPrompt();
                S.Hud.SetPanelLines(new[] { Tr("s11.line.body"), Tr("s11.line.progress") });
            }
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    if (_paintOk) Fire(GameEvent.PaintingAccepted);
                    else S.Hud.Caption(Tr("s11.caption.notready"), 2.5f);
                    break;
                case GameAction.Undo:
                    S.Craft.Undo();
                    S.Hud.Caption(Tr("hud.undo"), 1.5f);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s11.help"), 4f);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
                case GameAction.Menu:
                    Fire(GameEvent.MenuPressed);
                    break;
            }
        }
    }
}
