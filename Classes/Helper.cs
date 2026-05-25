using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace CLISimplified.Classes
{
    public class Helper
    {
      
        private readonly SemaphoreSlim _typewriterLock = new SemaphoreSlim(1, 1);

        public async Task Output(string title, string message, int ScrollSpeed, Editor? ConsoleOutput = null)
        {
            if (ConsoleOutput == null) return;

            // Formulate the full block of text exactly as before
            string divider = "________________________________________________";
            string fullTextToAppend = $"{divider}\n {title.ToUpper()}\n {message}\n\n";


            await _typewriterLock.WaitAsync();

            try
            {
                // 2. Clear out the initial default placeholder text if present
                if (ConsoleOutput.Text == "Results will appear here...")
                {
                    ConsoleOutput.Text = string.Empty;
                }

                // 3. Typewriter character loop
                foreach (char c in fullTextToAppend)
                {
                    // Always update UI components on the Main UI thread
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ConsoleOutput.Text += c;


                        // Keep the cursor/scroll snapped to the bottom
                        if (ConsoleOutput.Text.Length > 0)
                        {
                            ConsoleOutput.CursorPosition = ConsoleOutput.Text.Length;
                        }
                    });

                    // 4. Typing speed controller (10 milliseconds per character)
                    // Lower = Faster typing speed | Higher = Slower text generation
                    await Task.Delay(ScrollSpeed);


                }
            }
            catch (Exception ex)
            {
                // Fallback safety in case something goes wrong during async execution
                ConsoleOutput.Text += $"\n[ERROR RENDERING OUTPUT: {ex.Message}]\n";
            }
            finally
            {
                // Release the lock so the next message can safely print
                _typewriterLock.Release();
            }
        }

    }
}
