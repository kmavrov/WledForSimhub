// Entry point of the tests. Run with ./test.sh; the exit code is the number of failures.

using System;

namespace WledForSimHub.Tests
{
    public static class Program
    {
        public static int Main()
        {
            SettingsTests.Run();
            EffectsTests.Run();
            RendererTests.Run();
            TelemetryReaderTests.Run();
            MatrixTests.Run();
            UpdaterTests.Run();
            DebugLogTests.Run();

            Console.WriteLine();
            Console.WriteLine(Check.Failures == 0
                ? "All " + Check.Passed + " checks passed."
                : Check.Failures + " of " + (Check.Passed + Check.Failures) + " checks FAILED.");
            return Check.Failures;
        }
    }
}
