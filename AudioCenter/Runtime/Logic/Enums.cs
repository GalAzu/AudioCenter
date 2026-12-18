namespace AudioCenter
{
    /// <summary>How the next clip is chosen.</summary>
    public enum PlayOrder
    {
        /// <summary>Weighted random that never plays the same clip twice in a row.</summary>
        RandomNoRepeat,
        /// <summary>Weighted random. Repeats are possible.</summary>
        Random,
        /// <summary>Every clip plays once, in random order, before any plays again.</summary>
        Shuffle,
        /// <summary>Top to bottom, then start over.</summary>
        Sequence
    }

    public enum SpaceMode
    {
        /// <summary>No position. Music, UI, narration.</summary>
        Flat,
        /// <summary>Distance and panning from X and Y only. For 2D games.</summary>
        World2D,
        /// <summary>Full 3D position.</summary>
        World3D
    }

    public enum Falloff
    {
        /// <summary>Drops quickly nearby, slowly far away, and reaches silence at the maximum distance.</summary>
        Natural,
        /// <summary>Drops evenly with distance.</summary>
        Linear
    }

    /// <summary>What happens when a sound is already playing as many times as allowed.</summary>
    public enum LimitAction { StealOldest, StealQuietest, StealFarthest, RejectNew }

    /// <summary>Lower numbers win when voices run out, as in Unity.</summary>
    public enum SoundPriority { Critical = 0, High = 64, Normal = 128, Low = 192, Background = 255 }

    public enum ParameterTarget { VolumeDb, PitchSemitones, LowPassHz }

    /// <summary>When a music change happens.</summary>
    public enum MusicSync { Immediate, NextBeat, NextBar, EndOfTrack, NextCue }

    public enum DialogueMode { Queue, Interrupt, SkipIfBusy }

    /// <summary>Why a play request did or did not make a sound.</summary>
    public enum PlayResult
    {
        Played, PlayedAfterSteal,
        Cooldown, Probability, OutOfRange, InstanceLimit, BusLimit, NoFreeVoice, NoClip, GamePaused,
        /// <summary>A loop that starts as soon as a voice is free.</summary>
        Waiting
    }
}
