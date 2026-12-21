#nullable enable
using System.Globalization;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S10 · Wypalanie. Temperatura, etap, postep (60 s). Telefon P5: status wypalu.
    /// Kontrolery: A przytrzymaj 2 s - start; LS obrot wazonu przed startem; Menu pauza;
    /// B brak (wypal nieodwracalny).
    /// P16 (wejscie): umieszczenie wazonu w piecu, panel wypalu.
    /// P17: S10 -&gt; S11 (wypal 100%); P18: S10 -&gt; S13 (Menu, pauza timera wypalu).
    /// </summary>
    public sealed class S10FiringState : AppState
    {
        private bool _started;
        private float _progress;
        private float _lastShownProgress = -1f;

        public S10FiringState() : base(StateId.S10) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Piecownia);
            S.Craft.BeginPhase(StateId.S10);
            _started = false;
            _progress = 0f;
            _lastShownProgress = -1f;
            RefreshTaskBar("phase.S10");
            S.Hud.SetHints(Tr("s10.hint1"), Tr("s10.hint2"));
            S.Hud.ShowPrompt("A", S.Settings.HoldSeconds);
            S.Craft.FiringProgressChanged += OnFiringProgress;
            S.Craft.FiringFinished += OnFiringFinished;
            UpdatePanel();
        }

        public override void Exit()
        {
            S.Craft.FiringProgressChanged -= OnFiringProgress;
            S.Craft.FiringFinished -= OnFiringFinished;
        }

        public override void Tick(float dt)
        {
            S.Hud.SetTelemetry(S.Craft.Telemetry);
        }

        private void OnFiringProgress(float progress)
        {
            _progress = progress < 0f ? 0f : (progress > 1f ? 1f : progress);
            if (_progress - _lastShownProgress >= 0.01f || _progress >= 1f) UpdatePanel();
        }

        private void OnFiringFinished()
        {
            // P17: wypal 100% -> biskwit, checkpoint S11, odblokowanie malowania
            Fire(GameEvent.FiringFinished);
        }

        private void UpdatePanel()
        {
            _lastShownProgress = _progress;
            int pct = (int)(_progress * 100f + 0.5f);
            int temperature = (int)(20f + 980f * _progress);
            S.Hud.SetPanel(Tr("s10.title"), new[]
            {
                Tr("s10.line.body"),
                string.Format(CultureInfo.InvariantCulture, Tr("s10.line.temp"), temperature),
                string.Format(CultureInfo.InvariantCulture, Tr("s10.line.progress"), pct)
            });
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.HoldConfirm:
                    // A przytrzymane 2 s - start wypalu (raz)
                    if (!_started)
                    {
                        _started = true;
                        S.Craft.StartFiring();
                        S.Hud.ClearPrompt();
                        S.Hud.Caption(Tr("s10.caption.started"), 2f);
                    }
                    break;
                case GameAction.Confirm:
                    if (!_started) S.Hud.Caption(Tr("s10.caption.wait"), 2f);
                    break;
                case GameAction.Menu:
                    Fire(GameEvent.MenuPressed);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s10.help"), 4f);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
                // B: brak akcji (wypal nieodwracalny)
            }
        }
    }
}
