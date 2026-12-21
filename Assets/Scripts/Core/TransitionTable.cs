#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Glinianka.Shared;
using Newtonsoft.Json;

namespace Glinianka.Core
{
    /// <summary>
    /// Modul Core: TransitionTable (Etap III, rysunek 2).
    /// - rules: List&lt;Transition&gt; - przejscia P01-P28 wczytywane jako dane z Resources/Data/transitions.json,
    /// + Load(...) - wczytanie regul, + Resolve(from, event) - docelowy stan.
    /// Progi i warunki (np. 5 mm przez 2 s w S6) sa sprawdzane w stanach, ktore wywoluja Fire(event).
    /// </summary>
    public sealed class TransitionTable
    {
        public const int ExpectedRuleCount = 28;

        private readonly List<Transition> _rules = new List<Transition>();

        public IReadOnlyList<Transition> Rules => _rules;
        public int Count => _rules.Count;

        /// <summary>Wczytuje liste regul (zastepuje poprzednie).</summary>
        public void Load(IEnumerable<Transition> rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            _rules.Clear();
            _rules.AddRange(rules);
            Validate();
        }

        /// <summary>Wczytuje tabele przejsc P01-P28 z JSON (Resources/Data/transitions.json).</summary>
        public void LoadFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("transitions.json is empty");
            TransitionFileDto? dto;
            try
            {
                dto = JsonConvert.DeserializeObject<TransitionFileDto>(json);
            }
            catch (JsonException ex)
            {
                throw new FormatException("transitions.json is not valid JSON", ex);
            }
            if (dto?.Transitions == null || dto.Transitions.Count == 0)
                throw new FormatException("transitions.json has no transitions");

            var list = new List<Transition>();
            foreach (var d in dto.Transitions)
            {
                if (string.IsNullOrWhiteSpace(d.Id)) throw new FormatException("Transition without id");
                if (d.From == null || d.From.Count == 0) throw new FormatException(d.Id + ": missing 'from'");
                if (!Enum.TryParse<GameEvent>(d.Event, ignoreCase: false, out var ev) || ev == GameEvent.None)
                    throw new FormatException(d.Id + ": unknown event '" + d.Event + "'");
                var target = ParseTarget(d.Id, d.Target);
                var from = d.From.Select(s => ParseState(d.Id, s)).ToArray();
                list.Add(new Transition(d.Id, from, ev, target, d.Effect ?? ""));
            }
            Load(list);
        }

        /// <summary>Szuka reguly dla pary (stan, zdarzenie).</summary>
        public Transition? Find(StateId from, GameEvent ev)
        {
            for (int i = 0; i < _rules.Count; i++)
            {
                if (_rules[i].Matches(from, ev)) return _rules[i];
            }
            return null;
        }

        public bool CanFire(StateId from, GameEvent ev) => Find(from, ev) != null;

        /// <summary>Docelowy stan dla pary (from, event) bez kontekstu dynamicznego.</summary>
        public StateId Resolve(StateId from, GameEvent ev) => Resolve(from, ev, TransitionContext.Empty);

        /// <summary>Docelowy stan dla pary (from, event) z kontekstem (ReturnTo / Checkpoint / PreviousCheckpoint).</summary>
        public StateId Resolve(StateId from, GameEvent ev, TransitionContext ctx)
        {
            var rule = Find(from, ev);
            if (rule == null) throw new InvalidOperationException("No transition from " + from + " on " + ev);
            if (ctx == null) ctx = TransitionContext.Empty;
            switch (rule.Target.Kind)
            {
                case TargetKind.State:
                    return rule.Target.State;
                case TargetKind.Self:
                    return from;
                case TargetKind.End:
                    return StateId.End;
                case TargetKind.Previous:
                    if (ctx.ReturnTo == null)
                        throw new InvalidOperationException(rule.Id + ": ReturnTo is not available");
                    return ctx.ReturnTo.Value;
                case TargetKind.Checkpoint:
                    if (ctx.Checkpoint == null)
                        throw new InvalidOperationException(rule.Id + ": no checkpoint to restore");
                    return ctx.Checkpoint.Value;
                case TargetKind.PreviousCheckpoint:
                    if (ctx.PreviousCheckpoint == null)
                        throw new InvalidOperationException(rule.Id + ": PreviousCheckpoint is not available");
                    return ctx.PreviousCheckpoint.Value;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public bool TryResolve(StateId from, GameEvent ev, TransitionContext ctx, out StateId to)
        {
            var rule = Find(from, ev);
            if (rule == null) { to = StateId.None; return false; }
            try
            {
                to = Resolve(from, ev, ctx);
                return true;
            }
            catch (InvalidOperationException)
            {
                to = StateId.None;
                return false;
            }
        }

        /// <summary>
        /// P14 (powrot do checkpointu) w formowaniu: S6 -&gt; S6 (restart centrowania),
        /// S7 -&gt; S6 (checkpoint S6), S8 -&gt; S7 (checkpoint S7).
        /// </summary>
        public static StateId PreviousCheckpointFor(StateId from)
        {
            switch (from)
            {
                case StateId.S6: return StateId.S6;
                case StateId.S7: return StateId.S6;
                case StateId.S8: return StateId.S7;
                default: throw new InvalidOperationException("P14 does not apply to " + from);
            }
        }

        private void Validate()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in _rules)
            {
                if (!seen.Add(r.Id)) throw new FormatException("Duplicate transition id: " + r.Id);
                if (r.Target.Kind == TargetKind.State && (r.Target.State < StateId.S1 || r.Target.State > StateId.S15))
                    throw new FormatException(r.Id + ": target state out of range");
                foreach (var f in r.From)
                {
                    if (f < StateId.S1 || f > StateId.S15) throw new FormatException(r.Id + ": source state out of range");
                    var other = _rules.FirstOrDefault(x => x != r && x.Matches(f, r.Event));
                    if (other != null) throw new FormatException("Ambiguous rules " + other.Id + " and " + r.Id + " for " + f + "/" + r.Event);
                }
            }
        }

        private static StateId ParseState(string id, string text)
        {
            if (Enum.TryParse<StateId>(text, ignoreCase: false, out var s) && s >= StateId.S1 && s <= StateId.S15) return s;
            throw new FormatException(id + ": unknown state '" + text + "'");
        }

        private static TransitionTarget ParseTarget(string id, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new FormatException(id + ": missing target");
            switch (text)
            {
                case "self": return TransitionTarget.Self;
                case "previous": return TransitionTarget.Previous;
                case "previousCheckpoint": return TransitionTarget.PreviousCheckpoint;
                case "checkpoint": return TransitionTarget.Checkpoint;
                case "end": return TransitionTarget.End;
            }
            return TransitionTarget.To(ParseState(id, text));
        }

        private sealed class TransitionFileDto
        {
            [JsonProperty("version")] public int Version { get; set; }
            [JsonProperty("transitions")] public List<TransitionDto>? Transitions { get; set; }
        }

        private sealed class TransitionDto
        {
            [JsonProperty("id")] public string Id { get; set; } = "";
            [JsonProperty("from")] public List<string>? From { get; set; }
            [JsonProperty("event")] public string Event { get; set; } = "";
            [JsonProperty("target")] public string? Target { get; set; }
            [JsonProperty("effect")] public string? Effect { get; set; }
        }
    }
}
