using CLISimplified.Classes;
using CLISimplified.Pages;
using System.Net.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CLISimplified
{
    
   public class ConvenienceCommands
    {
     Helper helper=new Helper();
     private readonly HttpClient _httpClient = new HttpClient();

        int ScrollSpeed = 8;//>CLiInterface.StaticScrollSpeed;


        public async Task Help(Editor editor)
        {
           await helper.Output("Available commands:\n" +
                 "  goto [path]            - Change directory\n" +
                 "  ls                     - List files and folders\n" +
                 "  createfolder [name]    - Create a new folder\n" +
                 "  delete [name]          - Delete a file or folder\n" +
                 "  clear                  - Clear the console output\n" +
                 "  what-can-i-do/ help         - Show this help message\n" +
                 "  exit                   - Close the application\n" +
                 "  copypath/copy          - Copies the current path\n" +
                 "  history                - Shows the command history\n" +
                 "  weather [city]         - Shows the current weather for a city (or current location if no city is provided)\n" +
                 "  showpath               - Shows the current path",
                 "..."
                 , ScrollSpeed, editor);}







        private readonly string[] _tips = new[]
   {
        "Type 'back' to go up one folder. It's like the back button in your browser!",
        "Lost? Look at the top of the screen to see exactly where you are.",
        "You can type 'weather London' to see the forecast for a specific city.",
        "The 'list' command shows you everything in your current folder.",
        "Type 'storage' to see a visual bar of how full your hard drive is.",
        "Need to find a file? 'search' looks through every subfolder for you.",
        "Type 'clear' if the screen gets too crowded. It's like a fresh sheet of paper.",
        "You can type 'time' to get the current date and time.",
        "If a search is taking too long, just type 'stop' to cancel it.",
        "The 'open' command works with folder names. Example: 'open Documents'.",
        "Don't fear the terminal! If you're stuck, just type 'help'."
    };

        public string GetRandomTip()
        {
            var random = new Random();
            int index = random.Next(_tips.Length);
            return _tips[index];
        }





        public async Task GetWeather(string city, Editor Output)
        {
            try
            {
                // Using wttr.in (a free CLI-friendly weather service)
                // format=3 gives a nice single line with emoji
                string url = string.IsNullOrWhiteSpace(city)
                    ? "https://wttr.in?format=3"
                    : $"https://wttr.in/{city}?format=3";

                string weatherReport = await _httpClient.GetStringAsync(url);

                MainThread.BeginInvokeOnMainThread(async () => {
                  await  helper.Output("⛅ WEATHER REPORT:", weatherReport.Trim(), ScrollSpeed, Output);
                 
                    Output.CursorPosition = Output.Text.Length;
                });
            }
            catch
            {
                MainThread.BeginInvokeOnMainThread(() => {
                    Output.Text += "  ❌ Could not retrieve weather. Check your internet connection.\n";
                });
            }
        }


        public void ClearConsole(Editor ConsoleOutput)
        {
            ConsoleOutput.Text = "";
        }


        public async Task CopyCurrentDir(string currentPath,Editor editor)
        {
            await Clipboard.SetTextAsync($"{currentPath}");
            await helper.Output("Current Directory copied", "...", ScrollSpeed, editor);
        }



        public async Task ShowDir(string currentPath,Editor editor)
        {
            await helper.Output($"{currentPath}", "...", ScrollSpeed, editor);
        }



        public async Task ShowHistory(List<string> commandHistory, Editor editor)
        {
            if (commandHistory == null || !commandHistory.Any())
            {
                await helper.Output("No command history yet.", "...", ScrollSpeed, editor);
                return;
            }

            StringBuilder sb = new StringBuilder("Command History:\n");
            for (int i = 0; i < commandHistory.Count; i++)
            {
                sb.AppendLine($"  {i + 1}: {commandHistory[i]}");
            }

            await helper.Output(sb.ToString().TrimEnd(), "...", ScrollSpeed, editor);
        }



        public void Exit()
        {

            Application.Current?.Quit();
        }
    }
}
