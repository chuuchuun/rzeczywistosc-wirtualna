#nullable enable
using System;

namespace Glinianka.Link
{
    /// <summary>
    /// Modul Link: ConnectionMonitor (Etap III, rysunek 3).
    /// - phoneLostAfter = 5 s, - controllersLostAfter = 2 s, - pauseAfter = 30 s, - retries = 10, co 3 s.
    /// + Tick(dt), + event ConnectionLost, + event Restored (+ ControllersLostTimeout -&gt; P27).
    /// Obserwuje czas od ostatniego sygnalu (PING telefonu, sledzenie kontrolerow).
    /// </summary>
    public sealed class ConnectionMonitor
    {
        public float PhoneLostAfter { get; set; } = 5f;
        public float ControllersLostAfter { get; set; } = 2f;
        public float PauseAfter { get; set; } = 30f;
        public int Retries { get; set; } = 10;
        public float RetryInterval { get; set; } = 3f;

        private float _phoneAge;
        private float _controllerAge;
        private bool _lost;
        private bool _timeoutRaised;
        private float _retryTimer;
        private int _retryCount;

        public bool IsLost => _lost;
        public int RetryCount => _retryCount;
        public bool PhoneAvailable => _phoneAge <= PhoneLostAfter;
        public bool ControllersAvailable => _controllerAge <= ControllersLostAfter;
        public float PhoneSilenceSeconds => _phoneAge;
        public float ControllerSilenceSeconds => _controllerAge;

        /// <summary>P25: utrata telefonu powyzej 5 s lub kontrolerow powyzej 2 s.</summary>
        public event Action? ConnectionLost;

        /// <summary>P26: polaczenie wrocilo.</summary>
        public event Action? ConnectionRestored;

        /// <summary>P27: brak kontrolerow powyzej 30 s.</summary>
        public event Action? ControllersLostTimeout;

        public void NotifyPhonePing() => _phoneAge = 0f;

        public void NotifyControllerSignal() => _controllerAge = 0f;

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _phoneAge += dt;
            _controllerAge += dt;

            bool available = PhoneAvailable && ControllersAvailable;
            if (!_lost)
            {
                if (!available)
                {
                    _lost = true;
                    _timeoutRaised = false;
                    _retryCount = 0;
                    _retryTimer = 0f;
                    ConnectionLost?.Invoke();
                }
                return;
            }

            if (available)
            {
                _lost = false;
                ConnectionRestored?.Invoke();
                return;
            }

            // auto-reconnect: 10 prob co 3 s (P25/P8)
            _retryTimer -= dt;
            while (_retryTimer <= 0f && _retryCount < Retries)
            {
                _retryCount++;
                _retryTimer += RetryInterval;
            }

            if (_controllerAge > PauseAfter && !_timeoutRaised)
            {
                _timeoutRaised = true;
                ControllersLostTimeout?.Invoke();
            }
        }

        public void Reset()
        {
            _phoneAge = 0f;
            _controllerAge = 0f;
            _lost = false;
            _timeoutRaised = false;
            _retryTimer = 0f;
            _retryCount = 0;
        }
    }
}
