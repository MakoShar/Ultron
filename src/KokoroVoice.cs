using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace Ultron
{
    internal sealed class KokoroVoice
    {
        private readonly string executable;
        private readonly string model;
        private readonly string weights;

        internal KokoroVoice()
        {
            string root = Path.Combine(Path.GetDirectoryName(typeof(KokoroVoice).Assembly.Location), "kokoro");
            executable = Path.Combine(root, "sherpa-onnx-v1.13.8-win-x64-shared-MT-Release", "bin", "sherpa-onnx-offline-tts.exe");
            model = Path.Combine(root, "kokoro-int8-multi-lang-v1_0");
            weights = Path.Combine(model, "model.int8.onnx");
        }

        internal bool IsInstalled { get { return File.Exists(executable) && File.Exists(weights); } }

        internal byte[] Synthesize(string text, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string clipName = text == "Ready when you are." ? "onyx-greeting.wav" :
                text == "Your reminder is due." ? "onyx-reminder.wav" : null;
            if (clipName != null)
            {
                string clip = Path.Combine(model, "ultron-clips", clipName);
                if (File.Exists(clip))
                    return File.ReadAllBytes(clip);
            }

            string output = Path.Combine(Path.GetTempPath(), "Ultron-" + Guid.NewGuid().ToString("N") + ".wav");
            var arguments = new[]
            {
                "--debug=0", "--provider=cpu", "--num-threads=2", "--sid=17", "--speed=0.92",
                "--kokoro-model=" + weights,
                "--kokoro-voices=" + Path.Combine(model, "voices.bin"),
                "--kokoro-tokens=" + Path.Combine(model, "tokens.txt"),
                "--kokoro-data-dir=" + Path.Combine(model, "espeak-ng-data"),
                "--kokoro-lexicon=" + Path.Combine(model, "lexicon-us-en.txt"),
                "--output-filename=" + output, "--", text
            };

            var command = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (command.Length != 0)
                    command.Append(' ');
                AppendArgument(command, argument);
            }

            try
            {
                using (var process = Process.Start(new ProcessStartInfo(executable, command.ToString())
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(executable)
                }))
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    var elapsed = Stopwatch.StartNew();
                    try
                    {
                        while (!process.WaitForExit(50))
                        {
                            cancellation.ThrowIfCancellationRequested();
                            if (elapsed.Elapsed > TimeSpan.FromSeconds(45))
                                throw new TimeoutException("Kokoro synthesis took too long.");
                        }

                        cancellation.ThrowIfCancellationRequested();
                        if (process.ExitCode != 0 || !File.Exists(output))
                            throw new IOException("Kokoro did not generate a speech file.");
                        return File.ReadAllBytes(output);
                    }
                    finally
                    {
                        if (!process.HasExited)
                        {
                            try { process.Kill(); }
                            catch (InvalidOperationException) { }
                            process.WaitForExit(2000);
                        }
                    }
                }
            }
            finally
            {
                try { File.Delete(output); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void AppendArgument(StringBuilder command, string value)
        {
            command.Append('"');
            int backslashes = 0;
            foreach (char character in value)
            {
                if (character == '\\')
                {
                    backslashes++;
                    continue;
                }

                command.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes);
                command.Append(character);
                backslashes = 0;
            }
            command.Append('\\', backslashes * 2).Append('"');
        }
    }
}
