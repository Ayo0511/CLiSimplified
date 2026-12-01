using System.Text;

namespace CLISimplified.Classes
{
    public class Helper
    {
        private readonly SemaphoreSlim _typewriterLock = new SemaphoreSlim(1, 1);

        public static readonly string[] SpeedNames = { "Instant", "Fast", "Normal", "Slow" };

        // Headings that mean something went wrong (red), needs attention (amber) or worked (green).
        // Everything else gets a blue heading.
        private static readonly HashSet<string> ErrorTitles = new(StringComparer.OrdinalIgnoreCase)
        {
            "NOT FOUND", "NOT RECOGNISED", "CAN'T OPEN THAT", "FOLDER NOT FOUND", "TWO NAMES NEEDED",
            "SOMETHING WENT WRONG", "COULDN'T UNDO", "ERROR", "SORRY",
        };
        private static readonly HashSet<string> WarningTitles = new(StringComparer.OrdinalIgnoreCase) { "HEADS UP", "STOP" };
        private static readonly HashSet<string> SuccessTitles = new(StringComparer.OrdinalIgnoreCase) { "UNDONE", "COPIED" };

        private static string HeadingTag(string title) =>
            ErrorTitles.Contains(title) ? "h-err"
            : WarningTitles.Contains(title) ? "h-warn"
            : SuccessTitles.Contains(title) ? "h-ok"
            : "h";

        /// <summary>Writes a titled block. The message may contain colour tags (see OutputConsole).</summary>
        /// <param name="ScrollSpeed">Text speed level: 0 = instant, 1 = fast, 2 = normal, 3 = slow.</param>
        public Task Output(string title, string message, int ScrollSpeed, OutputConsole? ConsoleOutput = null)
        {
            string tag = HeadingTag(title);
            // Messages were written with one space of indent per line; the coloured heading makes that unnecessary.
            string body = string.Join("\n", message.Split('\n').Select(line => line.StartsWith(' ') ? line[1..] : line));
            return Write($"<{tag}>{title.ToUpper()}</>\n{body}", ScrollSpeed, ConsoleOutput);
        }

        /// <summary>Writes a block with no heading (e.g. a learn-mode hint). May contain colour tags.</summary>
        public Task Note(string text, int ScrollSpeed, OutputConsole? ConsoleOutput = null) =>
            Write(text, ScrollSpeed, ConsoleOutput);

        /// <summary>Echoes what the user ran, like a real terminal: "> list".</summary>
        public Task Echo(string input, OutputConsole? ConsoleOutput) =>
            Write($"<dim>></> <cmd>{input}</>", 0, ConsoleOutput, gapAfter: false);

        private async Task Write(string markup, int speed, OutputConsole? console, bool gapAfter = true)
        {
            if (console == null) return;

            // One message at a time, so output never interleaves.
            await _typewriterLock.WaitAsync();
            try
            {
                if (gapAfter) await console.WriteAnimated(markup, speed);
                else console.WriteLines(markup, gapAfter: false);
            }
            catch (Exception ex)
            {
                console.WriteLines($"<err>Something went wrong showing this message: {ex.Message}</>");
            }
            finally
            {
                _typewriterLock.Release();
            }
        }

        /// <summary>
        /// Splits command arguments on spaces, keeping "quoted text" together.
        /// e.g.  "my file.txt" new.txt  →  [my file.txt] [new.txt]
        /// </summary>
        public static List<string> SplitArgs(string input)
        {
            var result = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false, hasToken = false;

            foreach (char c in input)
            {
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    hasToken = true;
                }
                else if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (hasToken)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                        hasToken = false;
                    }
                }
                else
                {
                    current.Append(c);
                    hasToken = true;
                }
            }

            if (hasToken) result.Add(current.ToString());
            return result;
        }

        /// <summary>Takes a single name/path argument, allowing spaces and optional surrounding quotes.</summary>
        public static string SingleArg(string input) => input.Trim().Trim('"').Trim();

        public static string FormatBytes(double bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (bytes >= 1024 && i < units.Length - 1)
            {
                bytes /= 1024;
                i++;
            }
            return $"{bytes:0.#} {units[i]}";
        }
    }
}
