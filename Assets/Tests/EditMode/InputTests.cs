#nullable enable
using System.Collections.Generic;
using Glinianka.Input;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class InputTests
    {
        private sealed class ScriptedProvider : IInputFrameProvider
        {
            public InputFrame Frame;
            public InputFrame ReadFrame(float deltaTime) => Frame;
        }

        private static InputFrame WithA(bool pressed) => new InputFrame { A = pressed };
        private static InputFrame WithB(bool pressed) => new InputFrame { B = pressed };

        [Test]
        public void ActionMap_TapAndHoldBindings_FollowEtap2Tables()
        {
            var map = ActionMap.CreateDefault();

            // S10: A tylko przytrzymane (start wypalu), B brak akcji, Menu pauza
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.A, StateId.S10));
            Assert.AreEqual(GameAction.HoldConfirm, map.ResolveHold(InputButton.A, StateId.S10));
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.B, StateId.S10));
            Assert.AreEqual(GameAction.Menu, map.Resolve(InputButton.Menu, StateId.S10));

            // S4: A dalej, Y powtorz, B (2 s) pomin
            Assert.AreEqual(GameAction.Confirm, map.Resolve(InputButton.A, StateId.S4));
            Assert.AreEqual(GameAction.HoldBack, map.ResolveHold(InputButton.B, StateId.S4));
            Assert.AreEqual(GameAction.Help, map.Resolve(InputButton.Y, StateId.S4));

            // S6-S8: A potwierdz, X cofnij, Y prowadnice, B checkpoint (hold), Menu pauza, Y (2 s) recenter
            foreach (var s in new[] { StateId.S6, StateId.S7, StateId.S8 })
            {
                Assert.AreEqual(GameAction.Confirm, map.Resolve(InputButton.A, s));
                Assert.AreEqual(GameAction.Undo, map.Resolve(InputButton.X, s));
                Assert.AreEqual(GameAction.Help, map.Resolve(InputButton.Y, s));
                Assert.AreEqual(GameAction.Back, map.Resolve(InputButton.B, s));
                Assert.AreEqual(GameAction.HoldBack, map.ResolveHold(InputButton.B, s));
                Assert.AreEqual(GameAction.HoldHelp, map.ResolveHold(InputButton.Y, s));
                Assert.AreEqual(GameAction.Menu, map.Resolve(InputButton.Menu, s));
            }

            // S11: A zakoncz, X cofnij, Y szablon/pokrycie, Menu pauza, Y (2 s) recenter
            Assert.AreEqual(GameAction.Confirm, map.Resolve(InputButton.A, StateId.S11));
            Assert.AreEqual(GameAction.Undo, map.Resolve(InputButton.X, StateId.S11));
            Assert.AreEqual(GameAction.HoldHelp, map.ResolveHold(InputButton.Y, StateId.S11));

            // S13/S14/S15: B i Menu
            Assert.AreEqual(GameAction.Back, map.Resolve(InputButton.B, StateId.S13));
            Assert.AreEqual(GameAction.Menu, map.Resolve(InputButton.Menu, StateId.S13));
            Assert.AreEqual(GameAction.Menu, map.Resolve(InputButton.Menu, StateId.S14));
            Assert.AreEqual(GameAction.Back, map.Resolve(InputButton.B, StateId.S15));

            // Niewymienione przyciski nie maja akcji
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.X, StateId.S1));
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.Y, StateId.S1));
            Assert.AreEqual(GameAction.Confirm, map.Resolve(InputButton.A, StateId.S12), "S12: A wybor");
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.X, StateId.S12));
            Assert.AreEqual(GameAction.None, map.Resolve(InputButton.Menu, StateId.S3));

            // LS nawigacja tylko w stanach menu/list
            Assert.IsTrue(map.SupportsNavigation(StateId.S3));
            Assert.IsTrue(map.SupportsNavigation(StateId.S15));
            Assert.IsFalse(map.SupportsNavigation(StateId.S6));
            Assert.IsFalse(map.SupportsNavigation(StateId.S11));
        }

        [Test]
        public void HoldDetector_DefaultThresholds_AreTwoSeconds()
        {
            var hold = new HoldDetector();
            Assert.AreEqual(2f, hold.ThresholdSeconds(InputButton.A));
            Assert.AreEqual(2f, hold.ThresholdSeconds(InputButton.B));
            Assert.AreEqual(2f, hold.ThresholdSeconds(InputButton.Y));
            Assert.AreEqual(0f, hold.ThresholdSeconds(InputButton.X));
        }

        [Test]
        public void HoldDetector_FiresOncePerPress()
        {
            var hold = new HoldDetector();
            var fired = new List<InputButton>();
            hold.OnHold += b => fired.Add(b);

            hold.Update(InputButton.A, 1.9f);
            CollectionAssert.IsEmpty(fired);
            hold.Update(InputButton.A, 0.2f);
            CollectionAssert.AreEqual(new[] { InputButton.A }, fired);
            hold.Update(InputButton.A, 5f);
            Assert.AreEqual(1, fired.Count, "OnHold tylko raz do puszczenia przycisku");

            hold.Update(InputButton.X, 10f);
            Assert.AreEqual(1, fired.Count, "X nie ma progu przytrzymania");

            hold.Cancel(InputButton.A);
            hold.Update(InputButton.A, 2.01f);
            Assert.AreEqual(2, fired.Count, "Po puszczeniu i ponownym przytrzymaniu znowu dziala");
        }

        [Test]
        public void InputRouter_TapA_InS1_RaisesConfirm()
        {
            var provider = new ScriptedProvider();
            var router = new InputRouter(provider);
            var actions = new List<GameAction>();
            router.OnAction += a => actions.Add(a);

            router.SetContext(StateId.S1);
            provider.Frame = WithA(true);
            router.Poll(0.016f);
            provider.Frame = WithA(true);
            router.Poll(0.016f);
            provider.Frame = WithA(false);
            router.Poll(0.016f);
            provider.Frame = WithA(true);
            router.Poll(0.016f);

            CollectionAssert.AreEqual(new[] { GameAction.Confirm, GameAction.Confirm }, actions);
        }

        [Test]
        public void InputRouter_HoldA_2s_InS10_RaisesHoldConfirmOnce()
        {
            var provider = new ScriptedProvider { Frame = WithA(true) };
            var router = new InputRouter(provider);
            var actions = new List<GameAction>();
            router.OnAction += a => actions.Add(a);
            router.SetContext(StateId.S10);

            for (int i = 0; i < 7; i++) router.Poll(0.25f); // 1.75 s
            CollectionAssert.IsEmpty(actions);
            router.Poll(0.25f); // 2.0 s
            CollectionAssert.AreEqual(new[] { GameAction.HoldConfirm }, actions);
            for (int i = 0; i < 10; i++) router.Poll(0.25f);
            Assert.AreEqual(1, actions.Count, "Bez puszczenia A nie ma drugiego HoldConfirm");
        }

        [Test]
        public void InputRouter_SetContext_ResetsHeldButtons()
        {
            var provider = new ScriptedProvider { Frame = WithA(true) };
            var router = new InputRouter(provider);
            var actions = new List<GameAction>();
            router.OnAction += a => actions.Add(a);
            router.SetContext(StateId.S10);
            for (int i = 0; i < 6; i++) router.Poll(0.25f); // 1.5 s
            router.SetContext(StateId.S10); // zmiana kontekstu zeruje licznik
            for (int i = 0; i < 6; i++) router.Poll(0.25f);
            CollectionAssert.IsEmpty(actions);
            router.Poll(0.25f);
            router.Poll(0.25f);
            CollectionAssert.AreEqual(new[] { GameAction.HoldConfirm }, actions);
        }

        [Test]
        public void InputRouter_Navigation_OnLeftStickEdges_OnlyInNavStates()
        {
            var provider = new ScriptedProvider();
            var router = new InputRouter(provider);
            var actions = new List<GameAction>();
            router.OnAction += a => actions.Add(a);

            router.SetContext(StateId.S3);
            provider.Frame = new InputFrame { LeftStick = new StickVector(0f, 1f) };
            router.Poll(0.016f);
            router.Poll(0.016f); // przytrzymanie nie powtarza
            provider.Frame = new InputFrame { LeftStick = new StickVector(0f, 0f) };
            router.Poll(0.016f);
            provider.Frame = new InputFrame { LeftStick = new StickVector(0f, -1f) };
            router.Poll(0.016f);
            CollectionAssert.AreEqual(new[] { GameAction.NavigateUp, GameAction.NavigateDown }, actions);

            actions.Clear();
            router.SetContext(StateId.S6); // w formowaniu LS obraca kolem, nie nawiguje
            provider.Frame = new InputFrame { LeftStick = new StickVector(0f, 1f) };
            router.Poll(0.016f);
            CollectionAssert.IsEmpty(actions);
        }

        [Test]
        public void InputRouter_SameButton_MapsDifferentlyPerState()
        {
            var provider = new ScriptedProvider();
            var router = new InputRouter(provider);
            var actions = new List<GameAction>();
            router.OnAction += a => actions.Add(a);

            router.SetContext(StateId.S1);
            provider.Frame = new InputFrame { Y = true };
            router.Poll(0.016f);
            CollectionAssert.IsEmpty(actions, "Y w S1 nie ma akcji");

            router.SetContext(StateId.S3);
            provider.Frame = new InputFrame { Y = false };
            router.Poll(0.016f);
            provider.Frame = new InputFrame { Y = true };
            router.Poll(0.016f);
            CollectionAssert.AreEqual(new[] { GameAction.Help }, actions);
        }

        [Test]
        public void InputRouter_ExposesPoseAndLastFrame()
        {
            var provider = new ScriptedProvider
            {
                Frame = new InputFrame
                {
                    RT = 0.75f,
                    RightPose = new ControllerPose(new Vec3(0.1f, 1.2f, -0.3f), Quat.Identity)
                }
            };
            var router = new InputRouter(provider);
            InputFrame frame = router.Poll(0.016f);
            Assert.AreEqual(0.75f, frame.RT);
            Assert.AreEqual(0.1f, router.Pose.Position.X);
            Assert.AreEqual(1.2f, router.LastFrame.RightPose.Position.Y);
        }
    }
}
