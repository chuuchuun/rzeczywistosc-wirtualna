#nullable enable
using System;
using Glinianka.Core;
using Glinianka.Link;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class SharedModelsTests
    {
        [Test]
        public void ToolConfig_JsonRoundTrip_AndClamping()
        {
            var config = new ToolConfig { Tool = ToolType.Waleczek, Size = 0.35f, Color = 6, Pattern = 2 };
            string json = config.ToJson();
            var parsed = ToolConfig.FromJson(json);
            Assert.AreEqual(config, parsed);

            var clamped = new ToolConfig { Color = -3, Size = 2f }.Clamped();
            Assert.AreEqual(0, clamped.Color);
            Assert.AreEqual(1f, clamped.Size);
            var clampedHigh = new ToolConfig { Color = 42 }.Clamped();
            Assert.AreEqual(11, clampedHigh.Color);
            Assert.Throws<ArgumentException>(() => ToolConfig.FromJson(" "));
        }

        [Test]
        public void ProtocolMessage_SerializeParse_RoundTrip()
        {
            var message = new ProtocolMessage(ProtocolMessageType.STATE, "{\"coverage\":0.5}", 12);
            string json = message.Serialize();
            var parsed = ProtocolMessage.Parse(json);
            Assert.AreEqual(ProtocolMessageType.STATE, parsed.Type);
            Assert.AreEqual("{\"coverage\":0.5}", parsed.Payload);
            Assert.AreEqual(12, parsed.Seq);
        }

        [Test]
        public void ProtocolMessage_ConfigCarriesToolConfig()
        {
            var config = new ToolConfig { Tool = ToolType.Pedzel, Size = 0.8f, Color = 9, Pattern = 1 };
            var message = ProtocolMessage.Config(config, 3);
            Assert.AreEqual(ProtocolMessageType.CONFIG, message.Type);
            string wire = message.Serialize();
            var parsed = ProtocolMessage.Parse(wire);
            var read = parsed.TryReadConfig();
            Assert.NotNull(read);
            Assert.AreEqual(config, read);
            Assert.IsNull(new ProtocolMessage(ProtocolMessageType.PING).TryReadConfig());
        }

        [Test]
        public void ProtocolMessage_ParseRejectsBadInput()
        {
            Assert.Throws<FormatException>(() => ProtocolMessage.Parse(""));
            Assert.Throws<FormatException>(() => ProtocolMessage.Parse("to nie json"));
            Assert.Throws<FormatException>(() => ProtocolMessage.Parse("{\"type\":\"NIEZNANY\",\"payload\":\"{}\",\"seq\":0}"));
            Assert.Throws<FormatException>(() => ProtocolMessage.Parse("{\"type\":\"STATE\",\"payload\":\"nie-json\",\"seq\":0}"));
        }

        [Test]
        public void ScoreResult_ComputeStars_Thresholds()
        {
            Assert.AreEqual(3, ScoreResult.ComputeStars(0.95f, 0.95f, 0.95f));
            Assert.AreEqual(3, ScoreResult.ComputeStars(0.90f, 0.90f, 0.90f));
            Assert.AreEqual(2, ScoreResult.ComputeStars(0.89f, 0.85f, 0.80f));
            Assert.AreEqual(2, ScoreResult.ComputeStars(0.75f, 0.75f, 0.75f));
            Assert.AreEqual(1, ScoreResult.ComputeStars(0.5f, 0.5f, 0.5f));
            var created = ScoreResult.Create(1.2f, 0.9f, 0.88f);
            Assert.AreEqual(1f, created.Symmetry, "Wartosci ograniczone do 0..1");
            Assert.AreEqual(3, created.Stars);
        }

        [Test]
        public void Palette_LoadsTwelveColorsAndFourTools()
        {
            var palette = Palette.FromJson(TestData.Read("palette.json"));
            Assert.AreEqual(12, palette.Colors.Length);
            Assert.AreEqual(4, palette.Tools.Length);
            Assert.AreEqual(3, palette.PaintTools.Length);
            Assert.AreEqual(ToolType.Petla, palette.Tools[0]);
            Assert.AreEqual(ToolType.Rylec, palette.Tools[1]);
            Assert.AreEqual(ToolType.Gladzik, palette.Tools[2]);
            Assert.AreEqual(ToolType.Waleczek, palette.Tools[3]);
            Assert.AreEqual(palette.Colors[0], palette.ColorAt(0));
            Assert.AreEqual(palette.Colors[0], palette.ColorAt(12), "Indeks koloru zawija sie po 12");
            Assert.AreEqual(palette.Colors[11], palette.ColorAt(-1));
        }

        [Test]
        public void TaskCatalog_LoadsFourTasks_WithRequirementsFromDocumentation()
        {
            var catalog = TaskCatalog.FromJson(TestData.Read("patterns.json"));
            Assert.AreEqual(4, catalog.Patterns.Count);
            for (int i = 1; i <= 4; i++)
            {
                var p = catalog.Get(i);
                Assert.AreEqual(i, p.Number);
                Assert.AreEqual(24f, p.MinHeightCm);
                Assert.AreEqual(28f, p.MaxHeightCm);
                Assert.AreEqual(6f, p.MinWallMm);
                Assert.AreEqual(12f, p.MaxWallMm);
                Assert.AreEqual(85f, p.MinSymmetryPercent);
                Assert.IsNotEmpty(p.Profile);
                Assert.IsNotEmpty(p.Name);
            }
            Assert.IsFalse(catalog.Get(1).FreeMode);
            Assert.IsTrue(catalog.Get(4).FreeMode);
            Assert.AreEqual(1, catalog.Get(4).RequiredDecorations);
            Assert.AreSame(catalog.Get(1), catalog.Get(5), "Po 4 zadaniach katalog zawija do 1");
        }

        [Test]
        public void Localization_LoadsPolishStrings_AndFallsBackToKey()
        {
            var loc = new LocalizationService();
            loc.LoadFromJson(TestData.Read("localization_pl.json"), "pl");
            Assert.AreEqual("Glinianka VR", loc.Get("app.title"));
            Assert.IsTrue(loc.Has("s6.title"));
            Assert.AreEqual("nieznany.klucz", loc.Get("nieznany.klucz"));
            Assert.Throws<FormatException>(() => loc.LoadFromJson("{\"en\":{}}", "pl"));
            Assert.Greater(loc.Count, 100);
        }

        [Test]
        public void StateIdRules_MatchEtap2()
        {
            for (int i = 6; i <= 11; i++) Assert.IsTrue(StateIdRules.IsGameplay((StateId)i));
            Assert.IsFalse(StateIdRules.IsGameplay(StateId.S5));
            Assert.IsFalse(StateIdRules.IsGameplay(StateId.S12));
            Assert.IsTrue(StateIdRules.IsOverlay(StateId.S13));
            Assert.IsTrue(StateIdRules.IsOverlay(StateId.S14));
            Assert.IsFalse(StateIdRules.IsOverlay(StateId.S15));
            for (int i = 6; i <= 8; i++) Assert.IsTrue(StateIdRules.IsForming((StateId)i));
            Assert.IsFalse(StateIdRules.IsForming(StateId.S9));
            Assert.IsTrue(StateIdRules.CanPause(StateId.S5));
            Assert.IsTrue(StateIdRules.CanPause(StateId.S11));
            Assert.IsFalse(StateIdRules.CanPause(StateId.S12));
        }

        [Test]
        public void SceneFlow_MapsThreeLocations_AndPlaysAnimations()
        {
            var loader = new RecordingSceneLoader();
            var flow = new SceneFlow(loader);
            Assert.AreEqual("Pracownia", flow.SceneName(Location.Pracownia));
            Assert.AreEqual("Piecownia", flow.SceneName(Location.Piecownia));
            Assert.AreEqual("StanowiskoMalarskie", flow.SceneName(Location.StanowiskoMalarskie));

            int changes = 0;
            string? lastAnim = null;
            flow.LocationChanged += (_, __) => changes++;
            flow.TransitionRequested += a => lastAnim = a;

            flow.Go(Location.Pracownia);
            flow.Go(Location.Pracownia); // ponowne wejscie nie laduje sceny
            flow.Go(Location.Piecownia);
            flow.PlayTransition(SceneFlow.AnimDoors);
            CollectionAssert.AreEqual(new[] { "Pracownia", "Piecownia" }, loader.Loaded);
            Assert.AreEqual(2, changes);
            Assert.AreEqual(Location.Piecownia, flow.Current);
            Assert.AreEqual(SceneFlow.AnimDoors, lastAnim);
            Assert.Throws<ArgumentException>(() => flow.PlayTransition(""));
        }
    }
}
