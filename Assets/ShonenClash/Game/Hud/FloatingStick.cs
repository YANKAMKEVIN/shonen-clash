using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

namespace ShonenClash.Game.Ui
{
    /// <summary>
    /// Stick virtuel flottant (GDD 3.2) : posé sur une grande zone invisible à gauche de l'écran, sa base apparaît sous le
    /// doigt au contact, le pommeau suit le glissé (rayon <see cref="Range"/>), et la valeur est envoyée au contrôle
    /// &lt;Gamepad&gt;/leftStick de la manette virtuelle de l'Input System (comme OnScreenStick).
    /// Au relâchement, la base revient à sa place de repos et la valeur retombe à zéro.
    /// La base peut être ancrée à gauche (défaut) ou à droite de la zone (disposition pour gaucher) : la position de repos
    /// se compte depuis cette ancre.
    /// </summary>
    public sealed class FloatingStick : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Zone;
        public RectTransform Base;
        public RectTransform Knob;
        public float Range = 100f;

        string _controlPath;
        Vector2 _restPosition;
        Vector2 _origin;
        int _pointerId = int.MinValue;

        protected override string controlPathInternal
        {
            get => _controlPath;
            set => _controlPath = value;
        }

        /// <summary>Position de repos de la base, depuis son ancre dans la zone (coin bas gauche par défaut).</summary>
        public void SetRest(Vector2 rest)
        {
            _restPosition = rest;
            if (_pointerId == int.MinValue && Base != null) Base.anchoredPosition = rest;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointerId != int.MinValue || Zone == null || Base == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Zone, e.position, e.pressEventCamera, out Vector2 local)) return;
            _pointerId = e.pointerId;
            // La zone a son pivot en bas à gauche : la position locale se compte depuis ce coin ; la position ancrée de la
            // base se compte depuis son ancre (coin bas gauche, ou bas droit en disposition pour gaucher).
            _origin = local;
            Base.anchoredPosition = local - Vector2.Scale(Zone.rect.size, Base.anchorMin);
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            SendValueToControl(Vector2.zero);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointerId || Zone == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Zone, e.position, e.pressEventCamera, out Vector2 local)) return;
            Vector2 delta = Vector2.ClampMagnitude(local - _origin, Range);
            if (Knob != null) Knob.anchoredPosition = delta;
            SendValueToControl(Range > 0f ? delta / Range : Vector2.zero);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointerId) return;
            Release();
        }

        void Release()
        {
            _pointerId = int.MinValue;
            if (Base != null) Base.anchoredPosition = _restPosition;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            SendValueToControl(Vector2.zero);
        }

        protected override void OnDisable()
        {
            if (_pointerId != int.MinValue) Release();
            base.OnDisable();
        }
    }
}
