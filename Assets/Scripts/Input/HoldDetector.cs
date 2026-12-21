#nullable enable
using System;
using System.Collections.Generic;

namespace Glinianka.Input
{
    /// <summary>
    /// Modul Input: HoldDetector (Etap III, rysunek 3).
    /// - thresholds: B, A 2 s, Y 2 s; + Update(button, dt); + event OnHold(button).
    /// Wywoluje OnHold(button) raz po przekroczeniu progu przytrzymania (do puszczenia przycisku).
    /// </summary>
    public sealed class HoldDetector
    {
        public const float DefaultThresholdSeconds = 2f;

        private readonly Dictionary<InputButton, float> _thresholds = new Dictionary<InputButton, float>();
        private readonly Dictionary<InputButton, float> _held = new Dictionary<InputButton, float>();
        private readonly HashSet<InputButton> _fired = new HashSet<InputButton>();

        /// <summary>+ event OnHold(button)</summary>
        public event Action<InputButton>? OnHold;

        public IReadOnlyDictionary<InputButton, float> Thresholds => _thresholds;

        public HoldDetector(float aSeconds = DefaultThresholdSeconds, float bSeconds = DefaultThresholdSeconds, float ySeconds = DefaultThresholdSeconds)
        {
            _thresholds[InputButton.A] = aSeconds;
            _thresholds[InputButton.B] = bSeconds;
            _thresholds[InputButton.Y] = ySeconds;
        }

        public float ThresholdSeconds(InputButton button)
        {
            return _thresholds.TryGetValue(button, out var t) ? t : 0f;
        }

        /// <summary>+ Update(button, dt): akumuluje czas przytrzymania przycisku i emituje OnHold po progu.</summary>
        public void Update(InputButton button, float dt)
        {
            if (!_thresholds.TryGetValue(button, out float threshold)) return;
            if (dt < 0f) dt = 0f;
            _held.TryGetValue(button, out float held);
            held += dt;
            _held[button] = held;
            if (held >= threshold && _fired.Add(button))
            {
                OnHold?.Invoke(button);
            }
        }

        /// <summary>Puszczenie przycisku - reset licznika dla tego przycisku.</summary>
        public void Cancel(InputButton button)
        {
            _held.Remove(button);
            _fired.Remove(button);
        }

        /// <summary>Reset wszystkich licznikow (zmiana kontekstu stanu).</summary>
        public void Reset()
        {
            _held.Clear();
            _fired.Clear();
        }

        public float HeldSeconds(InputButton button)
        {
            return _held.TryGetValue(button, out float t) ? t : 0f;
        }

        public bool IsTriggered(InputButton button) => _fired.Contains(button);
    }
}
