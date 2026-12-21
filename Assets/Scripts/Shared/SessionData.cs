#nullable enable
using System;
using Newtonsoft.Json;

namespace Glinianka.Shared
{
    /// <summary>
    /// Dane sesji (Etap III, rysunek 5): taskIndex, stateId, elapsed, claySnapshot,
    /// paintSnapshot, config. Zapisywane w checkpoincie.
    /// </summary>
    public sealed class SessionData
    {
        [JsonProperty("taskIndex")] public int TaskIndex { get; set; } = 1;
        [JsonProperty("stateId")] public StateId StateId { get; set; } = StateId.S5;
        [JsonProperty("elapsed")] public float Elapsed { get; set; }
        [JsonProperty("claySnapshot")] public byte[]? ClaySnapshot { get; set; }
        [JsonProperty("paintSnapshot")] public byte[]? PaintSnapshot { get; set; }
        [JsonProperty("config")] public ToolConfig Config { get; set; } = new ToolConfig();

        public SessionData Clone()
        {
            return new SessionData
            {
                TaskIndex = TaskIndex,
                StateId = StateId,
                Elapsed = Elapsed,
                ClaySnapshot = ClaySnapshot == null ? null : (byte[])ClaySnapshot.Clone(),
                PaintSnapshot = PaintSnapshot == null ? null : (byte[])PaintSnapshot.Clone(),
                Config = Config.Clone()
            };
        }

        public override bool Equals(object? obj)
        {
            return obj is SessionData o && TaskIndex == o.TaskIndex && StateId == o.StateId
                && Math.Abs(Elapsed - o.Elapsed) < 1e-4f && Equals(Config, o.Config);
        }

        public override int GetHashCode() => HashCode.Combine(TaskIndex, StateId, Elapsed, Config);
    }
}
