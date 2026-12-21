#nullable enable
using System;
using Glinianka.Link;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class LinkTests
    {
        [Test]
        public void PairingService_GeneratesFourDigitCode_AndValidatesIt()
        {
            var pairing = new PairingService(randomSeed: 42);
            string code = pairing.NewCode();
            Assert.AreEqual(4, code.Length);
            StringAssert.IsMatch("^[0-9]{4}$", code);
            Assert.IsTrue(pairing.IsCodeValid);
            Assert.IsTrue(pairing.Validate(code));
            string wrong = ((int.Parse(code) + 1) % 10000).ToString("D4");
            Assert.IsFalse(pairing.Validate(wrong));
            Assert.IsFalse(pairing.Validate(null));
            Assert.IsFalse(pairing.Validate(""));
        }

        [Test]
        public void PairingService_CodeExpiresAfter5Minutes()
        {
            var pairing = new PairingService(randomSeed: 7);
            string code = pairing.NewCode();
            pairing.Tick(299f);
            Assert.IsTrue(pairing.IsCodeValid);
            Assert.IsTrue(pairing.Validate(code));
            Assert.That(pairing.SecondsLeft, Is.EqualTo(1f).Within(0.01f));

            pairing.Tick(2f);
            Assert.IsFalse(pairing.IsCodeValid, "Kod wazny 5 minut");
            Assert.AreEqual(0f, pairing.SecondsLeft);
            Assert.IsFalse(pairing.Validate(code));

            pairing.StartAdvertising(); // po wygasnieciu nowy kod
            Assert.IsTrue(pairing.IsCodeValid);
            Assert.That(pairing.SecondsLeft, Is.EqualTo(300f).Within(0.01f));
        }

        [Test]
        public void PairingService_StartAdvertising_KeepsValidCode()
        {
            var pairing = new PairingService(randomSeed: 5);
            string code = pairing.NewCode();
            pairing.Tick(10f);
            pairing.StartAdvertising();
            Assert.AreEqual(code, pairing.Code);
            Assert.That(pairing.SecondsLeft, Is.EqualTo(290f).Within(0.01f));
        }

        [Test]
        public void TutorialController_SixSteps_NextRepeatSkip()
        {
            var tutorial = new TutorialController();
            Assert.AreEqual(6, tutorial.TotalSteps);
            Assert.AreEqual(0, tutorial.StepIndex);
            Assert.IsFalse(tutorial.IsFinished);

            tutorial.Repeat();
            Assert.AreEqual(0, tutorial.StepIndex);

            for (int i = 1; i <= 5; i++)
            {
                tutorial.Next();
                Assert.AreEqual(i, tutorial.StepIndex);
                Assert.IsFalse(tutorial.IsFinished);
            }
            tutorial.Next();
            Assert.AreEqual(6, tutorial.StepIndex);
            Assert.IsTrue(tutorial.IsFinished);
            tutorial.Next();
            Assert.AreEqual(6, tutorial.StepIndex, "Po ostatnim kroku index nie rosnie");

            tutorial.Restart();
            Assert.AreEqual(0, tutorial.StepIndex);
            tutorial.Skip();
            Assert.IsTrue(tutorial.IsFinished);
        }

        [Test]
        public void ConnectionMonitor_PhoneLostAfter5Seconds()
        {
            var monitor = new ConnectionMonitor();
            int lost = 0, restored = 0;
            monitor.ConnectionLost += () => lost++;
            monitor.ConnectionRestored += () => restored++;

            for (int i = 0; i < 10; i++)
            {
                monitor.NotifyPhonePing();
                monitor.NotifyControllerSignal();
                monitor.Tick(0.5f);
            }
            Assert.AreEqual(0, lost);

            for (int i = 0; i < 11; i++) // telefon milczy, kontrolery nadaja
            {
                monitor.NotifyControllerSignal();
                monitor.Tick(0.5f);
            }
            Assert.AreEqual(1, lost);
            Assert.IsTrue(monitor.IsLost);

            monitor.NotifyPhonePing();
            monitor.NotifyControllerSignal();
            monitor.Tick(0.1f);
            Assert.AreEqual(1, restored);
            Assert.IsFalse(monitor.IsLost);
        }

        [Test]
        public void ConnectionMonitor_ControllersLostAfter2Seconds()
        {
            var monitor = new ConnectionMonitor();
            int lost = 0;
            monitor.ConnectionLost += () => lost++;

            monitor.NotifyPhonePing();
            monitor.NotifyControllerSignal();
            monitor.Tick(0.5f);
            Assert.AreEqual(0, lost);
            for (int i = 0; i < 4; i++) // kontrolery milcza, telefon pinguje
            {
                monitor.NotifyPhonePing();
                monitor.Tick(0.5f);
            }
            Assert.AreEqual(1, lost);
            Assert.IsTrue(monitor.IsLost);
        }

        [Test]
        public void ConnectionMonitor_AutoReconnect_10RetriesEvery3Seconds_ThenTimeout30s()
        {
            var monitor = new ConnectionMonitor();
            int timeouts = 0;
            monitor.ControllersLostTimeout += () => timeouts++;

            for (int i = 0; i < 8; i++) // kontrolery znikaja (4 s), telefon pinguje
            {
                monitor.NotifyPhonePing();
                monitor.Tick(0.5f);
            }
            Assert.IsTrue(monitor.IsLost);
            Assert.AreEqual(0, timeouts);

            for (int i = 0; i < 68; i++) // kolejne 34 s
            {
                monitor.NotifyPhonePing();
                monitor.Tick(0.5f);
            }
            Assert.AreEqual(1, timeouts, "P27: brak kontrolerow > 30 s");
            Assert.AreEqual(10, monitor.RetryCount, "auto-reconnect: 10 prob");
            Assert.IsTrue(monitor.IsLost);
        }

        [Test]
        public void LinkStub_AutoConnectsControllersAndPhone()
        {
            var link = new LinkStub(randomSeed: 7);
            int connected = 0;
            link.DevicesConnected += () => connected++;

            link.StartPairing();
            Assert.AreEqual(4, link.PairingCode.Length);
            for (int i = 0; i < 45; i++) link.Tick(0.1f); // 4.5 s
            Assert.AreEqual(1, connected);
            Assert.IsTrue(link.ControllersConnected);
            Assert.IsTrue(link.PhoneConnected);
            Assert.IsTrue(link.HasSavedConfig == false);

            link.Tick(1f);
            Assert.AreEqual(1, connected, "DevicesConnected tylko raz");
        }

        [Test]
        public void LinkStub_TicksBeforeStartPairing_DoNotRaiseDevicesConnected()
        {
            // Regresja ze smoke-testu: ticki w S1 nie moga podlaczyc urzadzen przed wejsciem w S2.
            var link = new LinkStub(randomSeed: 7) { ControllersConnectDelay = 0.05f, PhoneConnectDelay = 0.1f };
            int connected = 0;
            link.DevicesConnected += () => connected++;

            for (int i = 0; i < 30; i++) link.Tick(0.1f); // 3 s przed StartPairing (stan S1)
            Assert.AreEqual(0, connected, "Parowanie nie startuje przed StartPairing");
            Assert.IsFalse(link.ControllersConnected);
            Assert.IsFalse(link.PhoneConnected);

            link.StartPairing();
            for (int i = 0; i < 5; i++) link.Tick(0.05f);
            Assert.AreEqual(1, connected, "Po StartPairing urzadzenia lacza sie i P03 moze zadzialac");
            Assert.IsTrue(link.ControllersConnected);
            Assert.IsTrue(link.PhoneConnected);
            Assert.IsTrue(link.PairingCodeSecondsLeft > 0f);
        }

        [Test]
        public void LinkStub_PairingTimeout20s_RaisesPairingFailedOncePerCycle()
        {
            var link = new LinkStub(randomSeed: 7) { AutoConnectPhone = false, ControllersConnectDelay = 0.2f };
            int failed = 0;
            link.PairingFailed += () => failed++;

            link.StartPairing();
            for (int i = 0; i < 195; i++) link.Tick(0.1f); // 19.5 s
            Assert.AreEqual(0, failed);
            for (int i = 0; i < 20; i++) link.Tick(0.1f); // 21.5 s
            Assert.AreEqual(1, failed);

            link.RetryPairing();
            for (int i = 0; i < 195; i++) link.Tick(0.1f);
            Assert.AreEqual(1, failed, "Po ponowieniu licznik czasu startuje od nowa");
        }

        [Test]
        public void LinkStub_ContinueWithoutPhone_NeedsSavedConfig()
        {
            var link = new LinkStub();
            int connected = 0;
            link.DevicesConnected += () => connected++;
            Assert.IsFalse(link.ContinueWithoutPhone());
            Assert.AreEqual(0, connected);

            var saved = new ToolConfig { Tool = ToolType.Pedzel, Size = 0.6f, Color = 5, Pattern = 1 };
            var link2 = new LinkStub(savedConfig: saved);
            int connected2 = 0;
            link2.DevicesConnected += () => connected2++;
            Assert.IsTrue(link2.HasSavedConfig);
            Assert.IsTrue(link2.ContinueWithoutPhone());
            Assert.AreEqual(1, connected2);
            Assert.AreEqual(saved, link2.CurrentConfig);
            Assert.IsFalse(link2.PhoneConnected);
        }

        [Test]
        public void LinkStub_PhoneConfig_UpdatesCurrentConfig()
        {
            var link = new LinkStub(randomSeed: 3);
            link.StartPairing();
            for (int i = 0; i < 45; i++) link.Tick(0.1f);
            var config = new ToolConfig { Tool = ToolType.Gabka, Size = 0.4f, Color = 9, Pattern = 2 };
            link.SimulatePhoneConfig(config);
            Assert.AreEqual(config, link.CurrentConfig);
            Assert.AreEqual(config, link.Phone.LastConfig);
        }

        [Test]
        public void LinkStub_ConnectionMonitor_ReportsLostAndRestored()
        {
            var link = new LinkStub(randomSeed: 1);
            for (int i = 0; i < 45; i++) link.Tick(0.1f);
            link.SuppressSignals = true;
            int lost = 0, restored = 0;
            link.ConnectionLost += () => lost++;
            link.ConnectionRestored += () => restored++;

            for (int i = 0; i < 60; i++) // 6 s bez PING telefonu, kontrolery nadaja
            {
                link.Monitor.NotifyControllerSignal();
                link.Monitor.Tick(0.1f);
            }
            Assert.AreEqual(1, lost);

            link.Monitor.NotifyPhonePing();
            link.Monitor.NotifyControllerSignal();
            link.Monitor.Tick(0.1f);
            Assert.AreEqual(1, restored);
        }

        [Test]
        public void CompanionApp_SendsConfigMessage()
        {
            var app = new CompanionApp();
            Assert.IsTrue(app.Connect("192.168.1.10", "1234"));
            Assert.AreEqual(PhoneScreen.P3, app.CurrentScreen);
            app.ShowScreen(PhoneScreen.P6);
            app.SetConfig(new ToolConfig { Tool = ToolType.Pedzel, Color = 4 });
            ProtocolMessage msg = app.SendConfig();
            Assert.AreEqual(ProtocolMessageType.CONFIG, msg.Type);
            Assert.AreEqual(1, msg.Seq);
            var parsed = ProtocolMessage.Parse(msg.Serialize());
            ToolConfig? cfg = parsed.TryReadConfig();
            Assert.NotNull(cfg);
            Assert.AreEqual(4, cfg!.Color);
            Assert.AreEqual(ToolType.Pedzel, cfg.Tool);
            app.Disconnect();
            Assert.AreEqual(PhoneScreen.P8, app.CurrentScreen);
        }
    }
}
