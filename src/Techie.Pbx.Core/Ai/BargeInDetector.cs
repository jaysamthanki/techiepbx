namespace Techie.Pbx.Core.Ai
{
    /// <summary>
    /// Decides whether the caller has talked over the agent (D209). One loud 20 ms window is a
    /// click, a breath or a bit of line noise; a barge-in is <em>continuous</em> speech, so this
    /// counts windows in a row and a quiet one starts again. The threshold is higher than the
    /// endpointer's, because deciding that a caller has interrupted mid-sentence is a bigger
    /// claim than deciding that somebody is talking.
    ///
    /// The frames that tripped it are kept and handed back with <see cref="Take"/>, so the start
    /// of the caller's sentence — the part that was spoken over the agent — is not thrown away
    /// and seeds the next turn. Pure: no timers, no clock, only the samples it is given.
    /// </summary>
    public sealed class BargeInDetector
    {
        /// <summary>
        /// The RMS, in 16-bit sample units, at which a window counts towards a barge-in. Above
        /// <see cref="Endpointer.SpeechRmsThreshold"/> (500) on purpose: a cough is several times
        /// a click, but still nothing like a voice.
        /// </summary>
        public const double SpeechRmsThreshold = 800;

        private readonly short[] run;
        private int filled;

        /// <summary>
        /// A detector that trips after <paramref name="requiredMs"/> of continuous speech, rounded
        /// up to whole windows and never less than one.
        /// </summary>
        public BargeInDetector(int requiredMs)
        {
            var windows = Math.Max(1, (requiredMs + Endpointer.WindowMs - 1) / Endpointer.WindowMs);
            this.run = new short[windows * Endpointer.WindowSamples];
        }

        /// <summary>How many windows of speech in a row this detector needs.</summary>
        public int WindowsNeeded => this.run.Length / Endpointer.WindowSamples;

        /// <summary>
        /// Feeds one frame in; true once enough speech has been heard without a pause. A quiet
        /// window forgets the run, so taps spread over a second never add up to a barge-in.
        /// </summary>
        public bool Add(ReadOnlySpan<short> samples)
        {
            if (Endpointer.Rms(samples) < SpeechRmsThreshold)
            {
                this.filled = 0;
                return false;
            }

            var copy = Math.Min(samples.Length, this.run.Length - this.filled);
            samples[..copy].CopyTo(this.run.AsSpan(this.filled));
            this.filled += copy;

            return this.filled >= this.run.Length;
        }

        /// <summary>Forgets the run: nothing is being said, or the agent is not listening for it.</summary>
        public void Reset() => this.filled = 0;

        /// <summary>The speech heard so far — the start of the caller's turn — and a fresh start.</summary>
        public short[] Take()
        {
            var taken = this.run[..this.filled];
            this.Reset();
            return taken;
        }
    }
}
