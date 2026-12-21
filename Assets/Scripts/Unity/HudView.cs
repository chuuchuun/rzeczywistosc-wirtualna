#nullable enable
using System.Globalization;
using System.Text;
using Glinianka.Core;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;
using UnityEngine;

namespace Glinianka.Unity
{
    /// <summary>
    /// Widok HUD (IMGUI): pasek zadania, status polaczen, panel ekranu stanu z opcjami menu,
    /// podpowiedzi sterowania (maks. 2 linie), prompt akcji, telemetria, napisy.
    /// Rysuje stan z HudController (czysty C#); nie zawiera logiki gry.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        private HudController _hud = null!;
        private ILocalization _loc = null!;
        private SceneFlow _sceneFlow = null!;
        private string _transitionBanner = "";
        private float _transitionTimer;

        public void Bind(HudController hud, ILocalization loc, SceneFlow sceneFlow)
        {
            _hud = hud;
            _loc = loc;
            _sceneFlow = sceneFlow;
            _sceneFlow.TransitionRequested += OnTransitionRequested;
        }

        private void OnDestroy()
        {
            if (_sceneFlow != null) _sceneFlow.TransitionRequested -= OnTransitionRequested;
        }

        private void OnTransitionRequested(string anim)
        {
            _transitionBanner = anim;
            _transitionTimer = 1.6f;
        }

        private void Update()
        {
            if (_transitionTimer > 0f)
            {
                _transitionTimer -= Time.deltaTime;
                if (_transitionTimer <= 0f) _transitionBanner = "";
            }
        }

        private string L(string key) => _loc != null ? _loc.Get(key) : key;

        private static string Format(string fmt, params object[] args) => string.Format(CultureInfo.InvariantCulture, fmt, args);

