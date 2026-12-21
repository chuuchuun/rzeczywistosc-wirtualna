#nullable enable
using System;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Input
{
    /// <summary>
    /// Modul Input: InputRouter (Etap III, rysunek 3).
    /// - device: OVRInput (tu: IInputFrameProvider), - map: ActionMap, - pose: ControllerPose.
    /// + Poll(): InputFrame - odczyt kontrolerow w kazdej klatce i zamiana przyciskow na akcje
    ///   zalezne od stanu (SetContext), + SetContext(stateId), + event OnAction.
    /// </summary>
    public sealed class InputRouter : IInputSource
    {
        private const float StickDeadzone = 0.6f;

        private readonly IInputFrameProvider _device;
        private readonly ActionMap _map;
        private readonly HoldDetector _hold;

        private StateId _context = StateId.S1;
        private InputFrame _previous;
        private bool _hasPrevious;
        private bool _navUpActive;
        private bool _navDownActive;
        private float _lastDeltaTime = 1f / 60f;

        /// <summary>- pose: ControllerPose (pozycja i orientacja prawego kontrolera, 6DoF).</summary>
        public ControllerPose Pose => LastFrame.RightPose;
        public InputFrame LastFrame { get; private set; }
        public StateId Context => _context;
        public ActionMap Map => _map;
        public HoldDetector Hold => _hold;

        /// <summary>+ event OnAction</summary>
        public event Action<GameAction>? OnAction;

        public InputRouter(IInputFrameProvider device, ActionMap? map = null, HoldDetector? hold = null)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _map = map ?? ActionMap.CreateDefault();
            _hold = hold ?? new HoldDetector();
            _hold.OnHold += OnHold;
        }

        /// <summary>+ SetContext(stateId): mapa akcji i progi przytrzyman dla biezacego stanu.</summary>
        public void SetContext(StateId stateId)
        {
            _context = stateId;
            _hold.Reset();
            _hasPrevious = false;
            _navUpActive = false;
            _navDownActive = false;
        }

        /// <summary>+ Poll(): odczyt klatki, wykrycie nacisniec, przytrzyman i nawigacji LS.</summary>
        public InputFrame Poll() => Poll(_lastDeltaTime);

        public InputFrame Poll(float deltaTime)
        {
            if (deltaTime < 0f) deltaTime = 0f;
            _lastDeltaTime = deltaTime > 0f ? deltaTime : 1f / 60f;

            InputFrame frame = _device.ReadFrame(_lastDeltaTime);
            LastFrame = frame;

            PollButton(frame, InputButton.A);
            PollButton(frame, InputButton.B);
            PollButton(frame, InputButton.X);
            PollButton(frame, InputButton.Y);
            PollButton(frame, InputButton.Menu);
            PollNavigation(frame);

            _previous = frame;
            _hasPrevious = true;
            return frame;
        }

        private void PollButton(InputFrame frame, InputButton button)
        {
            bool pressed = frame.IsPressed(button);
            bool wasPressed = _hasPrevious && _previous.IsPressed(button);

            if (pressed)
            {
                if (!wasPressed)
                {
                    GameAction tap = _map.Resolve(button, _context);
                    if (tap != GameAction.None) OnAction?.Invoke(tap);
                }
                _hold.Update(button, _lastDeltaTime);
            }
            else
            {
                _hold.Cancel(button);
            }
        }

        private void PollNavigation(InputFrame frame)
        {
            if (!_map.SupportsNavigation(_context))
            {
                _navUpActive = false;
                _navDownActive = false;
                return;
            }
            float y = frame.LeftStick.Y;
            bool up = y > StickDeadzone;
            bool down = y < -StickDeadzone;
            if (up && !_navUpActive) OnAction?.Invoke(GameAction.NavigateUp);
            if (down && !_navDownActive) OnAction?.Invoke(GameAction.NavigateDown);
            _navUpActive = up;
            _navDownActive = down;
        }

        private void OnHold(InputButton button)
        {
            GameAction action = _map.ResolveHold(button, _context);
            if (action != GameAction.None) OnAction?.Invoke(action);
        }
    }
}
