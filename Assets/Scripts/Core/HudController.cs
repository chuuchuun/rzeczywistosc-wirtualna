#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>Pasek zadania: faza, numer zadania (1..4) i czas sesji.</summary>
    public sealed class TaskBarModel
    {
        public int TaskIndex { get; internal set; } = 1;
        public int TaskTotal { get; internal set; } = 4;
        public string Phase { get; internal set; } = "";
        public float Elapsed { get; internal set; }
    }

    /// <summary>Status polaczen: gogle, kontrolery, telefon.</summary>
    public sealed class ConnectionStatusModel
    {
        public bool Goggles { get; internal set; }
        public bool Controllers { get; internal set; }
        public bool Phone { get; internal set; }
    }

    /// <summary>Prompt akcji: przycisk i czas wymaganego przytrzymania (0 = pojedyncze nacisniecie).</summary>
    public sealed class ActionPromptModel
    {
        public string Button { get; internal set; } = "";
        public float HoldSeconds { get; internal set; }
    }

    /// <summary>Zawartosc ekranu biezacego stanu (tyle, opcje menu, zaznaczenie).</summary>
    public sealed class HudPanelModel
    {
        public string Title { get; internal set; } = "";
        public IReadOnlyList<string> Lines { get; internal set; } = Array.Empty<string>();
        public IReadOnlyList<string> Options { get; internal set; } = Array.Empty<string>();
        public int SelectedIndex { get; internal set; } = -1;
    }

    /// <summary>Ciagniony stan HUD (podpowiedzi, prompt, telemetria, panel) - zapamietywany przy zalozeniu nakladki S13/S14.</summary>
    public sealed class HudSnapshot
    {
        public IReadOnlyList<string> Hints { get; internal set; } = Array.Empty<string>();
        public ActionPromptModel? Prompt { get; internal set; }
        public TelemetryData Telemetry { get; internal set; } = TelemetryData.Empty;
        public HudPanelModel Panel { get; internal set; } = new HudPanelModel();
    }

    /// <summary>
    /// Modul Core: HudController (Etap III, rysunek 2).
    /// Pola: taskBar, connStatus, hints (maks. 2 linie), actionPrompt, telemetry, captions (+ panel ekranu).
    /// Metody: + ShowPrompt(button, hold), + SetTelemetry(data), + Caption(text).
    /// Klasa jest czystym C# (bez UnityEngine); widok rysuje warstwa Unity (HudView).
    /// </summary>
    public sealed class HudController
    {
        public const int MaxHintLines = 2;

        private readonly List<string> _hints = new List<string>();
        private ActionPromptModel? _prompt;
        private TelemetryData _telemetry = TelemetryData.Empty;
        private string _caption = "";
        private float _captionSecondsLeft;
        private HudPanelModel _panel = new HudPanelModel();

        public TaskBarModel TaskBar { get; } = new TaskBarModel();
        public ConnectionStatusModel ConnStatus { get; } = new ConnectionStatusModel();
        public IReadOnlyList<string> Hints => _hints;
        public ActionPromptModel? ActionPrompt => _prompt;
        public TelemetryData Telemetry => _telemetry;
        public string CaptionText => _caption;
        public float CaptionSecondsLeft => _captionSecondsLeft;
        public HudPanelModel Panel => _panel;

        /// <summary>Zmiana stanu HUD (widok odswieza sie w OnGUI takze bez tego zdarzenia).</summary>
        public event Action? Changed;

        /// <summary>Odliczanie czasu wyswietlania napisu (napisy z czasem zycia).</summary>
        public void Tick(float dt)
        {
            if (_captionSecondsLeft > 0f)
            {
                _captionSecondsLeft -= dt;
                if (_captionSecondsLeft <= 0f)
                {
                    _captionSecondsLeft = 0f;
                    _caption = "";
                    Changed?.Invoke();
                }
            }
        }

        public void SetTaskBar(int taskIndex, int taskTotal, string phase, float elapsed)
        {
            TaskBar.TaskIndex = taskIndex;
            TaskBar.TaskTotal = taskTotal;
            TaskBar.Phase = phase ?? "";
            TaskBar.Elapsed = elapsed;
            Changed?.Invoke();
        }

        /// <summary>Aktualizuje tylko czas sesji na pasku zadania (bez zdarzenia Changed).</summary>
        public void SetElapsed(float elapsed) => TaskBar.Elapsed = elapsed;

        public void SetConnection(bool goggles, bool controllers, bool phone)
        {
            if (ConnStatus.Goggles == goggles && ConnStatus.Controllers == controllers && ConnStatus.Phone == phone) return;
            ConnStatus.Goggles = goggles;
            ConnStatus.Controllers = controllers;
            ConnStatus.Phone = phone;
            Changed?.Invoke();
        }

        /// <summary>Podpowiedzi sterowania - maksymalnie dwie linie (Etap II, 3.1).</summary>
        public void SetHints(params string[]? lines)
        {
            _hints.Clear();
            if (lines != null)
            {
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    if (_hints.Count >= MaxHintLines) break;
                    _hints.Add(line);
                }
            }
            Changed?.Invoke();
        }

        /// <summary>Prompt akcji: przycisk i wymagany czas przytrzymania (0 = nacisniecie).</summary>
        public void ShowPrompt(string button, float hold = 0f)
        {
            if (string.IsNullOrWhiteSpace(button)) { ClearPrompt(); return; }
            _prompt = new ActionPromptModel { Button = button, HoldSeconds = hold < 0f ? 0f : hold };
            Changed?.Invoke();
        }

        public void ClearPrompt()
        {
            if (_prompt == null) return;
            _prompt = null;
            Changed?.Invoke();
        }

        public void SetTelemetry(TelemetryData? data)
        {
            var next = data ?? TelemetryData.Empty;
            if (next.Equals(_telemetry)) return;
            _telemetry = next;
            Changed?.Invoke();
        }

        /// <summary>Napis (komunikat / podpowiedz). seconds &gt; 0: napis znika po podanym czasie; 0: trwaly.</summary>
        public void Caption(string? text, float seconds = 0f)
        {
            _caption = text ?? "";
            _captionSecondsLeft = string.IsNullOrEmpty(_caption) ? 0f : Math.Max(0f, seconds);
            Changed?.Invoke();
        }

        public void SetPanel(string title, IEnumerable<string>? lines, IEnumerable<string>? options = null, int selectedIndex = -1)
        {
            _panel = new HudPanelModel
            {
                Title = title ?? "",
                Lines = CopyNonNull(lines),
                Options = CopyNonNull(options),
                SelectedIndex = selectedIndex
            };
            Changed?.Invoke();
        }

        public void SetPanelLines(IEnumerable<string>? lines)
        {
            var list = CopyNonNull(lines);
            if (_panel.Lines.SequenceEqual(list)) return;
            _panel.Lines = list;
            Changed?.Invoke();
        }

        private static IReadOnlyList<string> CopyNonNull(IEnumerable<string>? source)
        {
            if (source == null) return Array.Empty<string>();
            return source.Where(l => l != null).ToList();
        }

        public void SetSelection(int index)
        {
            if (_panel.SelectedIndex == index) return;
            _panel.SelectedIndex = index;
            Changed?.Invoke();
        }

        public void ClearPanel()
        {
            _panel = new HudPanelModel();
            Changed?.Invoke();
        }

        /// <summary>Zapamietuje HUD stanu przed zalozeniem nakladki (S13/S14).</summary>
        public HudSnapshot CaptureSnapshot()
        {
            return new HudSnapshot
            {
                Hints = _hints.ToArray(),
                Prompt = _prompt == null ? null : new ActionPromptModel { Button = _prompt.Button, HoldSeconds = _prompt.HoldSeconds },
                Telemetry = _telemetry,
                Panel = new HudPanelModel
                {
                    Title = _panel.Title,
                    Lines = _panel.Lines,
                    Options = _panel.Options,
                    SelectedIndex = _panel.SelectedIndex
                }
            };
        }

        /// <summary>Przywraca HUD stanu po zdjeciu nakladki (P23/P26) - prompt i podpowiedzi wracaja.</summary>
        public void RestoreSnapshot(HudSnapshot? snapshot)
        {
            if (snapshot == null) return;
            _hints.Clear();
            _hints.AddRange(snapshot.Hints);
            _prompt = snapshot.Prompt == null ? null : new ActionPromptModel { Button = snapshot.Prompt.Button, HoldSeconds = snapshot.Prompt.HoldSeconds };
            _telemetry = snapshot.Telemetry ?? TelemetryData.Empty;
            _panel = new HudPanelModel
            {
                Title = snapshot.Panel.Title,
                Lines = snapshot.Panel.Lines,
                Options = snapshot.Panel.Options,
                SelectedIndex = snapshot.Panel.SelectedIndex
            };
            _caption = "";
            _captionSecondsLeft = 0f;
            Changed?.Invoke();
        }

        /// <summary>Reset HUD przy zmianie stanu (pasek zadania i status polaczen zostaja).</summary>
        public void Clear()
        {
            _hints.Clear();
            _prompt = null;
            _telemetry = TelemetryData.Empty;
            _caption = "";
            _captionSecondsLeft = 0f;
            _panel = new HudPanelModel();
            Changed?.Invoke();
        }
    }
}
