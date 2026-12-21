#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S2 · Laczenie urzadzen (Pairing). Panel: gogle, kontrolery Meta Quest Touch i telefon;
    /// kod 4-cyfrowy (wazny 5 min). Kontrolery: LS wybor; A ponow; B kontynuuj bez telefonu (z zapisem);
    /// Y pomoc. Telefon P2: lista urzadzen, kod, "Polacz".
    /// P02: S2 -&gt; S2 (blad parowania lub 20 s bez urzadzenia); P03: S2 -&gt; S3.
    /// </summary>
    public sealed class S2PairingState : AppState
    {
        private float _uiTimer;
        private int _selectedDevice;

        public S2PairingState() : base(StateId.S2) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            _uiTimer = 0f;
            _selectedDevice = 0;
            RefreshTaskBar("phase.S2");
            S.Hud.SetHints(Tr("s2.hint1"), Tr("s2.hint2"));
            S.Link.DevicesConnected += OnDevicesConnected;
            S.Link.PairingFailed += OnPairingFailed;
            S.Link.StartPairing();
            UpdatePanel();
        }

        public override void Exit()
        {
            S.Link.DevicesConnected -= OnDevicesConnected;
            S.Link.PairingFailed -= OnPairingFailed;
        }

        public override void Tick(float dt)
        {
            _uiTimer -= dt;
            if (_uiTimer <= 0f)
            {
                _uiTimer = 0.25f;
                UpdatePanel();
            }
        }

        private void UpdatePanel()
        {
            string ok = Tr("s2.status.ok");
            string searching = Tr("s2.status.searching");
            var lines = new List<string>
            {
                Tr("s2.line.goggles") + ": " + (S.Xr.IsInitialized ? ok : searching),
                Tr("s2.line.controllers") + ": " + (S.Link.ControllersConnected ? ok : searching),
                Tr("s2.line.phone") + ": " + (S.Link.PhoneConnected ? ok : searching)
            };
            if (S.Link.PairingCode.Length > 0 && S.Link.PairingCodeSecondsLeft > 0f)
            {
                int minutes = Math.Max(1, (int)Math.Ceiling(S.Link.PairingCodeSecondsLeft / 60f));
                lines.Add(string.Format(CultureInfo.InvariantCulture, Tr("s2.line.code"), S.Link.PairingCode, minutes));
            }
            else
            {
                lines.Add(Tr("s2.line.expired"));
            }
            S.Hud.SetPanel(Tr("s2.title"), lines);
        }

        private void OnDevicesConnected()
        {
            // P03: synchronizacja ustawien
            S.Session.SetConfig(S.Link.CurrentConfig);
            S.Hud.Caption(Tr("s2.caption.connected"), 1.5f);
            Fire(GameEvent.DevicesConnected);
        }

        private void OnPairingFailed()
        {
            S.Hud.Caption(Tr("s2.caption.failed"), 2f);
            Fire(GameEvent.PairingRetry);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    // A: ponow
                    S.Link.RetryPairing();
                    S.Hud.Caption(Tr("s2.caption.retry"), 1.5f);
                    UpdatePanel();
                    break;
                case GameAction.Back:
                    // B: kontynuuj bez telefonu (z zapisem)
                    if (S.Link.ContinueWithoutPhone())
                    {
                        // Link moze zglosic DevicesConnected sam (zdarzenie) albo tylko zwrocic true.
                        if (Machine.CurrentId == StateId.S2) OnDevicesConnected();
                        return;
                    }
                    S.Hud.Caption(Tr("s2.caption.nosavedconfig"), 2.5f);
                    break;
                case GameAction.Help:
                    S.Hud.Caption(Tr("s2.help"), 4f);
                    break;
                case GameAction.NavigateUp:
                    _selectedDevice = (_selectedDevice + 2) % 3;
                    S.Hud.Caption(Tr("s2.line.phone") + ": " + DeviceLabel(_selectedDevice), 1.5f);
                    break;
                case GameAction.NavigateDown:
                    _selectedDevice = (_selectedDevice + 1) % 3;
                    S.Hud.Caption(Tr("s2.line.phone") + ": " + DeviceLabel(_selectedDevice), 1.5f);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
            }
        }

        private string DeviceLabel(int index)
        {
            switch (index)
            {
                case 0: return Tr("s2.line.goggles");
                case 1: return Tr("s2.line.controllers");
                default: return Tr("s2.line.phone");
            }
        }
    }
}
