namespace AudioCenter
{
    /// <summary>One line in the Live window: what was asked for and what happened.</summary>
    internal struct PlayRecord
    {
        public double time;
        public SoundEvent sound;
        public UnityEngine.AudioClip clip;
        public PlayResult result;
    }

    internal sealed class EventState
    {
        public readonly SoundRoller roller = new SoundRoller();
        public double lastPlay = double.NegativeInfinity;
        public int playing, peak, plays, refused;
        public bool warned;
    }

    internal sealed class BusState
    {
        public AudioBus bus;
        public float volume = 1f;
        public bool muted, solo;
        public int voices;
        public float gain = 1f, duckDb, stateDb, peak;
        public int frame = -1;
        public float[] duckNow = System.Array.Empty<float>();
    }
}
