using ShonenClash.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShonenClash.Game
{
    /// <summary>
    /// Pilote joueur : actions Input System construites par code. Les contrôles tactiles à l'écran
    /// émulent une manette (chemins &lt;Gamepad&gt;/…) ; le clavier sert aux tests sur Mac.
    /// Les appuis (fronts montants) sont mémorisés dans Update et consommés au tick suivant (buffer d'appui) ;
    /// les maintiens (ATK, GARDE) sont lus au moment du tick.
    ///
    /// Substitution : <b>DASH pendant le hitstun</b>. Pendant un hitstun, l'appui DASH devient <c>SubstitutePressed</c>
    /// (et n'est pas transmis comme dash). Choix : la substitution est une esquive (GDD 3.6) et le geste reste le même ;
    /// GARDE pendant le hitstun aurait gaspillé de l'énergie chez les joueurs qui maintiennent la garde sous les coups
    /// (réflexe de garde parfaite).
    /// </summary>
    [DefaultExecutionOrder(-50)]   // les appuis de la frame sont mémorisés avant les ticks de MatchManager
    public sealed class PlayerIntentSource : MonoBehaviour, IIntentSource
    {
        public const string StickPath = "<Gamepad>/leftStick";
        public const string AttackPath = "<Gamepad>/buttonWest";
        public const string DashPath = "<Gamepad>/buttonSouth";
        public const string GuardPath = "<Gamepad>/buttonEast";
        public const string Technique1Path = "<Gamepad>/buttonNorth";
        public const string Technique2Path = "<Gamepad>/leftShoulder";
        public const string Technique3Path = "<Gamepad>/rightShoulder";
        public const string UltimatePath = "<Gamepad>/rightTrigger";

        /// <summary>Faux = intentions neutres (pause, tutoriel qui bloque les entrées).</summary>
        public bool InputEnabled = true;

        InputActionMap _map;
        InputAction _move, _attack, _dash, _guard, _t1, _t2, _t3, _ulti;
        bool _attackLatched, _dashLatched, _t1Latched, _t2Latched, _t3Latched, _ultiLatched;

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

            _attack = Button("Attack", AttackPath, "<Keyboard>/j");
            _dash = Button("Dash", DashPath, "<Keyboard>/k");
            _guard = Button("Guard", GuardPath, "<Keyboard>/l");
            _t1 = Button("Technique1", Technique1Path, "<Keyboard>/u");
            _t2 = Button("Technique2", Technique2Path, "<Keyboard>/i");
            _t3 = Button("Technique3", Technique3Path, "<Keyboard>/o");
            _ulti = Button("Ultimate", UltimatePath, "<Keyboard>/p");
        }

        InputAction Button(string name, string gamepadPath, string keyboardPath)
        {
            var a = _map.AddAction(name, InputActionType.Button, gamepadPath);
            a.AddBinding(keyboardPath);
            return a;
        }

        void OnEnable() { if (_map != null) _map.Enable(); }
        void OnDisable() { if (_map != null) _map.Disable(); }
        void OnDestroy() { if (_map != null) _map.Dispose(); }

        void Update()
        {
            if (_map == null) return;
            if (_attack.WasPressedThisFrame()) _attackLatched = true;
            if (_dash.WasPressedThisFrame()) _dashLatched = true;
            if (_t1.WasPressedThisFrame()) _t1Latched = true;
            if (_t2.WasPressedThisFrame()) _t2Latched = true;
            if (_t3.WasPressedThisFrame()) _t3Latched = true;
            if (_ulti.WasPressedThisFrame()) _ultiLatched = true;
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            if (_map == null || !InputEnabled)
            {
                ClearLatches();
                return FighterIntent.None;
            }

            Vector2 move = _move.ReadValue<Vector2>();
            bool hitstun = self.State == FighterState.Hitstun;
            var intent = new FighterIntent
            {
                MoveX = move.x,
                MoveY = move.y,
                AttackPressed = _attackLatched,
                AttackHeld = _attack.IsPressed(),
                DashPressed = _dashLatched && !hitstun,
                SubstitutePressed = _dashLatched && hitstun,
                GuardHeld = _guard.IsPressed(),
                Technique1Pressed = _t1Latched,
                Technique2Pressed = _t2Latched,
                Technique3Pressed = _t3Latched,
                UltimatePressed = _ultiLatched,
            };
            ClearLatches();
            return intent;
        }

        void ClearLatches()
        {
            _attackLatched = _dashLatched = _t1Latched = _t2Latched = _t3Latched = _ultiLatched = false;
        }
    }
}
