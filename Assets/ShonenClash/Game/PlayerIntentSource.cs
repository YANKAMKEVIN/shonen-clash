using ShonenClash.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShonenClash.Game
{
    /// <summary>
    /// Pilote joueur : actions Input System construites par code. Les contrôles tactiles à l'écran
    /// émulent une manette (chemins &lt;Gamepad&gt;/…) ; le clavier sert aux tests sur Mac.
    /// Les appuis sont mémorisés dans Update et consommés au tick fixe.
    /// </summary>
    public sealed class PlayerIntentSource : MonoBehaviour, IIntentSource
    {
        public const string StickPath = "<Gamepad>/leftStick";
        public const string AttackPath = "<Gamepad>/buttonWest";
        public const string DashPath = "<Gamepad>/buttonSouth";
        public const string GuardPath = "<Gamepad>/buttonEast";

        InputActionMap _map;
        InputAction _move, _attack, _dash, _guard;
        bool _attackLatched, _dashLatched;

        void Awake()
        {
            _map = new InputActionMap("Fighter");
            _move = _map.AddAction("Move", InputActionType.Value);
            _move.AddBinding(StickPath);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _attack = _map.AddAction("Attack", InputActionType.Button, AttackPath);
            _attack.AddBinding("<Keyboard>/j");
            _dash = _map.AddAction("Dash", InputActionType.Button, DashPath);
            _dash.AddBinding("<Keyboard>/k");
            _guard = _map.AddAction("Guard", InputActionType.Button, GuardPath);
            _guard.AddBinding("<Keyboard>/l");
        }

        void OnEnable() => _map.Enable();
        void OnDisable() => _map.Disable();
        void OnDestroy() => _map.Dispose();

        void Update()
        {
            if (_attack.WasPressedThisFrame()) _attackLatched = true;
            if (_dash.WasPressedThisFrame()) _dashLatched = true;
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            Vector2 move = _move.ReadValue<Vector2>();
            var intent = new FighterIntent
            {
                MoveX = move.x,
                MoveY = move.y,
                AttackPressed = _attackLatched,
                DashPressed = _dashLatched,
                GuardHeld = _guard.IsPressed(),
            };
            _attackLatched = false;
            _dashLatched = false;
            return intent;
        }
    }
}
