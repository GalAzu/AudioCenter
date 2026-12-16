using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AudioCenter
{
    /// <summary>Hover and click sounds for any UI control.</summary>
    [AddComponentMenu("Audio Center/UI/UI Sound")]
    public sealed class UISound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISelectHandler, ISubmitHandler
    {
        [SerializeField] SoundEvent hover;
        [SerializeField] SoundEvent click;
        [Tooltip("Plays when the control is clicked but turned off.")]
        [SerializeField] SoundEvent disabled;

        Selectable control;

        void Awake() => control = GetComponent<Selectable>();

        bool Usable => control == null || control.IsInteractable();

        void Click()
        {
            var sound = Usable ? click : disabled;
            if (sound != null) sound.Play();
        }

        void Hover() { if (hover != null && Usable) hover.Play(); }

        public void OnPointerEnter(PointerEventData e) => Hover();
        public void OnPointerClick(PointerEventData e) => Click();
        public void OnSubmit(BaseEventData e) => Click();
        // Gamepad and keyboard only. The mouse also selects, and it has already hovered.
        public void OnSelect(BaseEventData e) { if (!(e is PointerEventData)) Hover(); }
    }
}
