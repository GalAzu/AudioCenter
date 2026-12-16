using TMPro;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Shows captions from sound events in a TextMeshPro label.</summary>
    [AddComponentMenu("Audio Center/UI/Caption Label"), RequireComponent(typeof(TMP_Text))]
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

        void OnEnable() => GameAudio.CaptionStarted += Show;
        void OnDisable() => GameAudio.CaptionStarted -= Show;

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
