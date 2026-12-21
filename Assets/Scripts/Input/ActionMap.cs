#nullable enable
using System;
using System.Collections.Generic;
using Glinianka.Shared;

namespace Glinianka.Input
{
    /// <summary>
    /// Modul Input: ActionMap (Etap III, rysunek 3).
    /// - bindings: Dictionary&lt;Button, GameAction&gt; - mapowanie przycisk -&gt; akcja zalezne od stanu,
    /// wczytane z tabel 2 i 3 Etapu II. + Resolve(button, stateId): GameAction.
    /// Niewymienione przyciski nie maja akcji.
    /// </summary>
    public sealed class ActionMap
    {
        private readonly Dictionary<StateId, Dictionary<InputButton, GameAction>> _bindings
            = new Dictionary<StateId, Dictionary<InputButton, GameAction>>();
        private readonly Dictionary<StateId, Dictionary<InputButton, GameAction>> _holdBindings
            = new Dictionary<StateId, Dictionary<InputButton, GameAction>>();
        private readonly HashSet<StateId> _navigationStates = new HashSet<StateId>();

        public IReadOnlyDictionary<InputButton, GameAction> Bindings(StateId stateId)
        {
            return _bindings.TryGetValue(stateId, out var map) ? map : Empty;
        }

        private static readonly Dictionary<InputButton, GameAction> Empty = new Dictionary<InputButton, GameAction>();

        /// <summary>+ Resolve(button, stateId): GameAction - akcja pojedynczego nacisniecia (albo None).</summary>
        public GameAction Resolve(InputButton button, StateId stateId)
        {
            if (_bindings.TryGetValue(stateId, out var map) && map.TryGetValue(button, out var action)) return action;
            return GameAction.None;
        }

        /// <summary>Akcja wyzwalana przytrzymaniem przycisku (np. A 2 s w S10) albo None.</summary>
        public GameAction ResolveHold(InputButton button, StateId stateId)
        {
            if (_holdBindings.TryGetValue(stateId, out var map) && map.TryGetValue(button, out var action)) return action;
            return GameAction.None;
        }

        /// <summary>Czy w danym stanie lewa galka (LS) sluzy do nawigacji po listach.</summary>
        public bool SupportsNavigation(StateId stateId) => _navigationStates.Contains(stateId);

        /// <summary>Dodaje mapowanie dla stanu (uzupelniane w CreateDefault lub z danych).</summary>
        public ActionMap Bind(StateId stateId, InputButton button, GameAction action)
        {
            if (!_bindings.TryGetValue(stateId, out var map))
            {
                map = new Dictionary<InputButton, GameAction>();
                _bindings[stateId] = map;
            }
            map[button] = action;
            return this;
        }

        public ActionMap BindHold(StateId stateId, InputButton button, GameAction action)
        {
            if (!_holdBindings.TryGetValue(stateId, out var map))
            {
                map = new Dictionary<InputButton, GameAction>();
                _holdBindings[stateId] = map;
            }
            map[button] = action;
            return this;
        }

        public ActionMap EnableNavigation(StateId stateId)
        {
            _navigationStates.Add(stateId);
            return this;
        }

