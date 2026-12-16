namespace Techie.Pbx.Core.Ai
{
    /// <summary>
    /// How much talking over the agent it takes to stop it (D209): the words
    /// <c>Ai.BargeInSensitivity</c> may hold and the milliseconds of continuous speech each one
    /// means. A barge-in is a run of loud windows in a row, so a click, a cough or a breath —
    /// one or two windows — never ends a sentence; only speech does.
    /// </summary>
    public static class BargeInSensitivity
    {
        /// <summary>Stops on the first loud window: the behaviour before D209, for a quiet line.</summary>
        public const string Eager = "eager";

        /// <summary>A tenth of a second of speech: the default.</summary>
        public const string Balanced = "balanced";

        /// <summary>A quarter of a second: for a noisy line or a speakerphone.</summary>
        public const string Relaxed = "relaxed";

        /// <summary>The three, in the order the settings form offers them: the default first (D75).</summary>
        public static IReadOnlyList<string> All { get; } = new[] { Balanced, Eager, Relaxed };

        /// <summary>What a site that has never chosen gets.</summary>
        public const string Default = Balanced;

        /// <summary>Whether this is one of the three words the setting may be stored as.</summary>
        public static bool IsKnown(string value) => All.Contains(value.Trim(), StringComparer.Ordinal);

        /// <summary>
        /// The continuous speech this value asks for, in milliseconds. Anything unrecognised is the
        /// default: the Settings page is what reports a bad value, never the call.
        /// </summary>
        public static int RequiredMs(string value) => value.Trim() switch
        {
            Eager => Endpointer.WindowMs,
            Relaxed => 250,
            _ => 100,
        };
    }
}
