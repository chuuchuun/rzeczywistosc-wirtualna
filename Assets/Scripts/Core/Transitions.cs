#nullable enable
using System;
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>
    /// Zdarzenie (warunek / akcja) wywolujace przejscie z tabeli 1 Etapu II.
    /// Nazwa zdarzenia odpowiada kolumnie "Warunek / zdarzenie" w transitions.json.
    /// </summary>
    public enum GameEvent
    {
        None = 0,
        XrInitCompleted,        // P01  Inicjalizacja XR zakonczona
        PairingRetry,           // P02  Blad parowania lub 20 s bez urzadzenia
        DevicesConnected,       // P03  Kontrolery i telefon polaczone (lub zapisana konfiguracja)
        TutorialSelected,       // P04  A: Samouczek
        TutorialCompleted,      // P05  Ostatni krok lub przytrzymanie B
        NewSessionSelected,     // P06 / P20  A: Nowa sesja
        ContinueSelected,       // P07  A: Kontynuuj; istnieje zapis
        QuitSelected,           // P08 / P22  A: Zakoncz
        Confirmed,              // P09  A: Tak
        StartSelected,          // P10  A: Start
        Centered,               // P11  Odchylenie srodka < 5 mm przez 2 s + A
        ShapeAccepted,          // P12  Profil <= 8%; grubosc 6-12 mm na >= 90% + A
        DecorationAccepted,     // P13  Wymagane zdobienia + A
        RestoreCheckpoint,      // P14  Przytrzymanie B + potwierdzenie
        MenuPressed,            // P15 / P18  Menu
        TransferFinished,       // P16  Koniec animacji lub A
        FiringFinished,         // P17  Wypal 100%
        PaintingAccepted,       // P19  Pokrycie >= 50% (wzor) lub >= 20 s + A
        MainMenuSelected,       // P21  A: Menu glowne
        ResumeSelected,         // P23  A: Wznow
        SaveAndExit,            // P24  A: Zapisz i wyjdz
        ConnectionLost,         // P25  Utrata telefonu > 5 s lub kontrolerow > 2 s
        ConnectionRestored,     // P26  Polaczenie wrocilo lub A: Kontynuuj offline
        ControllersLostTimeout, // P27  Brak kontrolerow > 30 s
        QuitDeclined,           // P28  B: Nie

        /// <summary>Powrot z briefingu do menu (B: Wroc w S5; nie ma numeru w tabeli 1).</summary>
        BackToMenu
    }

    /// <summary>Rodzaj celu przejscia.</summary>
    public enum TargetKind
    {
        State,              // konkretny stan (S1..S15)
        Self,               // S2 -> S2 (P02)
        Previous,           // poprzedni stan: ReturnTo nakladki (P23, P26) lub stan sprzed S15 (P28)
        PreviousCheckpoint, // checkpoint wejsciowy poprzedniego stanu formowania (P14: S7->S6, S8->S7, S6->S6)
        Checkpoint,         // ostatni zapisany checkpoint (P07: S3 -> S6..S11)
        End                 // koniec aplikacji (P09)
    }

    /// <summary>Cel przejscia: rodzaj + konkretny stan (dla TargetKind.State).</summary>
    public sealed class TransitionTarget
    {
        public TargetKind Kind { get; }
        public StateId State { get; }

        private TransitionTarget(TargetKind kind, StateId state)
        {
            Kind = kind;
            State = state;
        }

        public static TransitionTarget To(StateId state) => new TransitionTarget(TargetKind.State, state);
        public static TransitionTarget Self => new TransitionTarget(TargetKind.Self, StateId.None);
        public static TransitionTarget Previous => new TransitionTarget(TargetKind.Previous, StateId.None);
        public static TransitionTarget PreviousCheckpoint => new TransitionTarget(TargetKind.PreviousCheckpoint, StateId.None);
        public static TransitionTarget Checkpoint => new TransitionTarget(TargetKind.Checkpoint, StateId.None);
        public static TransitionTarget End => new TransitionTarget(TargetKind.End, StateId.None);

        public override string ToString()
        {
            switch (Kind)
            {
                case TargetKind.State: return State.ToString();
                case TargetKind.Self: return "self";
                case TargetKind.Previous: return "previous";
                case TargetKind.PreviousCheckpoint: return "previousCheckpoint";
                case TargetKind.Checkpoint: return "checkpoint";
                default: return "end";
            }
        }
    }

    /// <summary>Regula przejscia z tabeli 1 Etapu II (P01-P28).</summary>
    public sealed class Transition
    {
        public string Id { get; }
        public StateId[] From { get; }
        public GameEvent Event { get; }
        public TransitionTarget Target { get; }
        public string Effect { get; }

        public Transition(string id, StateId[] from, GameEvent @event, TransitionTarget target, string effect = "")
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Transition id is required", nameof(id));
            if (from == null || from.Length == 0) throw new ArgumentException("Transition needs at least one source state", nameof(from));
            Id = id;
            From = from;
            Event = @event;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Effect = effect ?? "";
        }

        public bool Matches(StateId from, GameEvent ev) => Event == ev && Array.IndexOf(From, from) >= 0;

        public override string ToString() => Id + " [" + string.Join(",", From) + "] --" + Event + "--> " + Target;
    }

    /// <summary>Kontekst rozwiazania celu przejscia (wartosci dynamiczne).</summary>
    public sealed class TransitionContext
    {
        public StateId? ReturnTo { get; set; }
        public StateId? Checkpoint { get; set; }
        public StateId? PreviousCheckpoint { get; set; }

        public static TransitionContext Empty => new TransitionContext();
    }
}
