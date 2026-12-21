#nullable enable
using System;
using System.Linq;
using Glinianka.Core;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class TransitionTableTests
    {
        private TransitionTable _table = null!;

        [SetUp]
        public void SetUp()
        {
            _table = new TransitionTable();
            _table.LoadFromJson(TestData.Read("transitions.json"));
        }

        [Test]
        public void LoadFromJson_ContainsAllDocumentedRulesP01ToP28()
        {
            var ids = _table.Rules.Select(r => r.Id).ToList();
            for (int i = 1; i <= 28; i++)
            {
                string id = "P" + i.ToString("00");
                CollectionAssert.Contains(ids, id, "Brak reguly " + id);
            }
            Assert.AreEqual(28, ids.Count(id => id.StartsWith("P")), "Tabela 1 Etapu II ma dokladnie 28 przejsc");
        }

        [Test]
        public void EveryRule_HasEffectAndValidEvent()
        {
            foreach (var rule in _table.Rules)
            {
                Assert.AreNotEqual(GameEvent.None, rule.Event, rule.Id);
                Assert.IsNotEmpty(rule.Effect, rule.Id);
                Assert.IsNotEmpty(rule.From, rule.Id);
            }
        }

        [TestCase(StateId.S1, GameEvent.XrInitCompleted, StateId.S2, "P01")]
        [TestCase(StateId.S2, GameEvent.DevicesConnected, StateId.S3, "P03")]
        [TestCase(StateId.S3, GameEvent.TutorialSelected, StateId.S4, "P04")]
        [TestCase(StateId.S4, GameEvent.TutorialCompleted, StateId.S3, "P05")]
        [TestCase(StateId.S3, GameEvent.NewSessionSelected, StateId.S5, "P06")]
        [TestCase(StateId.S3, GameEvent.QuitSelected, StateId.S15, "P08")]
        [TestCase(StateId.S5, GameEvent.StartSelected, StateId.S6, "P10")]
        [TestCase(StateId.S6, GameEvent.Centered, StateId.S7, "P11")]
        [TestCase(StateId.S7, GameEvent.ShapeAccepted, StateId.S8, "P12")]
        [TestCase(StateId.S8, GameEvent.DecorationAccepted, StateId.S9, "P13")]
        [TestCase(StateId.S9, GameEvent.TransferFinished, StateId.S10, "P16")]
        [TestCase(StateId.S10, GameEvent.FiringFinished, StateId.S11, "P17")]
        [TestCase(StateId.S11, GameEvent.PaintingAccepted, StateId.S12, "P19")]
        [TestCase(StateId.S12, GameEvent.NewSessionSelected, StateId.S5, "P20")]
        [TestCase(StateId.S12, GameEvent.MainMenuSelected, StateId.S3, "P21")]
        [TestCase(StateId.S12, GameEvent.QuitSelected, StateId.S15, "P22")]
        [TestCase(StateId.S13, GameEvent.SaveAndExit, StateId.S3, "P24")]
        [TestCase(StateId.S5, GameEvent.BackToMenu, StateId.S3, "UI-01")]
        public void Resolve_StateTargets(StateId from, GameEvent ev, StateId expected, string expectedId)
        {
            var rule = _table.Find(from, ev);
            Assert.NotNull(rule);
            Assert.AreEqual(expectedId, rule!.Id);
            Assert.AreEqual(expected, _table.Resolve(from, ev));
        }

        [Test]
        public void Resolve_Self_P02()
        {
            var rule = _table.Find(StateId.S2, GameEvent.PairingRetry);
            Assert.NotNull(rule);
            Assert.AreEqual("P02", rule!.Id);
            Assert.AreEqual(TargetKind.Self, rule.Target.Kind);
            Assert.AreEqual(StateId.S2, _table.Resolve(StateId.S2, GameEvent.PairingRetry));
        }

        [Test]
        public void Resolve_End_P09()
        {
            var rule = _table.Find(StateId.S15, GameEvent.Confirmed);
            Assert.NotNull(rule);
            Assert.AreEqual("P09", rule!.Id);
            Assert.AreEqual(StateId.End, _table.Resolve(StateId.S15, GameEvent.Confirmed));
        }

        [Test]
        public void Resolve_Checkpoint_P07_NeedsContext()
        {
            var rule = _table.Find(StateId.S3, GameEvent.ContinueSelected);
            Assert.AreEqual("P07", rule!.Id);
            Assert.AreEqual(TargetKind.Checkpoint, rule.Target.Kind);
            Assert.IsFalse(_table.TryResolve(StateId.S3, GameEvent.ContinueSelected, TransitionContext.Empty, out _));
            var ctx = new TransitionContext { Checkpoint = StateId.S8 };
            Assert.AreEqual(StateId.S8, _table.Resolve(StateId.S3, GameEvent.ContinueSelected, ctx));
        }

        [Test]
        public void Resolve_Previous_P23_P26_P28_UseReturnTo()
        {
            Assert.AreEqual("P23", _table.Find(StateId.S13, GameEvent.ResumeSelected)!.Id);
            Assert.AreEqual("P26", _table.Find(StateId.S14, GameEvent.ConnectionRestored)!.Id);
            Assert.AreEqual("P28", _table.Find(StateId.S15, GameEvent.QuitDeclined)!.Id);

            Assert.AreEqual(StateId.S9, _table.Resolve(StateId.S13, GameEvent.ResumeSelected, new TransitionContext { ReturnTo = StateId.S9 }));
            Assert.AreEqual(StateId.S6, _table.Resolve(StateId.S14, GameEvent.ConnectionRestored, new TransitionContext { ReturnTo = StateId.S6 }));
            Assert.AreEqual(StateId.S12, _table.Resolve(StateId.S15, GameEvent.QuitDeclined, new TransitionContext { ReturnTo = StateId.S12 }));
            Assert.AreEqual(StateId.S3, _table.Resolve(StateId.S15, GameEvent.QuitDeclined, new TransitionContext { ReturnTo = StateId.S3 }));
        }

        [Test]
        public void Resolve_PreviousCheckpoint_P14()
        {
            Assert.AreEqual("P14", _table.Find(StateId.S6, GameEvent.RestoreCheckpoint)!.Id);
            Assert.AreEqual(TargetKind.PreviousCheckpoint, _table.Find(StateId.S7, GameEvent.RestoreCheckpoint)!.Target.Kind);
            Assert.AreEqual(StateId.S6, TransitionTable.PreviousCheckpointFor(StateId.S6));
            Assert.AreEqual(StateId.S6, TransitionTable.PreviousCheckpointFor(StateId.S7));
            Assert.AreEqual(StateId.S7, TransitionTable.PreviousCheckpointFor(StateId.S8));

            var ctx = new TransitionContext { PreviousCheckpoint = TransitionTable.PreviousCheckpointFor(StateId.S8) };
            Assert.AreEqual(StateId.S7, _table.Resolve(StateId.S8, GameEvent.RestoreCheckpoint, ctx));
        }

        [Test]
        public void Resolve_PauseOverlayTargets_P15_P18_P25()
        {
            foreach (var s in new[] { StateId.S5, StateId.S6, StateId.S7, StateId.S8, StateId.S9, StateId.S11 })
            {
                var rule = _table.Find(s, GameEvent.MenuPressed);
                Assert.NotNull(rule, s.ToString());
                Assert.AreEqual(StateId.S13, _table.Resolve(s, GameEvent.MenuPressed));
            }
            var p18 = _table.Find(StateId.S10, GameEvent.MenuPressed);
            Assert.AreEqual("P18", p18!.Id);
            Assert.AreEqual(StateId.S13, _table.Resolve(StateId.S10, GameEvent.MenuPressed));

            for (int i = 6; i <= 11; i++)
            {
                var s = (StateId)i;
                var rule = _table.Find(s, GameEvent.ConnectionLost);
                Assert.AreEqual("P25", rule!.Id, s.ToString());
                Assert.AreEqual(StateId.S14, _table.Resolve(s, GameEvent.ConnectionLost));
            }
        }

        [Test]
        public void Resolve_P27_GoesFromLostToPause()
        {
            var rule = _table.Find(StateId.S14, GameEvent.ControllersLostTimeout);
            Assert.AreEqual("P27", rule!.Id);
            Assert.AreEqual(StateId.S13, _table.Resolve(StateId.S14, GameEvent.ControllersLostTimeout));
        }

        [Test]
        public void Find_ReturnsNull_ForUnmappedPairs()
        {
            Assert.IsNull(_table.Find(StateId.S1, GameEvent.MenuPressed));
            Assert.IsNull(_table.Find(StateId.S6, GameEvent.FiringFinished));
            Assert.IsNull(_table.Find(StateId.S5, GameEvent.ContinueSelected), "P07 dotyczy tylko S3");
            Assert.IsNull(_table.Find(StateId.S12, GameEvent.MenuPressed));
            Assert.IsNull(_table.Find(StateId.S14, GameEvent.MenuPressed));
        }

        [Test]
        public void LoadFromJson_RejectsUnknownEvent()
        {
            const string json = "{ \"transitions\": [ { \"id\": \"X01\", \"from\": [\"S1\"], \"event\": \"NoSuchEvent\", \"target\": \"S2\" } ] }";
            Assert.Throws<FormatException>(() => new TransitionTable().LoadFromJson(json));
        }

        [Test]
        public void LoadFromJson_RejectsAmbiguousRules()
        {
            const string json = "{ \"transitions\": [ " +
                                "{ \"id\": \"A1\", \"from\": [\"S6\"], \"event\": \"MenuPressed\", \"target\": \"S13\" }, " +
                                "{ \"id\": \"A2\", \"from\": [\"S6\"], \"event\": \"MenuPressed\", \"target\": \"S13\" } ] }";
            Assert.Throws<FormatException>(() => new TransitionTable().LoadFromJson(json));
        }

        [Test]
        public void LoadFromJson_RejectsDuplicateIds()
        {
            const string json = "{ \"transitions\": [ " +
                                "{ \"id\": \"P01\", \"from\": [\"S1\"], \"event\": \"XrInitCompleted\", \"target\": \"S2\" }, " +
                                "{ \"id\": \"P01\", \"from\": [\"S2\"], \"event\": \"PairingRetry\", \"target\": \"self\" } ] }";
            Assert.Throws<FormatException>(() => new TransitionTable().LoadFromJson(json));
        }
    }
}
