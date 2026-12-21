#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S14 · Utrata polaczenia (nakladka). Utracone urzadzenie, auto-reconnect (10 prob co 3 s).
    /// Telefon P8: komunikat i "Ponow".
    /// Kontrolery: LS wybor; A ponow/offline; B minimalizuj (tylko telefon); Menu zapisz i wyjdz; Y pomoc.
    /// P25 (wejscie): zamrozenie sceny i auto-reconnect.
    /// P26: S14 -&gt; poprzedni (polaczenie wrocilo lub A: Kontynuuj offline).
    /// P27: S14 -&gt; S13 (brak kontrolerow &gt; 30 s) - zapis checkpointu i pauza.
    /// </summary>
    public sealed class S14ConnectionLostState : OverlayState
    {
        public S14ConnectionLostState() : base(StateId.S14) { }

        public override void Enter()
        {
            // Zdarzenia Link.ConnectionRestored / ControllersLostTimeout (P26/P27) sa podlaczone
            // w AppStateMachine i dzialaja niezaleznie od stanu.
            S.Hud.SetHints(Tr("s14.hint1"), Tr("s14.hint2"));
            ShowPanel();
        }

        private void ShowPanel()
        {
            string device = !S.Link.ControllersConnected ? Tr("s14.dev.controllers") : Tr("s14.dev.phone");
            S.Hud.SetPanel(Tr("s14.title"), new[]
            {
                string.Format(Tr("s14.line.lost"), device),
                Tr("s14.line.reconnect")
            });
        }

        public override void Tick(float dt)
        {
            // status urzadzenia w panelu moze sie zmienic w trakcie awarii
            ShowPanel();
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    // A: ponow / kontynuuj offline (P26)
                    Fire(GameEvent.ConnectionRestored);
                    break;
                case GameAction.Back:
                    // B: minimalizuj (tylko telefon)
                    S.Hud.Caption(Tr("s14.caption.minimized"), 2f);
                    break;
                case GameAction.Menu:
                    // Menu: zapisz i wyjdz
                    Machine.SaveAndExitToMenu();
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s14.help"), 4f);
                    break;
            }
        }
    }
}
