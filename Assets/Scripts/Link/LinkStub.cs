#nullable enable
using System;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Link
{
    /// <summary>
    /// Zastepstwo modulu Link (Kiryl) na czas integracji Core: spina PairingService, PhoneServer
    /// i ConnectionMonitor w interfejs ILinkModule. W wersji docelowej zastepuje go prawdziwy
    /// modul Link (mDNS, WebSocket, OVRInput) - interfejs pozostaje ten sam.
    /// </summary>
    public sealed class LinkStub : ILinkModule
    {
        private readonly PairingService _pairing;
        private readonly PhoneServer _phone;
        private readonly ConnectionMonitor _monitor;
        private readonly ToolConfig? _savedConfig;

        private bool _devicesRaised;
        private bool _failedRaised;
        private bool _pairingActive;
        private float _pairingTime;
        private float _pingTimer;
        private int _seq;

        // Parametry symulacji telefonu (P2) w podgladzie/edytorze.
        public bool AutoConnectPhone { get; set; } = true;
        public float ControllersConnectDelay { get; set; } = 0.6f;
        public float PhoneConnectDelay { get; set; } = 4.0f;
        public float PairingTimeout { get; set; } = 20f;

        /// <summary>Testy: wylacza automatyczne pings - sygnaly podaje sie recznie.</summary>
        public bool SuppressSignals { get; set; }

        public PairingService Pairing => _pairing;
        public PhoneServer Phone => _phone;
        public ConnectionMonitor Monitor => _monitor;

        public event Action? DevicesConnected;
        public event Action? PairingFailed;
        public event Action? ConnectionLost;
        public event Action? ConnectionRestored;
        public event Action? ControllersLostTimeout;

        public ToolConfig CurrentConfig { get; private set; } = ToolConfig.Default;
        public bool HasSavedConfig => _savedConfig != null;
        public bool ControllersConnected { get; private set; }
        public bool PhoneConnected { get; private set; }
        public string PairingCode => _pairing.Code;
        public float PairingCodeSecondsLeft => _pairing.SecondsLeft;

        public LinkStub(ToolConfig? savedConfig = null, int randomSeed = 0, float codeLifetimeSeconds = PairingService.DefaultLifetimeSeconds)
        {
            _savedConfig = savedConfig?.Clone();
            _pairing = new PairingService(randomSeed, codeLifetimeSeconds);
            _phone = new PhoneServer();
            _monitor = new ConnectionMonitor();
            if (_savedConfig != null) CurrentConfig = _savedConfig.Clone();
            _phone.OnConfig += OnConfigFromPhone;
            _monitor.ConnectionLost += () => ConnectionLost?.Invoke();
            _monitor.ConnectionRestored += () => ConnectionRestored?.Invoke();
            _monitor.ControllersLostTimeout += () => ControllersLostTimeout?.Invoke();
        }

        private void OnConfigFromPhone(ToolConfig config)
        {
            CurrentConfig = config.Clamped();
        }

        public void StartPairing()
        {
            _pairing.StartAdvertising();
            if (_devicesRaised) return;
            _pairingActive = true;
            _pairingTime = 0f;
            _failedRaised = false;
            ControllersConnected = false;
            PhoneConnected = false;
        }

        public void RetryPairing()
        {
            _pairing.StartAdvertising();
            _pairingTime = 0f;
            _failedRaised = false;
            _devicesRaised = false;
            _pairingActive = true;
            ControllersConnected = false;
            PhoneConnected = false;
        }

        public bool ContinueWithoutPhone()
        {
            if (_savedConfig == null) return false;
            CurrentConfig = _savedConfig.Clone();
            PhoneConnected = false;
            RaiseDevices();
            return true;
        }

        /// <summary>Symulacja podlaczenia telefonu z aplikacja P2 (demonstracja / testy).</summary>
        public void SimulatePhoneConfig(ToolConfig config)
        {
            _seq++;
            _phone.Send(new ProtocolMessage(ProtocolMessageType.CONFIG, config.ToJson(), _seq));
        }

        /// <summary>Symulacja utraty telefonu (F9 w podgladzie): po 5 s przejscie P25 -&gt; S14.</summary>
        public void SimulateConnectionDrop()
        {
            PhoneConnected = false;
        }

        /// <summary>Symulacja powrotu telefonu: P26 -&gt; wznowienie.</summary>
        public void SimulateConnectionRestore()
        {
            PhoneConnected = true;
            _monitor.NotifyPhonePing();
            _monitor.NotifyControllerSignal();
        }

        private void RaiseDevices()
        {
            if (_devicesRaised) return;
            _devicesRaised = true;
            _pairingActive = false;
            DevicesConnected?.Invoke();
        }

        /// <summary>Krok symulacji: parowanie (P02/P03) oraz monitor polaczenia w grze (P25-P27).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _pairing.Tick(dt);

            if (!_devicesRaised)
            {
                // Parowanie (P2) trwa dopiero po StartPairing wywolanym przy wejsciu w S2 -
                // ticki w S1 nie moga "podlaczyc" urzadzen przed subskrypcja S2.
                if (!_pairingActive) return;
                _pairingTime += dt;
                if (!ControllersConnected && _pairingTime >= ControllersConnectDelay) ControllersConnected = true;
                if (AutoConnectPhone && !PhoneConnected && _pairingTime >= PhoneConnectDelay)
                {
                    PhoneConnected = true;
                    SimulatePhoneConfig(ToolConfig.Default);
                }
                if (ControllersConnected && PhoneConnected)
                {
                    RaiseDevices();
                }
                else if (_pairingTime >= PairingTimeout && !_failedRaised)
                {
                    _failedRaised = true;
                    PairingFailed?.Invoke();
                }
                return;
            }

            if (SuppressSignals) return;

            // W grze: kontrolery nadaja sygnal co klatke, telefon wysyla PING co 1 s (o ile polaczony).
            _monitor.NotifyControllerSignal();
            _pingTimer += dt;
            if (_pingTimer >= 1f)
            {
                _pingTimer = 0f;
                if (PhoneConnected) _monitor.NotifyPhonePing();
            }
            _monitor.Tick(dt);
        }
    }
}
