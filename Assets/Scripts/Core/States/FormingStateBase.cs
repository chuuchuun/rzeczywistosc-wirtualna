#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// Wspolna obsluga stanow formowania S6-S8 (Etap II, tabela 3):
    /// A - potwierdzenie, X - cofniecie, Y - pomoc/prowadnice, Y (2 s) - recentrowanie,
    /// B (przytrzymanie) + A - powrot do checkpointu (P14), Menu - pauza (P15).
    /// </summary>
    public abstract class FormingStateBase : AppState
    {
        protected bool PendingRestore;
        protected bool Collapsed;

        protected FormingStateBase(StateId id) : base(id) { }

        protected abstract string Hint1Key { get; }
        protected abstract string Hint2Key { get; }
        protected abstract string HelpKey { get; }

        protected virtual string PhaseKey => "phase." + Id;

        protected abstract void OnEnterForming();
        protected abstract void OnExitForming();
        protected abstract void OnConfirm();
        protected abstract void OnRefreshPrompt();

        public override void Enter()
        {
            PendingRestore = false;
            Collapsed = false;
            S.SceneFlow.Go(Location.Pracownia);
            RefreshTaskBar(PhaseKey);
            S.Hud.SetHints(Tr(Hint1Key), Tr(Hint2Key));
            OnEnterForming();
            OnRefreshPrompt();
        }

        public override void Exit()
        {
            OnExitForming();
        }

        public override void Tick(float dt)
        {
            S.Hud.SetTelemetry(S.Craft.Telemetry);
        }

        protected void OnWallCollapsed()
        {
            Collapsed = true;
            S.Hud.Caption(Tr("s8.caption.collapse"), 3f);
        }

        protected void SubmitRestorePrompt()
        {
            PendingRestore = true;
            S.Hud.ShowPrompt("A", 0f);
            S.Hud.Caption(Tr("restore.confirm"));
        }

        protected void CancelRestorePrompt()
        {
            PendingRestore = false;
            S.Hud.Caption("");
            OnRefreshPrompt();
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    if (PendingRestore)
                    {
                        PendingRestore = false;
                        S.Hud.Caption("");
                        S.Hud.ClearPrompt();
                        Fire(GameEvent.RestoreCheckpoint);
                    }
                    else
                    {
                        OnConfirm();
                    }
                    break;
                case GameAction.Back:
                    if (PendingRestore) CancelRestorePrompt();
                    else S.Hud.Caption(Tr("restore.hint"), 2f);
                    break;
                case GameAction.HoldBack:
                    if (!PendingRestore) SubmitRestorePrompt();
                    break;
                case GameAction.Undo:
                    S.Craft.Undo();
                    S.Hud.Caption(Tr("hud.undo"), 1.5f);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr(HelpKey), 4f);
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
