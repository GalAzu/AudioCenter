using UnityEngine;

namespace Roomtone
{
    /// <summary>Tells Roomtone which AudioListener to use. Optional, but saves a scene search.</summary>
    [AddComponentMenu("Roomtone/Roomtone Listener"), RequireComponent(typeof(AudioListener))]
    public sealed class RoomtoneListener : MonoBehaviour
    {
        void OnEnable() => GameAudio.Listener = transform;
    }
}
