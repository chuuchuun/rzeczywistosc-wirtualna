#nullable enable
using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Glinianka.Shared
{
    /// <summary>Typy komunikatow protokolu telefon-gogle (Etap III, 5.2 i rysunek 5).</summary>
    public enum ProtocolMessageType
    {
        HELLO,
        CONFIG,
        STATE,
        PING,
        PONG,
        ERROR
    }

    /// <summary>
    /// Komunikat protokolu JSON wymieniany miedzy goglami a telefonem.
    /// Etap III, rysunek 5: ProtocolMessage { type, payload: JSON, seq } + Serialize() + Parse().
    /// </summary>
    public sealed class ProtocolMessage
    {
        [JsonProperty("type")] public ProtocolMessageType Type { get; set; }
        [JsonProperty("payload")] public string Payload { get; set; } = "{}";
        [JsonProperty("seq")] public int Seq { get; set; }

        public ProtocolMessage() { }

        public ProtocolMessage(ProtocolMessageType type, string payload = "{}", int seq = 0)
        {
            Type = type;
            Payload = string.IsNullOrWhiteSpace(payload) ? "{}" : payload;
            Seq = seq;
        }

        /// <summary>Serializuje komunikat do JSON (format wymieniany przez Wi-Fi).</summary>
        public string Serialize() => JsonConvert.SerializeObject(this);

        /// <summary>Parsuje komunikat z JSON; rzuca FormatException, gdy JSON jest niepoprawny.</summary>
        public static ProtocolMessage Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Empty protocol message");
            ProtocolMessage? msg;
            try
            {
                msg = JsonConvert.DeserializeObject<ProtocolMessage>(json);
            }
            catch (JsonException ex)
            {
                throw new FormatException("Invalid protocol message", ex);
            }
            if (msg == null) throw new FormatException("Invalid protocol message");
            if (!Enum.IsDefined(typeof(ProtocolMessageType), msg.Type))
                throw new FormatException("Unknown message type: " + msg.Type);
            // payload musi byc poprawnym JSON (obiekt lub tablica)
            try
            {
                JToken.Parse(string.IsNullOrWhiteSpace(msg.Payload) ? "{}" : msg.Payload);
            }
            catch (JsonException ex)
            {
                throw new FormatException("Payload is not valid JSON", ex);
            }
            return msg;
        }

        /// <summary>Tworzy komunikat CONFIG z konfiguracji narzedzia.</summary>
        public static ProtocolMessage Config(ToolConfig config, int seq)
            => new ProtocolMessage(ProtocolMessageType.CONFIG, config.ToJson(), seq);

        /// <summary>Odczytuje konfiguracje z komunikatu CONFIG.</summary>
        public ToolConfig? TryReadConfig()
        {
            if (Type != ProtocolMessageType.CONFIG) return null;
            try { return ToolConfig.FromJson(Payload).Clamped(); }
            catch (Exception) { return null; }
        }
    }
}
