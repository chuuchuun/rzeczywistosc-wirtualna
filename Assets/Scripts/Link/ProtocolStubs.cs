#nullable enable
using System;
using Glinianka.Shared;

namespace Glinianka.Link
{
    /// <summary>
    /// Modul Link: PhoneServer (Etap III, rysunek 3) - kanal danych z telefonem.
    /// - socket: WebSocket (tu szkielet), - lastConfig: ToolConfig;
    /// + Send(ProtocolMessage), + event OnConfig(ToolConfig), + Disconnect().
    /// Po rozlaczeniu gogle zachowuja ostatnia konfiguracje.
    /// </summary>
    public sealed class PhoneServer
    {
        private ToolConfig? _lastConfig;

        /// <summary>- lastConfig: ToolConfig</summary>
        public ToolConfig? LastConfig => _lastConfig;

        /// <summary>+ event OnConfig(ToolConfig) - zmiany z telefonu dzialaja natychmiast.</summary>
        public event Action<ToolConfig>? OnConfig;

        /// <summary>Wyslane komunikaty (podgladowo/testy).</summary>
        public event Action<ProtocolMessage>? Sent;

        public event Action? Disconnected;

        /// <summary>+ Send(ProtocolMessage): wysyla komunikat; CONFIG aktualizuje lastConfig.</summary>
        public void Send(ProtocolMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            Sent?.Invoke(message);
            if (message.Type == ProtocolMessageType.CONFIG)
            {
                ToolConfig? cfg = message.TryReadConfig();
                if (cfg != null)
                {
                    _lastConfig = cfg;
                    OnConfig?.Invoke(cfg);
                }
            }
        }

        /// <summary>+ Disconnect(): rozlaczenie telefonu (ostatnia konfiguracja zostaje).</summary>
        public void Disconnect()
        {
            Disconnected?.Invoke();
        }
    }

    /// <summary>Ekrany aplikacji towarzyszacej na telefonie (Etap II, tabela 3): P1-P8.</summary>
    public enum PhoneScreen
    {
        P1 = 1, // Szukam gogli...
        P2 = 2, // lista urzadzen, kod, Polacz
        P3 = 3, // status i ostatnie narzedzia
        P4 = 4, // wzor / narzedzia i rozmiar
        P5 = 5, // przygotowanie i status wypalu
        P6 = 6, // paleta 12 kolorow i 4 narzedzia
        P7 = 7, // wynik i zapis zdjecia
        P8 = 8  // komunikat utraty polaczenia i Ponow
    }

    /// <summary>
    /// Modul Link: CompanionApp (telefon) - szkielet zgodny z diagramem:
    /// - client: PhoneClient, - screens: P1..P8; + Connect(ip, code), + SendConfig(), + ShowScreen(id).
    /// Pelna aplikacja mobilna nalezy do modulu Link (Kiryl) - tutaj model protokolu.
    /// </summary>
    public sealed class CompanionApp
    {
        public PhoneScreen CurrentScreen { get; private set; } = PhoneScreen.P1;
        public bool Connected { get; private set; }
        public ToolConfig Config { get; private set; } = ToolConfig.Default;
        public int Seq { get; private set; }

        public bool Connect(string ip, string code)
        {
            if (string.IsNullOrWhiteSpace(ip) || string.IsNullOrWhiteSpace(code)) return false;
            Connected = true;
            ShowScreen(PhoneScreen.P3);
            return true;
        }

        public void ShowScreen(PhoneScreen screen)
        {
            CurrentScreen = screen;
        }

        /// <summary>+ SendConfig(): komunikat CONFIG z aktualna paleta/narzedziem.</summary>
        public ProtocolMessage SendConfig()
        {
            Seq++;
            return new ProtocolMessage(ProtocolMessageType.CONFIG, Config.ToJson(), Seq);
        }

        public void SetConfig(ToolConfig config)
        {
            Config = config.Clamped();
        }

        public void Disconnect()
        {
            Connected = false;
            ShowScreen(PhoneScreen.P8);
        }
    }
}
