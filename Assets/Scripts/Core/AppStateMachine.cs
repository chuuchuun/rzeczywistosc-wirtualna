#nullable enable
using System;
using System.Collections.Generic;
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>
    /// Modul Core: AppStateMachine (Etap III, rysunek 2).
    /// - current: AppState, - overlay: AppState, - table: TransitionTable.
    /// + Fire(event), + Update(), + PushOverlay(state), + PopOverlay().
    /// Automat integruje moduly Input/Link/Craft przez interfejsy i zdarzenia (rozdz. 2 Etapu III).
    /// </summary>
    public sealed class AppStateMachine
    {
        private readonly TransitionTable _table;
        private readonly CoreServices _services;
        private readonly Dictionary<StateId, AppState> _states = new Dictionary<StateId, AppState>();
        private AppState _current;
        private OverlayState? _overlay;
        private HudSnapshot? _hudBeforeOverlay;
        private StateId _quitReturnTo = StateId.None;
        private float _resumeCountdown;
        private int _resumeCaptionShown;

        public AppState Current => _current;
        public AppState? Overlay => _overlay;
        public StateId CurrentId => _current.Id;
        public StateId? OverlayId => _overlay?.Id;
        public bool HasOverlay => _overlay != null;
        public bool IsStarted { get; private set; }

        /// <summary>Stan sprzed S15 (S3 albo S12) - cel P28 "B: Nie".</summary>
        public StateId QuitReturnTo => _quitReturnTo;

        /// <summary>Stan, z ktorego przyszlismy do biezacego (aktualizowany przy kazdym przejsciu).</summary>
        public StateId PreviousStateId { get; private set; } = StateId.None;

        /// <summary>true, gdy trwa pauza (nakladka) lub odliczanie 3-2-1 po P23.</summary>
        public bool IsPaused => _overlay != null || _resumeCountdown > 0f;

        /// <summary>true w trakcie odliczania 3-2-1 przed wznowieniem (P23).</summary>
        public bool IsResumeCountingDown => _resumeCountdown > 0f;
        public float ResumeCountdown => _resumeCountdown;
        public int TransitionCount { get; private set; }
        public TransitionTable Table => _table;

        /// <summary>Zmiana aktywnego stanu (z, do) - takze zalozenie/zdjecie nakladki.</summary>
        public event Action<StateId, StateId>? StateChanged;

        /// <summary>Wykonane przejscie: zdarzenie i identyfikator reguly (P01..P28 / UI-01).</summary>
        public event Action<GameEvent, string>? TransitionFired;

        /// <summary>P09: aplikacja ma zostac zamknieta (A: Tak w S15).</summary>
        public event Action? ExitRequested;

        /// <summary>Przytrzymanie Y (2 s) w scenach rozgrywki - recentrowanie widoku.</summary>
        public event Action? RecenterRequested;

        public AppStateMachine(TransitionTable table, CoreServices services, IEnumerable<AppState> states)
        {
            _table = table ?? throw new ArgumentNullException(nameof(table));
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _services.Machine = this;
            if (states == null) throw new ArgumentNullException(nameof(states));
            foreach (var state in states)
            {
                if (state == null) throw new ArgumentNullException(nameof(states));
                if (_states.ContainsKey(state.Id)) throw new ArgumentException("Duplicate state " + state.Id);
                state.Attach(services);
                _states.Add(state.Id, state);
            }
            for (int i = 1; i <= 15; i++)
            {
                var id = (StateId)i;
                if (!_states.ContainsKey(id)) throw new ArgumentException("Missing state " + id);
            }
            _current = _states[StateId.S1];

            // Moduly Input/Link/Craft nie znaja Core - informuja go zdarzeniami (Etap III, rozdz. 2).
            // Zdarzenia Link dotyczace polaczenia tlumaczymy na przejscia P25/P26/P27.
            _services.Link.ConnectionLost += OnLinkConnectionLost;
            _services.Link.ConnectionRestored += OnLinkConnectionRestored;
            _services.Link.ControllersLostTimeout += OnLinkControllersLostTimeout;
        }

        private void OnLinkConnectionLost() => Fire(GameEvent.ConnectionLost);
        private void OnLinkConnectionRestored() => Fire(GameEvent.ConnectionRestored);
        private void OnLinkControllersLostTimeout() => Fire(GameEvent.ControllersLostTimeout);

        public AppState GetState(StateId id) => _states[id];

        /// <summary>Start automatu w stanie poczatkowym S1 (Uruchomienie).</summary>
        public void Start() => Start(StateId.S1);

        public void Start(StateId initial)
        {
            if (IsStarted) throw new InvalidOperationException("State machine already started");
            IsStarted = true;
            _current = _states[initial];
            _services.Input?.SetContext(_current.Id);
            _current.Enter();
            StateChanged?.Invoke(StateId.None, initial);
        }

        /// <summary>
        /// Przetwarza zdarzenie (warunek lub akcje) wedlug tabeli przejsc.
        /// Zwraca true, jesli regula zostala znaleziona i wykonana.
        /// </summary>
        public bool Fire(GameEvent ev)
        {
            if (!IsStarted || ev == GameEvent.None) return false;
            var active = _overlay ?? _current;
            var rule = _table.Find(active.Id, ev);
            if (rule == null) return false;

            var ctx = BuildContext(active);
            StateId to;
            try
            {
                to = _table.Resolve(active.Id, ev, ctx);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            TransitionCount++;
            TransitionFired?.Invoke(ev, rule.Id);

            // P09: koniec aplikacji
            if (to == StateId.End)
            {
                _services.Session.Stop();
                ExitRequested?.Invoke();
                return true;
            }

            bool targetIsOverlay = StateIdRules.IsOverlay(to);

            if (_overlay != null)
            {
                // --- zdarzenie z nakladki (S13 / S14) ---
                if (targetIsOverlay)
                {
                    // P27: S14 -> S13 (brak kontrolerow > 30 s): zapis checkpointu i pauza
                    SwapOverlay(to);
                    return true;
                }
                if (rule.Target.Kind == TargetKind.Previous)
                {
                    // P23 (A: Wznow): zdjecie nakladki + odliczanie 3-2-1; P26: powrot polaczenia
                    PopOverlayInternal(resumeSession: ev != GameEvent.ResumeSelected);
                    if (ev == GameEvent.ResumeSelected) BeginResumeCountdown();
                    return true;
                }
                // P24: S13 -> S3 (Zapisz i wyjdz)
                SaveUnderlyingCheckpoint();
                var ov = _overlay;
                _overlay = null;
                _hudBeforeOverlay = null;
                ov.Exit();
                TransitionTo(to);
                return true;
            }

            // --- zdarzenie ze stanu gry / menu ---
            if (targetIsOverlay)
            {
                // P15, P18, P25: zalozenie nakladki (S13 albo S14) nad biezacym stanem
                PushOverlay((OverlayState)_states[to], _current.Id);
                return true;
            }

            // P02 (S2 -> S2) i P14 (S6 -> S6) przechodza przez te sama sciezke (Exit + Enter).
            TransitionTo(to);
            return true;
        }

        /// <summary>Krok automatu: timer sesji, Tick aktywnego stanu, znikanie napisow.</summary>
        public void Update(float dt)
        {
            if (!IsStarted) return;
            if (dt < 0f) dt = 0f;

            if (_resumeCountdown > 0f)
            {
                // P23: scena zamrozona, timer stoi; odliczanie 3-2-1
                _resumeCountdown -= dt;
                _services.Hud.Tick(dt);
                if (_resumeCountdown <= 0f)
                {
                    _resumeCountdown = 0f;
                    _services.Session.Resume();
                    _services.Hud.Caption(_services.Loc.Get("hud.resumed"), 1.5f);
                }
                else
                {
                    UpdateResumeCaption();
                }
                return;
            }

            if (_overlay != null)
            {
                _services.Hud.Tick(dt);
                _overlay.Tick(dt);
                return;
            }

            _services.Session.Tick(dt);
            _services.Hud.SetElapsed(_services.Session.Timer);
            _services.Hud.Tick(dt);
            _current.Tick(dt);
        }

        /// <summary>
        /// Przekazuje akcje z modulu Input do aktywnego stanu (nakladka ma priorytet).
        /// </summary>
        public void HandleAction(GameAction action)
        {
            if (!IsStarted || action == GameAction.None) return;
            if (_resumeCountdown > 0f) return;
            if (_overlay != null)
            {
                _overlay.OnAction(action);
                return;
            }
            _current.OnAction(action);
        }

        /// <summary>+ PushOverlay(state): zalozenie nakladki nad biezacym stanem (pauza timera).</summary>
        public void PushOverlay(OverlayState overlay, StateId returnTo)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            if (_overlay != null) throw new InvalidOperationException("An overlay is already active");
            overlay.ReturnTo = returnTo;
            _overlay = overlay;
            _services.Session.Pause();
            _hudBeforeOverlay = _services.Hud.CaptureSnapshot();
            _services.Hud.Clear();
            _services.Input?.SetContext(overlay.Id);
            overlay.Enter();
            StateChanged?.Invoke(_current.Id, overlay.Id);
        }

        /// <summary>+ PopOverlay(): zdjecie nakladki i powrot do stanu ReturnTo (wznowienie timera).</summary>
        public void PopOverlay()
        {
            if (_overlay == null) return;
            PopOverlayInternal(resumeSession: true);
        }

        /// <summary>Zadanie recentrowania widoku (przytrzymanie Y 2 s w scenach rozgrywki).</summary>
        public void RequestRecenter()
        {
            RecenterRequested?.Invoke();
            _services.Hud.Caption(_services.Loc.Get("hud.recentered"), 1.5f);
        }

        /// <summary>Zamkniecie aplikacji na zadanie (S1: B zamyka tylko przy bledzie XR).</summary>
        public void RequestExit()
        {
            if (!IsStarted) return;
            _services.Session.Stop();
            ExitRequested?.Invoke();
        }

        /// <summary>
        /// "Menu: zapisz i wyjdz" z nakladki S14 (tabela 3): zapis checkpointu i powrot do menu glownego.
        /// Regula P24 opisuje ten sam skutek dla S13.
        /// </summary>
        public void SaveAndExitToMenu()
        {
            if (_overlay == null) return;
            SaveUnderlyingCheckpoint();
            var ov = _overlay;
            _overlay = null;
            _hudBeforeOverlay = null;
            ov.Exit();
            TransitionTo(StateId.S3);
        }

        // --- wewnetrzne ---

        private void TransitionTo(StateId to)
        {
            var prev = _current;
            prev.Exit();
            PreviousStateId = prev.Id;
            _services.Hud.Clear();
            _services.Session.SetState(to);

            if (StateIdRules.IsGameplay(to))
            {
                // Checkpoint automatyczny przy wejsciu do kazdego stanu rozgrywki (Etap II, 2.2)
                _services.Save.SaveCheckpoint(to, _services.Session.Session);
            }
            if (to == StateId.S3)
            {
                _services.Session.Stop();
            }
            if (to == StateId.S15)
            {
                _quitReturnTo = prev.Id;
            }

            _current = _states[to];
            _services.Input?.SetContext(to);
            _current.Enter();
            StateChanged?.Invoke(prev.Id, to);
        }

        private void SwapOverlay(StateId to)
        {
            var old = _overlay!;
            SaveUnderlyingCheckpoint(); // P27: zapis checkpointu i pauza
            var returnTo = old.ReturnTo;
            old.Exit();
            var next = (OverlayState)_states[to];
            next.ReturnTo = returnTo;
            _overlay = next;
            _services.Hud.Clear();
            _services.Input?.SetContext(to);
            next.Enter();
            StateChanged?.Invoke(old.Id, to);
        }

        private void PopOverlayInternal(bool resumeSession)
        {
            var ov = _overlay!;
            _overlay = null;
            ov.Exit();
            _services.Hud.Clear();
            // P23/P26: przywrocenie promptu, podpowiedzi, telemetrii i panelu stanu sprzed nakladki.
            if (_hudBeforeOverlay != null)
            {
                _services.Hud.RestoreSnapshot(_hudBeforeOverlay);
                _hudBeforeOverlay = null;
            }
            _services.Input?.SetContext(_current.Id);
            if (resumeSession) _services.Session.Resume();
            StateChanged?.Invoke(ov.Id, _current.Id);
        }

        private void BeginResumeCountdown()
        {
            float seconds = _services.Settings.ResumeCountdownSeconds;
            if (seconds <= 0f)
            {
                _services.Session.Resume();
                return;
            }
            _resumeCountdown = seconds;
            _resumeCaptionShown = -1;
            UpdateResumeCaption();
        }

        private void UpdateResumeCaption()
        {
            int n = Math.Max(1, (int)Math.Ceiling(_resumeCountdown));
            if (n == _resumeCaptionShown) return;
            _resumeCaptionShown = n;
            _services.Hud.Caption(n.ToString());
        }

        private void SaveUnderlyingCheckpoint()
        {
            if (StateIdRules.IsGameplay(_current.Id))
                _services.Save.SaveCheckpoint(_current.Id, _services.Session.Session);
        }

        private TransitionContext BuildContext(AppState active)
        {
            var ctx = new TransitionContext();
            if (_overlay != null) ctx.ReturnTo = _overlay.ReturnTo;
            if (active.Id == StateId.S15) ctx.ReturnTo = _quitReturnTo;
            if (active.Id == StateId.S6 || active.Id == StateId.S7 || active.Id == StateId.S8)
                ctx.PreviousCheckpoint = TransitionTable.PreviousCheckpointFor(active.Id);
            ctx.Checkpoint = _services.Save.HasCheckpoint ? _services.Save.CheckpointState : null;
            return ctx;
        }
    }
}
