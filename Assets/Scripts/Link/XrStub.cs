#nullable enable
using System;
using Glinianka.Shared.Contracts;

namespace Glinianka.Link
{
    /// <summary>
    /// Zastepstwo inicjalizacji XR (S1, P01). W goglach zastepuje je Meta XR SDK / OpenXR;
    /// tutaj symuluje start po zadanym czasie (w edytorze: natychmiast lub po InitDelaySeconds).
    /// </summary>
    public sealed class XrStub : IXrModule
    {
        public float InitDelaySeconds { get; set; } = 1.0f;
        private float _elapsed;

        public bool IsInitialized { get; private set; }
        public bool HasError { get; private set; }
        public string? ErrorMessage { get; private set; }

        public event Action? Initialized;

        public void Begin()
        {
            _elapsed = 0f;
            IsInitialized = false;
            HasError = false;
            ErrorMessage = null;
        }

        /// <summary>Symulacja bledu XR (S1: komunikat o bledzie, B zamyka aplikacje).</summary>
        public void Fail(string message)
        {
            HasError = true;
            ErrorMessage = message;
        }

        public void Tick(float dt)
        {
            if (IsInitialized || HasError || dt <= 0f) return;
            _elapsed += dt;
            if (_elapsed >= InitDelaySeconds)
            {
                IsInitialized = true;
                Initialized?.Invoke();
            }
        }

        public void CompleteImmediately()
        {
            if (IsInitialized || HasError) return;
            IsInitialized = true;
            Initialized?.Invoke();
        }
    }
}
