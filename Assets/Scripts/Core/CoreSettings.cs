#nullable enable
using System;

namespace Glinianka.Core
{
    /// <summary>
    /// Progi i czasy z dokumentacji (Etap II/III). Wartosci sa wstrzykiwane, dzieki czemu
    /// testy moga uzywac krotkich czasow, a gra wartosci domyslnych.
    /// </summary>
    public sealed class CoreSettings
    {
        /// <summary>P11: odchylenie srodka poniżej 5 mm przez 2 s.</summary>
        public float CenterDeviationMm { get; set; } = 5f;
        public float CenterStableSeconds { get; set; } = 2f;

        /// <summary>P12: profil &lt;= 8%; grubosc 6-12 mm na &gt;= 90% powierzchni.</summary>
        public float ProfileErrorMaxPercent { get; set; } = 8f;
        public float WallThicknessCoverage { get; set; } = 0.90f;

        /// <summary>P19: pokrycie &gt;= 50% (wzor) lub &gt;= 20 s (swobodny).</summary>
        public float PaintCoverageRequired { get; set; } = 0.5f;
        public float PaintFreeModeSeconds { get; set; } = 20f;

        /// <summary>P17: wypal trwa 60 s.</summary>
        public float FiringSeconds { get; set; } = 60f;

        /// <summary>P16: czas animacji przeniesienia do pieca (A moze pominac).</summary>
        public float TransferDurationSeconds { get; set; } = 2.5f;

        /// <summary>P23: odliczanie 3-2-1 przed wznowieniem.</summary>
        public float ResumeCountdownSeconds { get; set; } = 3f;

        /// <summary>P02: 20 s bez urzadzenia.</summary>
        public float PairingTimeoutSeconds { get; set; } = 20f;

        /// <summary>S2: kod parowania wazny 5 minut.</summary>
        public float PairingCodeLifetimeSeconds { get; set; } = 300f;

        /// <summary>P25: telefon &gt; 5 s, kontrolery &gt; 2 s; P27: kontrolery &gt; 30 s.</summary>
        public float PhoneLostAfterSeconds { get; set; } = 5f;
        public float ControllersLostAfterSeconds { get; set; } = 2f;
        public float PauseAfterControllersLostSeconds { get; set; } = 30f;

        /// <summary>Sesja: liczba zadan (1..4) i czas trzymania przyciskow.</summary>
        public int TaskCount { get; set; } = 4;
        public float HoldSeconds { get; set; } = 2f;

        /// <summary>Docelowa liczba klatek (optymalizacja: stale 60 FPS na goglach).</summary>
        public int TargetFrameRate { get; set; } = 60;

        public static CoreSettings Default => new CoreSettings();

        /// <summary>Ustawienia demonstracyjne (skrocone czasy) - uzywane tylko w testach i podgladzie.</summary>
        public CoreSettings WithShortTimers()
        {
            var c = (CoreSettings)MemberwiseClone();
            c.TransferDurationSeconds = 0.2f;
            c.ResumeCountdownSeconds = 0.1f;
            c.FiringSeconds = 0.2f;
            return c;
        }
    }
}
