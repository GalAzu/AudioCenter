using TMPro;
using UnityEngine;

namespace SoundDesk
{
    /// <summary>Shows captions from sound events in a TextMeshPro label.</summary>
    [AddComponentMenu("SoundDesk/UI/Caption Label"), RequireComponent(typeof(TMP_Text))]
    public sealed class CaptionLabel : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] float shortestTime = 2f;

        TMP_Text label;
        float hideAt;

        void Awake()
        {
            label = GetComponent<TMP_Text>();
            label.text = string.Empty;
        }

        void OnEnable() => AudioDesk.CaptionStarted += Show;
        void OnDisable() => AudioDesk.CaptionStarted -= Show;

        void Show(Caption caption)
        {
            label.text = caption.Text;
            hideAt = Time.unscaledTime + Mathf.Max(shortestTime, caption.Duration);
        }

        void Update()
        {
            if (label.text.Length > 0 && Time.unscaledTime >= hideAt) label.text = string.Empty;
        }
    }
}