        private void OnGUI()
        {
            if (_hud == null) return;
            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Max(1f, h / 900f);

            GUIStyle baseStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16f * s),
                richText = true,
                wordWrap = true
            };
            GUIStyle small = new GUIStyle(baseStyle) { fontSize = Mathf.RoundToInt(13f * s) };
            GUIStyle centered = new GUIStyle(baseStyle) { alignment = TextAnchor.MiddleCenter };
            GUIStyle big = new GUIStyle(baseStyle) { fontSize = Mathf.RoundToInt(22f * s), fontStyle = FontStyle.Bold };

            DrawTaskBar(w, s, baseStyle);
            DrawConnections(w, s, small);
            DrawPanel(w, h, s, baseStyle, big);
            DrawHints(w, h, s, baseStyle);
            DrawPromptAndCaption(w, h, s, centered, baseStyle);
            DrawTelemetry(w, h, s, baseStyle);

            if (_transitionTimer > 0f && _transitionBanner.Length > 0)
            {
                var rect = new Rect(0f, h * 0.42f, w, 50f * s);
                GUI.Label(rect, "<color=#FFFFFF><b>" + L("s9.title") + ": " + _transitionBanner + "</b></color>", centered);
            }

            // Podpowiedz klawiatury trybu podgladowego.
            var keys = new Rect(w - 330f * s, h - 118f * s, 320f * s, 110f * s);
            GUI.Label(keys,
                "<color=#B8B8B8>Klawiatura: Enter=A, Backspace=B, X, Y,\nTab=Menu, strzalki=LS,\nShift=RT, Ctrl=LT, G=RG, F9=utrata lacza</color>",
                new GUIStyle(small) { alignment = TextAnchor.LowerRight });
        }

        private void DrawTaskBar(float w, float s, GUIStyle style)
        {
            var bar = _hud.TaskBar;
            var rect = new Rect(10f, 8f, w - 20f, 32f * s);
            GUI.Box(rect, GUIContent.none, GUI.skin.box);
            string text = Format(
                "<b>{0}</b>   |   {1} {2}/{3}   |   {4}   |   {5}",
                L("app.title"), L("hud.task"), bar.TaskIndex, bar.TaskTotal, bar.Phase, TimeText(bar.Elapsed));
            GUI.Label(new Rect(rect.x + 10f, rect.y + 4f * s, rect.width - 20f, rect.height), text, style);
        }

        private void DrawConnections(float w, float s, GUIStyle small)
        {
            var c = _hud.ConnStatus;
            string ok = L("hud.ok");
            string off = L("hud.off");
            string text = string.Format(CultureInfo.InvariantCulture, "{0}: {1}  {2}: {3}  {4}: {5}",
                L("hud.conn.goggles"), c.Goggles ? ok : off,
                L("hud.conn.controllers"), c.Controllers ? ok : off,
                L("hud.conn.phone"), c.Phone ? ok : off);
            GUI.Label(new Rect(w - 460f * s, 42f * s, 450f * s, 24f * s), text, new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
        }

        private void DrawPanel(float w, float h, float s, GUIStyle style, GUIStyle big)
        {
            var panel = _hud.Panel;
            bool hasTitle = !string.IsNullOrEmpty(panel.Title);
            bool hasContent = hasTitle || panel.Lines.Count > 0 || panel.Options.Count > 0;
            if (!hasContent) return;

            float boxW = Mathf.Min(w * 0.62f, 760f * s);
            float lineH = 26f * s;
            float height = 22f * s
                + (hasTitle ? 40f * s : 0f)
                + panel.Lines.Count * lineH
                + panel.Options.Count * (lineH + 4f * s);
            var rect = new Rect((w - boxW) * 0.5f, h * 0.13f, boxW, Mathf.Max(height, 60f * s));
            GUI.Box(rect, GUIContent.none, GUI.skin.box);

            float y = rect.y + 10f * s;
            if (hasTitle)
            {
                GUI.Label(new Rect(rect.x + 14f * s, y, rect.width - 28f * s, 32f * s), panel.Title, big);
                y += 40f * s;
            }
            for (int i = 0; i < panel.Lines.Count; i++)
            {
                GUI.Label(new Rect(rect.x + 14f * s, y, rect.width - 28f * s, lineH), panel.Lines[i], style);
                y += lineH;
            }
            for (int i = 0; i < panel.Options.Count; i++)
            {
                bool selected = i == panel.SelectedIndex;
                string label = (selected ? ">  " : "    ") + panel.Options[i] + (selected ? "  <" : "");
                GUIStyle optionStyle = new GUIStyle(style);
                if (selected) optionStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(rect.x + 18f * s, y, rect.width - 36f * s, lineH), label, optionStyle);
                y += lineH + 4f * s;
            }
        }

        private void DrawHints(float w, float h, float s, GUIStyle style)
        {
            if (_hud.Hints.Count == 0) return;
            var sb = new StringBuilder();
            for (int i = 0; i < _hud.Hints.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append("<color=#C8E6C9>• ").Append(_hud.Hints[i]).Append("</color>");
            }
            GUI.Label(new Rect(10f, h - 104f * s, w * 0.55f, 96f * s), sb.ToString(), new GUIStyle(style) { alignment = TextAnchor.LowerLeft });
        }

        private void DrawPromptAndCaption(float w, float h, float s, GUIStyle centered, GUIStyle style)
        {
            var prompt = _hud.ActionPrompt;
            if (prompt != null)
            {
                string text = prompt.HoldSeconds > 0f
                    ? Format("[{0}] {1} {2:0.0} s", prompt.Button, L("hud.hold"), prompt.HoldSeconds)
                    : Format("[{0}]", prompt.Button);
                GUI.Label(new Rect(0f, h - 56f * s, w, 34f * s), "<b>" + text + "</b>", centered);
            }
            if (!string.IsNullOrEmpty(_hud.CaptionText))
            {
                GUI.Label(new Rect(w * 0.1f, h - 140f * s, w * 0.8f, 44f * s), "<color=#FFE08A>" + _hud.CaptionText + "</color>", centered);
            }
        }

        private void DrawTelemetry(float w, float h, float s, GUIStyle style)
        {
            TelemetryData t = _hud.Telemetry;
            var sb = new StringBuilder();
            if (t.WheelRpm.HasValue) sb.Append(Format("{0}: {1:0} obr/min\n", L("hud.telemetry.rpm"), t.WheelRpm.Value));
            if (t.Pressure.HasValue) sb.Append(Format("{0}: {1:0.00}\n", L("hud.telemetry.pressure"), t.Pressure.Value));
            if (t.WallThicknessMm.HasValue) sb.Append(Format("{0}: {1:0.0} mm\n", L("hud.telemetry.wall"), t.WallThicknessMm.Value));
            if (t.PaintCoverage.HasValue) sb.Append(Format("{0}: {1:0}%\n", L("hud.telemetry.coverage"), t.PaintCoverage.Value * 100f));
            if (sb.Length == 0) return;
            GUI.Label(new Rect(w - 330f * s, h - 250f * s, 320f * s, 120f * s), sb.ToString().TrimEnd(), new GUIStyle(style) { alignment = TextAnchor.LowerRight });
        }

        private static string TimeText(float seconds)
        {
            int total = Mathf.Max(0, (int)seconds);
            return Format("{0:00}:{1:00}", total / 60, total % 60);
        }
    }
}
