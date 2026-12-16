using UnityEngine;
using UnityEngine.UI;

namespace AudioCenter
{
    /// <summary>Connects a UI slider to a bus. Loads, applies and saves the player's volume.</summary>
    [AddComponentMenu("Audio Center/UI/Volume Slider"), RequireComponent(typeof(Slider))]
    public sealed class VolumeSlider : MonoBehaviour
    {
        [SerializeField] AudioBus bus;

        Slider slider;

        void OnEnable()
        {
            slider = GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            // Hearing is not linear. Squaring makes the middle of the slider sound like half.
            if (bus != null) slider.SetValueWithoutNotify(Mathf.Sqrt(bus.Volume));
            slider.onValueChanged.AddListener(Apply);
        }

        void OnDisable() => slider.onValueChanged.RemoveListener(Apply);

        void Apply(float value) { if (bus != null) bus.Volume = value * value; }
    }
}
