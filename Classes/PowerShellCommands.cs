using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;

namespace CLISimplified.Classes
{
   public class PowerShellCommands
    {

        public async Task RunPowerShellCommand(string fullInput, IProgress<string> progress, Editor output, string currentPath)
        {
            await Task.Run(() =>
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    // 2. Use fullInput here so the pipes and properties are preserved!
                    Arguments = $"-NoProfile -Command \"& {{ {fullInput} }}\"",
                    WorkingDirectory = currentPath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (Process process = Process.Start(startInfo))
                {
                    using (StreamReader reader = process.StandardOutput)
                    {
                        while (!reader.EndOfStream)
                        {
                            string line = reader.ReadLine();
                            progress.Report(line + Environment.NewLine);
                        }
                    }

                    using (StreamReader errorReader = process.StandardError)
                    {
                        while (!errorReader.EndOfStream)
                        {
                            string errorLine = errorReader.ReadLine();
                            progress.Report($"Error: {errorLine}" + Environment.NewLine);
                        }
                    }

                    process.WaitForExit();
                }
            });
        }
    }
}
