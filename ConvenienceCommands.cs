using CLISimplified.Classes;
using System.Text;

namespace CLISimplified
{
    public class ConvenienceCommands
    {
        private readonly Helper helper;
        private readonly Func<int> _scrollSpeed;
        private static readonly HttpClient _httpClient = new HttpClient();

        private int ScrollSpeed => _scrollSpeed();

        /// <param name="helper">The page's shared Helper, so all output goes through one typewriter queue.</param>
        /// <param name="scrollSpeed">Reads the current slider value.</param>
        public ConvenienceCommands(Helper helper, Func<int> scrollSpeed)
        {
            this.helper = helper;
            _scrollSpeed = scrollSpeed;
        }

        private readonly string[] _tips = new[]
        {
            "Type 'back' to go up one folder. It's like the back button in your browser!",
            "Lost? Look at the top of the screen to see exactly where you are. You can click any folder name there to jump back to it.",
            "Press the Up arrow key to bring back a command you typed before.",
            "Start typing a name and press Tab, and I'll finish it for you. Or just click a suggestion.",
            "Made a mistake? Click 'Undo' on the left to take back your last rename, new folder or delete.",
            "Deleted things go to the Recycle Bin, so you can always get them back.",
            "Turn on 'Show the real command' on the left to learn the real PowerShell commands as you go.",
            "You can type 'weather London' to see the forecast for a specific city.",
            "Type 'storage' to see how full your hard drive is.",
            "Need to find a file? 'search' looks through every folder inside this one too.",
            "Type 'clear' if the screen gets too crowded. It's like a fresh sheet of paper.",
            "If a search is taking too long, click the Stop button.",
            "'open' works for folders AND files. Example: 'open Documents' or 'open report.pdf'.",
            "Want to know more about a command? Type 'help' and its name, e.g. 'help rename'.",
            "Don't fear the terminal! If you're stuck, just type 'help'."
        };

        public string GetRandomTip() => _tips[Random.Shared.Next(_tips.Length)];

        public async Task GetWeather(string city, OutputConsole Output)
        {
            try
            {
                // wttr.in is a free weather service. This format gives plain text without emoji:
                // "London: Partly cloudy, +12°C (feels like +10°C)"
                const string format = "?format=%25l:+%25C,+%25t+(feels+like+%25f)";
                string url = string.IsNullOrWhiteSpace(city)
                    ? "https://wttr.in/" + format
                    : $"https://wttr.in/{Uri.EscapeDataString(city.Trim())}{format}";

                string weatherReport = await _httpClient.GetStringAsync(url);
                await helper.Output("WEATHER", weatherReport.Trim(), ScrollSpeed, Output);
            }
            catch
            {
                await helper.Output("ERROR", "Could not retrieve weather. Check your internet connection.", ScrollSpeed, Output);
            }
        }

        public void ClearConsole(OutputConsole ConsoleOutput)
        {
            ConsoleOutput.Clear();
        }

        public async Task CopyCurrentDir(string currentPath, OutputConsole editor)
        {
            await Clipboard.SetTextAsync(currentPath);
            await helper.Output("COPIED", $"{currentPath}\n You can now paste this location anywhere.", ScrollSpeed, editor);
        }

        public Task ShowDir(string currentPath, OutputConsole editor) =>
            helper.Output("Current path", currentPath, ScrollSpeed, editor);

        public async Task ShowHistory(List<string> commandHistory, OutputConsole editor)
        {
            if (commandHistory == null || commandHistory.Count == 0)
            {
                await helper.Output("History", "No command history yet.", ScrollSpeed, editor);
                return;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < commandHistory.Count; i++)
            {
                sb.AppendLine($"<dim>{i + 1,3}</>  <cmd>{commandHistory[i]}</>");
            }

            await helper.Output("Command history", sb.ToString().TrimEnd(), ScrollSpeed, editor);
        }

        public void Exit()
        {
            Application.Current?.Quit();
        }
    }
}
