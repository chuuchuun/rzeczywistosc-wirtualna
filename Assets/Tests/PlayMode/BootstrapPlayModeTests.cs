#nullable enable
using System;
using System.Collections;
using Glinianka.Core;
using Glinianka.Shared;
using Glinianka.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Glinianka.Tests
{
    /// <summary>
    /// Test PlayMode: sprawdza faktyczny start aplikacji w Unity (GameBootstrap tworzony automatycznie,
    /// ResourceLoader danych, SceneFlow -> Pracownia.unity, LocationStage, HudView, XrStub/LinkStub,
    /// A -> S5 -> S6 i tykajacy timer sesji).
    /// </summary>
    public sealed class BootstrapPlayModeTests
    {
        [UnityTest]
        public IEnumerator Bootstrap_StartsAutomatically_Connects_AndEntersCentering()
        {
            // PlayMode startuje w pustej scenie testowej - GameBootstrap powinien utworzyc sie sam.
            yield return WaitFor(() => GameBootstrap.Instance != null, 5f);
            GameBootstrap boot = GameBootstrap.Instance!;
            Assert.IsNotNull(boot, "GameBootstrap powinien utworzyc sie automatycznie (RuntimeInitializeOnLoadMethod)");

            // S1 (P01 w toku): SceneFlow zaladowal scene Pracownia i zbudowal srodowisko lokacji.
            Assert.AreEqual("Pracownia", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameObject.Find("Glinianka.Stage"), "LocationStage buduje srodowisko lokacji");
            Assert.IsNotNull(GameObject.Find("Glinianka.Hud"), "HudView (IMGUI) istnieje");
            Assert.AreEqual(StateId.S1, boot.Machine.CurrentId);
            Assert.Greater(boot.Services.Hud.Panel.Lines.Count, 0, "Ekran startowy S1 ma tresc");
            Assert.AreNotEqual("s1.line.loading", boot.Services.Hud.Panel.Lines[0], "Lokalizacja PL wczytana z Resources/Data");

            // P01: XrStub konczy inicjalizacje XR po ~0.8 s -> S2
            yield return WaitFor(() => boot.Machine.CurrentId == StateId.S2, 5f);
            Assert.AreEqual(StateId.S2, boot.Machine.CurrentId);
            Assert.AreEqual(boot.Localization.Get("s2.title"), boot.Services.Hud.Panel.Title);
            Assert.IsTrue(boot.Services.Hud.ConnStatus.Goggles, "Status polaczen: gogle OK");

            // P03: LinkStub symuluje parowanie telefonu (P2) po ~4 s -> S3
            yield return WaitFor(() => boot.Machine.CurrentId == StateId.S3, 10f);
            Assert.AreEqual(StateId.S3, boot.Machine.CurrentId);
            Assert.AreEqual(boot.Localization.Get("s3.title"), boot.Services.Hud.Panel.Title);
            Assert.IsTrue(boot.Services.Hud.ConnStatus.Controllers);
            Assert.IsTrue(boot.Services.Hud.ConnStatus.Phone);

            // P06: A (Nowa sesja) -> S5, P10: A (Start) -> S6
            // Po wczesniejszej sesji pierwsza pozycja to "Kontynuuj" (P07) - schodzimy na "Nowa sesja".
            SelectMenuOption(boot, "s3.opt.new");
            boot.Machine.HandleAction(GameAction.Confirm);
            yield return null;
            Assert.AreEqual(StateId.S5, boot.Machine.CurrentId);
            Assert.AreEqual(boot.Localization.Get("s5.opt.start"), boot.Services.Hud.Panel.Options[0]);

            boot.Machine.HandleAction(GameAction.Confirm);
            yield return null;
            Assert.AreEqual(StateId.S6, boot.Machine.CurrentId);
            Assert.IsTrue(boot.Services.Session.IsRunning, "P10: start timera sesji");
            Assert.AreEqual(StateId.S6, boot.Services.Save.CheckpointState, "Checkpoint S6 zapisany");

            // Timer sesji tyka w GameBootstrap.Update
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(boot.Services.Session.Timer, 0.3f, "Timer sesji rosnie w czasie rzeczywistym");
            Assert.AreEqual(StateId.S6, boot.Machine.CurrentId, "Bez centrowania stan S6 trwa");

            // X (Undo) w formowaniu nie zmienia stanu
            boot.Machine.HandleAction(GameAction.Undo);
            yield return null;
            Assert.AreEqual(StateId.S6, boot.Machine.CurrentId);
        }

        /// <summary>Zaznacza w biezacym menu pozycje o danym kluczu lokalizacji (LS w dol, najwyzej raz dookola).</summary>
        public static void SelectMenuOption(GameBootstrap boot, string optionKey)
        {
            string label = boot.Localization.Get(optionKey);
            var panel = boot.Services.Hud.Panel;
            for (int i = 0; i < panel.Options.Count; i++)
            {
                if (panel.SelectedIndex >= 0 && panel.SelectedIndex < panel.Options.Count && panel.Options[panel.SelectedIndex] == label) return;
                boot.Machine.HandleAction(GameAction.NavigateDown);
            }
            Assert.Fail("Brak pozycji menu '" + label + "'");
        }

        private static IEnumerator WaitFor(Func<bool> condition, float timeoutSeconds)
        {
            float elapsed = 0f;
            while (!condition() && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }
}
