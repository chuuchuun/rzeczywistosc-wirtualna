#nullable enable
using System;
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>
    /// Modul Core: AppState (Etap III, rysunek 2).
    /// # id: StateId, # machine: AppStateMachine; + Enter(), + Exit(), + Tick(dt), + OnAction(action).
    /// Kazdy stan S1-S15 dziedziczy po AppState (S13/S14 przez OverlayState).
    /// </summary>
    public abstract class AppState
    {
        private CoreServices? _services;

        public StateId Id { get; }

        /// <summary># machine: AppStateMachine</summary>
        protected AppStateMachine Machine
        {
            get
            {
                if (_services == null) throw new InvalidOperationException("State " + Id + " is not attached to a machine");
                return _services.Machine;
            }
        }

        /// <summary>Uslugi modulu Core (sesja, zapis, HUD, SceneFlow, moduly przez interfejsy).</summary>
        protected CoreServices S
        {
            get
            {
                if (_services == null) throw new InvalidOperationException("State " + Id + " is not attached to a machine");
                return _services;
            }
        }

        protected AppState(StateId id)
        {
            Id = id;
        }

        // Wewnetrzne wiazanie stanu z maszyna (AppStateMachine konstruuje stany).
        internal void Attach(CoreServices services)
        {
            _services = services;
        }

        /// <summary>Wejscie do stanu: ustawienie HUD, lokacji (SceneFlow), subskrypcji.</summary>
        public virtual void Enter() { }

        /// <summary>Wyjscie ze stanu: zwolnienie subskrypcji.</summary>
        public virtual void Exit() { }

        /// <summary>Krok czasowy stanu (nie wywolywany w pauzie ani w odliczaniu 3-2-1).</summary>
        public virtual void Tick(float dt) { }

        /// <summary>Akcja z modulu Input (mapowana przez ActionMap na biezacy stan).</summary>
        public virtual void OnAction(GameAction action) { }

        // --- pomocnicze ---

        protected void Fire(GameEvent ev) => Machine.Fire(ev);

        protected string Tr(string key) => S.Loc.Get(key);

        /// <summary>Pasek zadania: faza, numer zadania (1..4) i czas sesji.</summary>
        protected void RefreshTaskBar(string phaseKey)
        {
            S.Hud.SetTaskBar(S.Session.TaskIndex, S.Session.TaskCount, Tr(phaseKey), S.Session.Timer);
        }

        protected void RefreshTaskBarRaw(string phase)
        {
            S.Hud.SetTaskBar(S.Session.TaskIndex, S.Session.TaskCount, phase, S.Session.Timer);
        }
    }
}
