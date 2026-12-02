using System;
using System.Diagnostics;
using System.IO;

internal static class Launcher
{
    private static int Main()
    {
        string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ultron.py");
        try
        {
            string mascot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "bin", "Ultron.exe"));
            if (File.Exists(mascot))
                Process.Start(mascot);
            else
                Console.Error.WriteLine("Desktop mascot not found at " + mascot);
            string checkpoint = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "smalltalk-extended.pth");
            var start = new ProcessStartInfo("python", "\"" + script + "\" --checkpoint \"" + checkpoint + "\"");
            start.UseShellExecute = false;
            using (var process = Process.Start(start))
            {
                process.WaitForExit();
                return process.ExitCode;
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Could not start Ultron. Install Python and PyTorch and ensure python is on PATH. " + error.Message);
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
            return 1;
        }
    }
}
