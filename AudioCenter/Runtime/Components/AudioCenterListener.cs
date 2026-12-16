using UnityEngine;

namespace AudioCenter
{
    /// <summary>Tells Audio Center which AudioListener to use. Optional, but saves a scene search.</summary>
    [AddComponentMenu("Audio Center/Audio Center Listener"), RequireComponent(typeof(AudioListener))]
    public sealed class AudioCenterListener : MonoBehaviour
    {
        void OnEnable() => GameAudio.Listener = transform;
    }
}
