#nullable enable
using System;
using System.Globalization;

namespace Glinianka.Link
{
    /// <summary>
    /// Modul Link (szkielet pod Kiryla): PairingService (Etap III, rysunek 3).
    /// - code: string (4 cyfry, wazny 5 min), - mdns: MdnsAdvertiser (tu: StartAdvertising).
    /// + StartAdvertising(), + NewCode(), + Validate(code): bool.
    /// </summary>
    public sealed class PairingService
    {
        public const float DefaultLifetimeSeconds = 300f; // 5 minut

        private readonly Random _random;
        private readonly float _lifetime;
        private string _code = "";
        private float _codeAge;

        public string Code => _code;
        public bool IsCodeValid => _code.Length == 4 && _codeAge < _lifetime;
        public float SecondsLeft => IsCodeValid ? Math.Max(0f, _lifetime - _codeAge) : 0f;

        public PairingService(int randomSeed = 0, float lifetimeSeconds = DefaultLifetimeSeconds)
        {
            _random = randomSeed != 0 ? new Random(randomSeed) : new Random();
            _lifetime = lifetimeSeconds;
        }

        /// <summary>+ StartAdvertising(): ogloszenie przez mDNS; generuje kod, jesli brak waznego.</summary>
        public void StartAdvertising()
        {
            if (!IsCodeValid) NewCode();
        }

        /// <summary>+ NewCode(): nowy 4-cyfrowy kod wazny 5 minut.</summary>
        public string NewCode()
        {
            _code = _random.Next(0, 10000).ToString("D4", CultureInfo.InvariantCulture);
            _codeAge = 0f;
            return _code;
        }

        /// <summary>+ Validate(code): weryfikacja kodu z telefonu (P2: "Polacz").</summary>
        public bool Validate(string? input)
        {
            if (!IsCodeValid || string.IsNullOrEmpty(input)) return false;
            return string.Equals(input, _code, StringComparison.Ordinal);
        }

        /// <summary>Upływ czasu: po 5 minutach kod wygasa (nowy powstaje przy kolejnym StartAdvertising/NewCode).</summary>
        public void Tick(float dt)
        {
            if (_code.Length == 0 || dt <= 0f) return;
            _codeAge += dt;
        }
    }
}