        /// <summary>
        /// Domyslna mapa akcji wg tabel 2 i 3 Etapu II (S1-S15).
        /// </summary>
        public static ActionMap CreateDefault()
        {
            var m = new ActionMap();

            // S1 Uruchomienie: A pomin logo; B zamknij tylko przy bledzie
            m.Bind(StateId.S1, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S1, InputButton.B, GameAction.Back);

            // S2 Laczenie: LS wybor; A ponow; B kontynuuj bez telefonu; Y pomoc
            m.EnableNavigation(StateId.S2)
             .Bind(StateId.S2, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S2, InputButton.B, GameAction.Back)
             .Bind(StateId.S2, InputButton.Y, GameAction.Help);

            // S3 Menu glowne: LS nawigacja; A wybor; B powrot; Y pomoc
            m.EnableNavigation(StateId.S3)
             .Bind(StateId.S3, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S3, InputButton.B, GameAction.Back)
             .Bind(StateId.S3, InputButton.Y, GameAction.Help);

            // S4 Samouczek: A dalej; Y powtorz; B (2 s) pomin; Menu pauza
            m.Bind(StateId.S4, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S4, InputButton.Y, GameAction.Help)
             .Bind(StateId.S4, InputButton.Menu, GameAction.Menu)
             .BindHold(StateId.S4, InputButton.B, GameAction.HoldBack);

            // S5 Briefing: LS Start/Wroc; A start; B wroc; Y legenda; Menu pauza
            m.EnableNavigation(StateId.S5)
             .Bind(StateId.S5, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S5, InputButton.B, GameAction.Back)
             .Bind(StateId.S5, InputButton.Y, GameAction.Help)
             .Bind(StateId.S5, InputButton.Menu, GameAction.Menu);

            // S6-S8 Formowanie: A, X cofnij, Y prowadnice, B checkpoint, Menu pauza, Y (2 s) recenter
            foreach (var s in new[] { StateId.S6, StateId.S7, StateId.S8 })
            {
                m.Bind(s, InputButton.A, GameAction.Confirm)
                 .Bind(s, InputButton.B, GameAction.Back)
                 .Bind(s, InputButton.X, GameAction.Undo)
                 .Bind(s, InputButton.Y, GameAction.Help)
                 .Bind(s, InputButton.Menu, GameAction.Menu)
                 .BindHold(s, InputButton.B, GameAction.HoldBack)
                 .BindHold(s, InputButton.Y, GameAction.HoldHelp);
            }

            // S9 Przeniesienie: A pomin animacje; Menu pauza
            m.Bind(StateId.S9, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S9, InputButton.Menu, GameAction.Menu)
             .BindHold(StateId.S9, InputButton.Y, GameAction.HoldHelp);

            // S10 Wypalanie: A przytrzymaj 2 s - start; Menu pauza; B brak
            m.Bind(StateId.S10, InputButton.Menu, GameAction.Menu)
             .Bind(StateId.S10, InputButton.Y, GameAction.Help)
             .BindHold(StateId.S10, InputButton.A, GameAction.HoldConfirm)
             .BindHold(StateId.S10, InputButton.Y, GameAction.HoldHelp);

            // S11 Malowanie: A zakoncz; X cofnij; Y szablon/pokrycie; Menu pauza; Y (2 s) recenter
            m.Bind(StateId.S11, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S11, InputButton.X, GameAction.Undo)
             .Bind(StateId.S11, InputButton.Y, GameAction.Help)
             .Bind(StateId.S11, InputButton.Menu, GameAction.Menu)
             .BindHold(StateId.S11, InputButton.Y, GameAction.HoldHelp);

            // S12 Wyniki: LS nawigacja; A wybor; B podglad; Y szczegoly; Menu menu
            m.EnableNavigation(StateId.S12)
             .Bind(StateId.S12, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S12, InputButton.B, GameAction.Back)
             .Bind(StateId.S12, InputButton.Y, GameAction.Help)
             .Bind(StateId.S12, InputButton.Menu, GameAction.Menu)
             .BindHold(StateId.S12, InputButton.Y, GameAction.HoldHelp);

            // S13 Pauza: LS nawigacja; A wybor; B/Menu wznow; Y pomoc
            m.EnableNavigation(StateId.S13)
             .Bind(StateId.S13, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S13, InputButton.B, GameAction.Back)
             .Bind(StateId.S13, InputButton.Menu, GameAction.Menu)
             .Bind(StateId.S13, InputButton.Y, GameAction.Help);

            // S14 Utrata polaczenia: LS wybor; A ponow/offline; B minimalizuj; Menu zapisz i wyjdz; Y pomoc
            m.EnableNavigation(StateId.S14)
             .Bind(StateId.S14, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S14, InputButton.B, GameAction.Back)
             .Bind(StateId.S14, InputButton.Menu, GameAction.Menu)
             .Bind(StateId.S14, InputButton.Y, GameAction.Help);

            // S15 Zakonczenie: LS wybor; A potwierdz; B/Menu anuluj
            m.EnableNavigation(StateId.S15)
             .Bind(StateId.S15, InputButton.A, GameAction.Confirm)
             .Bind(StateId.S15, InputButton.B, GameAction.Back)
             .Bind(StateId.S15, InputButton.Menu, GameAction.Menu);

            return m;
        }
    }
}
