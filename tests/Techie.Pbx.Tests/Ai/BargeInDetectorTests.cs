using Techie.Pbx.Core.Ai;

namespace Techie.Pbx.Tests.Ai
{
    /// <summary>
    /// Barge-in is continuous speech, not one loud frame (D209): a click, a cough or a breath is
    /// forgotten, a pause starts the count again, and the speech that tripped it is handed back
    /// so the start of the caller's turn is not lost.
    /// </summary>
    public class BargeInDetectorTests
    {
        private static short[] Loud() => TestAudio.Speech(Endpointer.WindowMs);

        private static short[] Quiet() => TestAudio.Silence(Endpointer.WindowMs);

        [Fact]
        public void Nothing_is_heard_when_the_caller_is_quiet()
        {
            var detector = new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Balanced));

            for (var window = 0; window < 50; window++)
                Assert.False(detector.Add(Quiet()));
        }

        [Fact]
        public void One_click_is_not_a_barge_in()
        {
            var detector = new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Balanced));

            Assert.False(detector.Add(Loud()));
            Assert.False(detector.Add(Quiet()));
            Assert.False(detector.Add(Loud()));
        }

        [Fact]
        public void A_pause_starts_the_count_again()
        {
            var detector = new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Balanced));

            for (var window = 0; window < detector.WindowsNeeded - 1; window++)
                Assert.False(detector.Add(Loud()));

            Assert.False(detector.Add(Quiet()));

            for (var window = 0; window < detector.WindowsNeeded - 1; window++)
                Assert.False(detector.Add(Loud()));

            Assert.True(detector.Add(Loud()));
        }

        [Fact]
        public void Continuous_speech_trips_it()
        {
            var detector = new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Balanced));

            for (var window = 1; window < detector.WindowsNeeded; window++)
                Assert.False(detector.Add(Loud()));

            Assert.True(detector.Add(Loud()));
        }

        [Theory]
        [InlineData(BargeInSensitivity.Eager, 1)]
        [InlineData(BargeInSensitivity.Balanced, 5)]
        [InlineData(BargeInSensitivity.Relaxed, 13)]
        public void Each_sensitivity_asks_for_its_own_amount_of_speech(string sensitivity, int windows)
        {
            Assert.Equal(windows, new BargeInDetector(BargeInSensitivity.RequiredMs(sensitivity)).WindowsNeeded);
        }

        [Fact]
        public void An_unknown_sensitivity_is_the_default()
        {
            Assert.Equal(
                BargeInSensitivity.RequiredMs(BargeInSensitivity.Default),
                BargeInSensitivity.RequiredMs("sometimes"));
            Assert.False(BargeInSensitivity.IsKnown("sometimes"));
        }

        [Fact]
        public void The_speech_that_tripped_it_is_taken_and_the_detector_starts_again()
        {
            var detector = new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Eager));

            Assert.True(detector.Add(Loud()));

            var heard = detector.Take();

            Assert.Equal(Endpointer.WindowSamples, heard.Length);

            // Taken and forgotten: the next window is a fresh run, which for eager is a barge-in
            // on its own, and for balanced is only the first of five.
            Assert.True(detector.Add(Loud()));
            Assert.False(new BargeInDetector(BargeInSensitivity.RequiredMs(BargeInSensitivity.Balanced)).Add(Loud()));
        }
    }
}
