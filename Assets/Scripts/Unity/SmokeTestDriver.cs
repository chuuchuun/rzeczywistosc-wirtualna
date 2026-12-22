#nullable enable
using System;
using System.Collections;
using System.IO;
using Glinianka.Core;
using Glinianka.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glinianka.Unity
{
    /// <summary>
    /// Automatyczny test dymny (smoke) całej aplikacji w zbudowanym playerze lub edytorze.
    /// Uruchamiany tylko z argumentem wiersza poleceń <c>-gliniankaSmoke</c>:
    ///   GliniankaVR.exe -batchmode -gliniankaSmoke -logFile smoke.log
    /// Przechodzi ścieżkę S1 → S12 (parowanie, menu, centrowanie, pauza 3-2-1, kształtowanie,
    /// zdobienie z utratą i powrotem połączenia P25/P26, przeniesienie, wypalanie, malowanie, wyniki),
    /// sprawdza sceny lokacji, checkpointy, zapis wyniku na dysku, P20 (zadanie 2/4) i wyjście P08/P09.
    /// Wynik: linia <c>[Glinianka][SMOKE] PASS</c> (kod 0) albo <c>[Glinianka][SMOKE] FAIL: ...</c> (kod 1).
    /// </summary>
    public sealed class SmokeTestDriver : MonoBehaviour
    {
        private GameBootstrap _boot = null!;
        private bool _failed;

        /// <summary>Wymuszony docisk RT (1 = trzymanie spustu) w czasie testu dymnego.</summary>
        public float? ForcedTrigger { get; set; }

        public void Begin(GameBootstrap boot)
        {
            _boot = boot;
            // Krotsze czasy symulacji, zeby smoke trwal ~25 s zamiast ~80 s.
            _boot.Link.ControllersConnectDelay = 0.05f;
            _boot.Link.PhoneConnectDelay = 0.10f;
            _boot.CraftStub.FiringSeconds = 1.5f;
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (_failed || type != LogType.Exception) return;
            Fail("wyjatek: " + condition);
        }

        private void Check(bool condition, string what)
        {
            if (_failed) return;
            if (condition) Debug.Log("[Glinianka][SMOKE] ok: " + what);
            else Fail(what);
        }

        private void Fail(string what)
        {
            if (_failed) return;
            _failed = true;
            Debug.LogError("[Glinianka][SMOKE] FAIL: " + what);
            Debug.Log("[Glinianka][SMOKE] FAIL: " + what);
            StopAllCoroutines();
            Application.Quit(1);
        }

        private IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string what)
        {
            float elapsed = 0f;
            while (!condition() && elapsed < timeoutSeconds && !_failed)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!_failed && !condition()) Check(false, "timeout " + timeoutSeconds + " s: " + what);
        }

        private IEnumerator WaitPrompt(string button, float timeoutSeconds, string what)
        {
            yield return WaitUntil(() => _boot.Services.Hud.ActionPrompt != null && _boot.Services.Hud.ActionPrompt!.Button == button,
                timeoutSeconds, what);
        }

        private IEnumerator Run()
        {
            AppStateMachine m = _boot.Machine;
            CoreServices s = _boot.Services;

            // S1 -> S2 (P01, XrStub) -> S3 (P03, LinkStub)
            yield return WaitUntil(() => m.CurrentId == StateId.S3, 15f, "P03: S3 Menu glowne");
            if (_failed) yield break;
            Check(SceneManager.GetActiveScene().name == "Pracownia", "scena Pracownia zaladowana");
            Check(GameObject.Find("Glinianka.Stage") != null, "LocationStage zbudowany");
            Check(s.Hud.Panel.Title == _boot.Localization.Get("s3.title"), "HUD: tytul ekranu S3 z lokalizacji PL");
            Check(s.Hud.ConnStatus.Goggles && s.Hud.ConnStatus.Controllers && s.Hud.ConnStatus.Phone, "HUD: status polaczen OK");

            // P06: Nowa sesja -> S5; P10: Start -> S6
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S5, "P06: S5 Briefing");
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S6 && s.Session.IsRunning, "P10: S6 Centrowanie + start timera");
            Check(s.Save.CheckpointState == StateId.S6, "checkpoint S6 zapisany");

            // S6: centrowanie (RT trzymany ~3 s: < 5 mm przez 2 s) + A
            ForcedTrigger = 1f;
            yield return WaitPrompt("A", 12f, "S6: ClayCentered i prompt A");
            if (_failed) yield break;
            Check(s.Hud.Telemetry.WheelRpm.HasValue, "HUD: telemetria formowania");
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S7, "P11: S7 Ksztaltowanie");
            Check(s.Save.CheckpointState == StateId.S7 && s.Save.PreviousCheckpointState == StateId.S6, "checkpointy S7/S6");

            // P15: pauza (Menu) -> S13; P23: Wznow z odliczaniem 3-2-1
            float timerBeforePause = s.Session.Timer;
            m.HandleAction(GameAction.Menu);
            yield return null;
            Check(m.OverlayId == StateId.S13 && s.Hud.Panel.Title == _boot.Localization.Get("s13.title"), "P15: S13 Pauza");
            yield return new WaitForSeconds(0.35f);
            Check(Math.Abs(s.Session.Timer - timerBeforePause) < 0.02f, "pauza zatrzymuje timer");
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.IsResumeCountingDown, "P23: odliczanie 3-2-1");
            yield return WaitUntil(() => !m.IsResumeCountingDown, 6f, "P23: koniec odliczania");
            if (_failed) yield break;
            Check(m.CurrentId == StateId.S7 && !s.Session.IsPaused, "P23: powrot do S7 i wznowienie");

            // S7: ksztaltowanie (~4 s RT) + A
            yield return WaitPrompt("A", 12f, "S7: ShapeAcceptable i prompt A");
            if (_failed) yield break;
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S8, "P12: S8 Zdobienie");

            // S8: zdobienie + utrata telefonu (P25 -> S14) i powrot (P26)
            yield return new WaitForSeconds(0.4f);
            _boot.Link.SimulateConnectionDrop();
            yield return WaitUntil(() => m.OverlayId == StateId.S14, 10f, "P25: S14 Utrata polaczenia");
            if (_failed) yield break;
            float timerInLost = s.Session.Timer;
            yield return new WaitForSeconds(0.4f);
            Check(Math.Abs(s.Session.Timer - timerInLost) < 0.01f, "S14: timer zatrzymany");
            _boot.Link.SimulateConnectionRestore();
            yield return WaitUntil(() => m.OverlayId == null, 6f, "P26: powrot z S14");
            if (_failed) yield break;
            Check(m.CurrentId == StateId.S8, "P26: powrot do S8");
            yield return WaitPrompt("A", 15f, "S8: DecorationsSatisfied i prompt A");
            if (_failed) yield break;
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S9, "P13: S9 Przeniesienie");
            Check(s.SceneFlow.LastAnimation == SceneFlow.AnimTransfer, "animacja przeniesienia");

            // P16: po animacji -> S10 w Piecowni
            yield return WaitUntil(() => m.CurrentId == StateId.S10, 10f, "P16: S10 Wypalanie");
            if (_failed) yield break;
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Piecownia", 5f, "aktywacja sceny Piecownia");
            if (_failed) yield break;
            Scene activePiec = SceneManager.GetActiveScene();
            Check(activePiec.name == "Piecownia" && s.SceneFlow.Current == Location.Piecownia,
                "scena Piecownia zaladowana [active='" + activePiec.name + "', path='" + activePiec.path + "', valid=" + activePiec.IsValid()
                + ", byNameValid=" + SceneManager.GetSceneByName("Piecownia").IsValid() + ", sceneCount=" + SceneManager.sceneCount
                + ", current=" + s.SceneFlow.Current
                + ", lastReq=" + _boot.SceneLoader.LastRequestedScene + ", failed=" + _boot.SceneLoader.LastLoadFailed
                + ", loads=" + _boot.SceneLoader.LoadCount + "]");
            Check(GameObject.Find("Glinianka.Stage") != null, "LocationStage w Piecowni");

            // S10: A przytrzymane 2 s (HoldConfirm) -> start wypalu -> P17 po 100%
            m.HandleAction(GameAction.HoldConfirm);
            yield return null;
            Check(s.Hud.ActionPrompt == null, "S10: start wypalu (prompt zniknal)");
            yield return WaitUntil(() => m.CurrentId == StateId.S11, 10f, "P17: S11 Malowanie");
            if (_failed) yield break;
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "StanowiskoMalarskie", 5f, "aktywacja sceny StanowiskoMalarskie");
            if (_failed) yield break;
            Scene activePaint = SceneManager.GetActiveScene();
            Check(activePaint.name == "StanowiskoMalarskie", "scena StanowiskoMalarskie zaladowana [active='" + activePaint.name + "']");
            Check(s.Save.CheckpointState == StateId.S11, "checkpoint S11 zapisany");

            // S11: malowanie (~1.5 s RT do pokrycia 50%) + A -> P19
            yield return WaitPrompt("A", 12f, "S11: PaintingSatisfied i prompt A");
            if (_failed) yield break;
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S12, "P19: S12 Wyniki");
            Check(s.SceneFlow.LastAnimation == SceneFlow.AnimResultsBoard, "animacja tablicy wynikow");
            Check(s.Save.Results.Count == 1, "wynik zapisany w galerii");
            if (s.Save.Results.Count == 1)
                Check(s.Save.Results[0].Score.Stars >= 1 && s.Save.Results[0].Score.Stars <= 3, "ocena z gwiazdkami 1..3");
            Check(File.Exists(s.Save.Path) && File.Exists(s.Save.GalleryPath), "pliki zapisu i galerii na dysku");
            ForcedTrigger = null;

            // P20: Nowa sesja -> S5, zadanie 2/4, timer 0, powrot do Pracowni
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S5, "P20: S5 Briefing");
            Check(s.Session.TaskIndex == 2 && s.Session.Timer == 0f && !s.Session.IsRunning, "P20: zadanie 2/4, timer 0");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Pracownia", 5f, "aktywacja sceny Pracownia");
            if (_failed) yield break;
            Check(SceneManager.GetActiveScene().name == "Pracownia" && s.SceneFlow.Current == Location.Pracownia, "powrot do Pracowni");

            // UI-01: B w briefingu -> S3; P08: Zakoncz -> S15; P09: Tak -> wyjscie
            m.HandleAction(GameAction.Back);
            yield return null;
            Check(m.CurrentId == StateId.S3, "UI-01: powrot do menu glownego");
            Check(s.Hud.Panel.Options.Count == 6 && s.Hud.Panel.Options[0] == _boot.Localization.Get("s3.opt.continue"), "S3: Kontynuuj widoczne (zapis istnieje)");
            m.HandleAction(GameAction.NavigateUp); // z indeksu 0 na ostatni: Zakoncz
            yield return null;
            Check(s.Hud.Panel.SelectedIndex == 5, "S3: wybrano Zakoncz");
            m.HandleAction(GameAction.Confirm);
            yield return null;
            Check(m.CurrentId == StateId.S15, "P08: S15 Zakonczenie sesji");

            Debug.Log("[Glinianka][SMOKE] PASS");
            m.HandleAction(GameAction.Confirm); // P09: Tak -> ExitRequested -> Application.Quit(0)
            yield return new WaitForSeconds(5f);
            if (!_failed) Fail("P09 nie zamknelo aplikacji");
        }
    }
}
