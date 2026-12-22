#nullable enable
using System;
using System.Collections;
using Glinianka.CraftView;
using Glinianka.Shared;
using Glinianka.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glinianka.Tests
{
    /// <summary>
    /// Test PlayMode modulu Craft w prawdziwym Unity: glina stoi na kole w pracowni (zamiast bryly-zastepstwa),
    /// siatka ma budzet wierzcholkow, obraca sie z kolem i reaguje na zmiane profilu.
    /// Dziala zarowno na swiezym GameBootstrap, jak i po tescie BootstrapPlayModeTests (ta sama instancja).
    /// </summary>
    public sealed class CraftPlayModeTests
    {
        [UnityTest]
        public IEnumerator Craft_ClayStandsOnWheel_MeshFollowsProfileAndWheel()
        {
            yield return ReachCentering();
            GameBootstrap boot = GameBootstrap.Instance!;
            Assert.IsNotNull(boot.CraftModule, "w grze (bez -gliniankaSmoke) dziala prawdziwy CraftModule");
            Assert.IsNotNull(boot.CraftPresenter);
            Assert.AreEqual(StateId.S6, boot.Machine.CurrentId);

            CraftPresenter presenter = boot.CraftPresenter!;
            yield return WaitFor(() => presenter.ClayRoot != null, 3f);
            Assert.IsNotNull(presenter.ClayRoot, "glina postawiona na kole w pracowni");
            Assert.IsNull(GameObject.Find("Glinianka.Stage/Clay"), "bryla-zastepstwo ukryta");

            ClayMeshView view = presenter.ClayRoot!.GetComponentInChildren<ClayMeshView>();
            Assert.IsNotNull(view);
            Mesh mesh = view.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(2 * 32 * 33, mesh.vertexCount);
            Assert.LessOrEqual(mesh.vertexCount, 4000);
            Assert.Greater(mesh.bounds.size.y, 0.05f, "siatka ma wysokosc bryly");

            // zmiana profilu -> przebudowa siatki w LateUpdate
            float before = mesh.bounds.size.x;
            var profile = boot.CraftModule!.Profile;
            for (int r = 0; r < profile.Rings; r++)
                for (int s = 0; s < profile.Segments; s++) profile.SetOuter(r, s, 0.1f);
            yield return null;
            yield return null;
            Assert.Greater(mesh.bounds.size.x, before, "siatka poszerzona po zmianie profilu");

            // kolo obraca siatke
            Quaternion rot0 = view.transform.localRotation;
            boot.CraftModule.Wheel.SetSpeed(120f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(rot0, view.transform.localRotation, "siatka obraca sie z kolem");

            boot.CraftModule.ResetClay();
        }

        /// <summary>
        /// Doprowadza aplikacje do S6 (centrowanie): czeka na GameBootstrap i menu S3, potem A (Nowa sesja) i A (Start).
        /// Gdy inny test juz tam doszedl - nic nie robi.
        /// </summary>
        public static IEnumerator ReachCentering()
        {
            yield return WaitFor(() => GameBootstrap.Instance != null, 5f);
            GameBootstrap boot = GameBootstrap.Instance!;
            yield return WaitFor(() => boot.Machine.CurrentId == StateId.S3 || boot.Machine.CurrentId == StateId.S6, 10f);
            if (boot.Machine.CurrentId == StateId.S3)
            {
                BootstrapPlayModeTests.SelectMenuOption(boot, "s3.opt.new");
                boot.Machine.HandleAction(GameAction.Confirm); // S5
                yield return null;
                boot.Machine.HandleAction(GameAction.Confirm); // S6
                yield return null;
            }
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
