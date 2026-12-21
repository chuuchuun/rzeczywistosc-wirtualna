#nullable enable
namespace Glinianka.Shared
{
    /// <summary>
    /// Stany aplikacji S1-S15 (Etap II, tabela 1 i 3).
    /// Wartości <see cref="None"/> i <see cref="End"/> to pseudo-stany techniczne:
    /// None - brak stanu, End - koniec aplikacji (przejście P09).
    /// </summary>
    public enum StateId
    {
        None = 0,
        S1 = 1,   // Uruchomienie (Boot)
        S2 = 2,   // Laczenie urzadzen (Pairing)
        S3 = 3,   // Menu glowne (MainMenu)
        S4 = 4,   // Samouczek (Tutorial)
        S5 = 5,   // Briefing zadania (Briefing)
        S6 = 6,   // Formowanie: centrowanie gliny (Centering)
        S7 = 7,   // Formowanie: ksztaltowanie wazonu (Shaping)
        S8 = 8,   // Formowanie: zdobienie (Decorating)
        S9 = 9,   // Przeniesienie do pieca (Transfer)
        S10 = 10, // Wypalanie (Firing)
        S11 = 11, // Malowanie (Painting)
        S12 = 12, // Ocena i wyniki (Results)
        S13 = 13, // Pauza (Pause) - nakladka
        S14 = 14, // Utrata polaczenia (ConnectionLost) - nakladka
        S15 = 15, // Zakonczenie sesji (Quit)

        /// <summary>Pseudo-stan: koniec aplikacji (P09: S15 -&gt; koniec).</summary>
        End = 100
    }

    /// <summary>Reguly klasyfikacji stanow wyprowadzone z Etapu II.</summary>
    public static class StateIdRules
    {
        /// <summary>Stany rozgrywki S6-S11 (checkpoint przy wejsciu, P25, P15).</summary>
        public static bool IsGameplay(StateId id) => id >= StateId.S6 && id <= StateId.S11;

        /// <summary>Nakladki: S13 (pauza) i S14 (utrata polaczenia).</summary>
        public static bool IsOverlay(StateId id) => id == StateId.S13 || id == StateId.S14;

        /// <summary>Stany formowania S6-S8 (P14: powrot do checkpointu).</summary>
        public static bool IsForming(StateId id) => id >= StateId.S6 && id <= StateId.S8;

        /// <summary>Stany, z ktorych mozna otworzyc pauze S13 (P15: S5-S11).</summary>
        public static bool CanPause(StateId id) => id >= StateId.S5 && id <= StateId.S11;
    }
}
