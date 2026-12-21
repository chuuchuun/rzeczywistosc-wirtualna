#nullable enable
using System;

namespace Glinianka.Shared.Contracts
{
    /// <summary>
    /// Zrodlo akcji (modul Input, klasa InputRouter: +SetContext(stateId), +event OnAction).
    /// Core zna modul Input tylko przez ten interfejs (Etap III, rozdz. 2).
    /// </summary>
    public interface IInputSource
    {
        event Action<GameAction>? OnAction;
        void SetContext(StateId stateId);
    }

    /// <summary>Inicjalizacja XR (S1, przejscie P01). Realizacja: Meta XR SDK / OpenXR; w repo stub.</summary>
    public interface IXrModule
    {
        event Action? Initialized;
        bool IsInitialized { get; }
        bool HasError { get; }
        string? ErrorMessage { get; }
    }

    /// <summary>
    /// Modul Link (Kiryl): parowanie, telefon, monitor polaczenia.
    /// Zdarzenia: DevicesConnected (P03), PairingFailed (P02), ConnectionLost (P25),
    /// ConnectionRestored (P26), ControllersLostTimeout (P27).
    /// </summary>
    public interface ILinkModule
    {
        event Action? DevicesConnected;
        event Action? PairingFailed;
        event Action? ConnectionLost;
        event Action? ConnectionRestored;
        event Action? ControllersLostTimeout;

        ToolConfig CurrentConfig { get; }
        bool HasSavedConfig { get; }
        bool ControllersConnected { get; }
        bool PhoneConnected { get; }
        string PairingCode { get; }
        float PairingCodeSecondsLeft { get; }

        void StartPairing();
        void RetryPairing();
        bool ContinueWithoutPhone();
    }

    /// <summary>
    /// Modul Craft (Pavel): glina, wypal, malowanie, ocena. Core korzysta tylko z tych czlonow,
    /// ktore wynikaja z automatu stanow (zdarzenia i warunki przejsc P11-P19).
    /// </summary>
    public interface ICraftModule
    {
        event Action? ClayCentered;                          // warunek P11 (odchylenie < 5 mm przez 2 s)
        event Action? FiringFinished;                        // P17 (wypal 100%)
        event Action? WallCollapsed;                         // zawalenie cienkiej scianki (ostrzezenie)
        event Action<float>? FiringProgressChanged;          // 0..1
        event Action<float>? PaintCoverageChanged;           // 0..1
        event Action<bool>? ShapeAcceptabilityChanged;       // warunek P12
        event Action<bool>? DecorationsSatisfiedChanged;     // warunek P13
        event Action<bool>? PaintingSatisfiedChanged;        // warunek P19

        bool ShapeAcceptable { get; }
        bool DecorationsSatisfied { get; }
        bool PaintingSatisfied { get; }
        TelemetryData Telemetry { get; }

        void BeginPhase(StateId phase);
        void ResetClay();
        void Undo();
        void StartFiring();
        ScoreResult Evaluate(TaskPattern pattern);
        byte[]? CaptureThumbnail();
    }

    /// <summary>Teksty interfejsu (PL; opcjonalnie EN). Implementacja: LocalizationService (modul Link).</summary>
    public interface ILocalization
    {
        string Get(string key);
    }

    /// <summary>
    /// Samouczek S4 w szesciu krokach (Etap III: TutorialController - steps: 6, index, Next/Repeat/Skip).
    /// Implementacja: modul Link.
    /// </summary>
    public interface ITutorialController
    {
        int TotalSteps { get; }
        int StepIndex { get; }
        bool IsFinished { get; }
        void Restart();
        void Next();
        void Repeat();
        void Skip();
    }
}
