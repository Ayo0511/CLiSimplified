using System.Diagnostics;
using System.Text;

namespace CLISimplified.Classes
{
    public class PowerShellCommands
    {
        /// <summary>
        /// Runs a PowerShell command and returns everything it printed (errors prefixed with "Error:").
        /// Cancelling the token kills the PowerShell process.
        /// </summary>
        public async Task<string> RunPowerShellCommand(string fullInput, string currentPath, CancellationToken token = default)
        {
            // Force UTF-8 so non-English file names and symbols come through intact.
            string script = "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + fullInput;

            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                WorkingDirectory = currentPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-NonInteractive");
            // -EncodedCommand avoids every quoting problem: quotes, braces and pipes in the input are passed through as-is.
            startInfo.ArgumentList.Add("-EncodedCommand");
            startInfo.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start PowerShell.");

            // Read both streams at the same time; reading one to the end first can deadlock
            // when the other stream's buffer fills up.
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            try
            {
                await process.WaitForExitAsync(token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* already exited */ }
                throw;
            }

            string stdout = await stdoutTask;
            string stderr = await stderrTask;

            var result = new StringBuilder(stdout.TrimEnd());
            foreach (var line in stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (result.Length > 0) result.AppendLine();
                result.Append("Error: ").Append(line.TrimEnd('\r'));
            }
            return result.ToString();
        }
    }
}
