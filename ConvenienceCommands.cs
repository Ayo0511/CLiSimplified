using CLISimplified.Pages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CLISimplified.Classes;

namespace CLISimplified
{
    
   public class ConvenienceCommands
    {
     Helper helper=new Helper();
        public void ClearConsole(Editor ConsoleOutput)
        {
            ConsoleOutput.Text = "";
        }

        public void Exit()
        {

            Application.Current?.Quit();
        }
      public void Help(Editor editor)
        {
            helper.Output("Available commands:\n" +
                 "  goto [path]            - Change directory\n" +
                 "  ls                     - List files and folders\n" +
                 "  createfolder [name]    - Create a new folder\n" +
                 "  delete [name]          - Delete a file or folder\n" +
                 "  clear                  - Clear the console output\n" +
                 "  help                   - Show this help message\n" +
                 "  exit                   - Close the application\n" +
                 "  copypath               - Copies the current path\n" +
                 "  showpath               - Shows the current path",
                 "...", editor);
        }

     

        public void copyCurrentDir(string currentPath,Editor editor)
        {
            Clipboard.SetTextAsync($"{currentPath}");
            helper.Output("Current Directory copied", "...", editor);
        }

        public void showDir(string currentPath,Editor editor)
        {
            helper.Output($"{currentPath}", "...", editor);
        }

        public void ShowHistory(List<string> commandHistory, Editor editor)
        {
            if (commandHistory == null || !commandHistory.Any())
            {
                helper.Output("No command history yet.", "...", editor);
                return;
            }

            StringBuilder sb = new StringBuilder("Command History:\n");
            for (int i = 0; i < commandHistory.Count; i++)
            {
                sb.AppendLine($"  {i + 1}: {commandHistory[i]}");
            }

            helper.Output(sb.ToString().TrimEnd(), "...", editor);
        }
    }
}
