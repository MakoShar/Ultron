using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Ultron
{
    internal static class ModelBridge
    {
        internal static Task<string> Reply(string message, string history)
        {
            return Task.Run(() => Run(message, history));
        }

        private static string Run(string message, string history)
        {
            string script = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "..", "model-poc", "model_bridge.py"));
            if (!File.Exists(script))
                throw new FileNotFoundException("Model bridge not found. Keep the model-poc folder beside bin.");
            var json = new JavaScriptSerializer();
            var start = new ProcessStartInfo("python", "\"" + script + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(start))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                process.StandardInput.WriteLine(json.Serialize(new { message = message, history = history }));
                process.StandardInput.Close();
                if (!process.WaitForExit(120000))
                {
                    process.Kill();
                    throw new TimeoutException("The model took too long to respond.");
                }
                string result = output.Result.Trim();
                if (string.IsNullOrEmpty(result))
                    throw new InvalidOperationException("Model did not respond: " + errors.Result.Trim());
                var data = json.Deserialize<Dictionary<string, object>>(result);
                if (data.ContainsKey("error"))
                    throw new InvalidOperationException(Convert.ToString(data["error"]));
                if (!data.ContainsKey("response") || string.IsNullOrWhiteSpace(Convert.ToString(data["response"])))
                    throw new InvalidOperationException("Model returned an empty response.");
                return Convert.ToString(data["response"]);
            }
        }
    }
}
