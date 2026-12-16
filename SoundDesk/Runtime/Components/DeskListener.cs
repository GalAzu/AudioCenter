using UnityEngine;

namespace SoundDesk
{
    /// <summary>Tells SoundDesk which AudioListener to use. Optional, but saves a scene search.</summary>
    [AddComponentMenu("SoundDesk/Desk Listener"), RequireComponent(typeof(AudioListener))]
    public sealed class DeskListener : MonoBehaviour
    {
        void OnEnable() => AudioDesk.Listener = transform;
    }
}
