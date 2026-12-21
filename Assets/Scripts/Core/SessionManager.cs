#nullable enable
using System;
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>
    /// Modul Core: SessionManager (Etap III, rysunek 2).
    /// - session: SessionData, - taskIndex: int (1..4), - timer: float.
    /// + NewSession(), + AdvanceTask(), + Pause(), + Resume() (+ start/stop timera, restore z checkpointu).
    /// Sesja jednoosobowa; reset z zachowaniem konfiguracji (P20).
    /// </summary>
    public sealed class SessionManager
    {
        private readonly CoreSettings _settings;
        private float _timer;

        public SessionData Session { get; private set; }
        public int TaskIndex => Session.TaskIndex;
        public int TaskCount => _settings.TaskCount;
        public float Timer => _timer;
        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }

        public SessionManager(CoreSettings? settings = null)
        {
            _settings = settings ?? CoreSettings.Default;
            Session = new SessionData { TaskIndex = 1, StateId = StateId.S5, Elapsed = 0f, Config = ToolConfig.Default };
        }

        /// <summary>P06: nowa sesja - zadanie 1/4, timer 0, konfiguracja biezaca.</summary>
        public void NewSession(ToolConfig? config = null)
        {
            Session = new SessionData
            {
                TaskIndex = 1,
                StateId = StateId.S5,
                Elapsed = 0f,
                Config = (config ?? Session.Config ?? ToolConfig.Default).Clone()
            };
            _timer = 0f;
            IsRunning = false;
            IsPaused = false;
        }

        /// <summary>P07: odtworzenie sesji z checkpointu (czas, zadanie, konfiguracja).</summary>
        public void RestoreFromCheckpoint(StateId stateId, float elapsed, int taskIndex, ToolConfig? config)
        {
            Session = new SessionData
            {
                TaskIndex = ClampTask(taskIndex),
                StateId = stateId,
                Elapsed = Math.Max(0f, elapsed),
                Config = (config ?? ToolConfig.Default).Clone()
            };
            _timer = Session.Elapsed;
            IsRunning = true;
            IsPaused = false;
        }

        /// <summary>Nastepne zadanie 1..4 (po 4 wraca do 1).</summary>
        public void AdvanceTask()
        {
            int count = Math.Max(1, _settings.TaskCount);
            Session.TaskIndex = (Session.TaskIndex % count) + 1;
        }

        /// <summary>P10: start timera sesji przy wejsciu w formowanie (S6).</summary>
        public void StartTimer()
        {
            IsRunning = true;
            IsPaused = false;
        }

        /// <summary>Pauza (nakladka S13/S14): timer zatrzymany.</summary>
        public void Pause()
        {
            if (IsRunning) IsPaused = true;
        }

        /// <summary>Wznowienie po odliczaniu 3-2-1 (P23) lub powrocie polaczenia (P26).</summary>
        public void Resume()
        {
            IsPaused = false;
        }

        /// <summary>Zatrzymanie timera (powrot do menu, wyniki, koniec sesji).</summary>
        public void Stop()
        {
            IsRunning = false;
            IsPaused = false;
        }

        /// <summary>P20: reset sesji z zachowaniem konfiguracji i numeru zadania (czas, snapshoty zerowane).</summary>
        public void ResetKeepingConfig()
        {
            Session.StateId = StateId.S5;
            Session.Elapsed = 0f;
            Session.ClaySnapshot = null;
            Session.PaintSnapshot = null;
            _timer = 0f;
            IsRunning = false;
            IsPaused = false;
        }

        public void SetConfig(ToolConfig? config)
        {
            if (config != null) Session.Config = config.Clamped();
        }

        public void SetState(StateId stateId) => Session.StateId = stateId;

        /// <summary>Aktualizacja timera (wywolywana z AppStateMachine.Update, gdy nie ma pauzy).</summary>
        public void Tick(float dt)
        {
            if (!IsRunning || IsPaused || dt <= 0f) return;
            _timer += dt;
            Session.Elapsed = _timer;
        }

        private int ClampTask(int taskIndex)
        {
            int count = Math.Max(1, _settings.TaskCount);
            if (taskIndex < 1) return 1;
            if (taskIndex > count) return count;
            return taskIndex;
        }
    }
}
