using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;


using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using CLISimplified.Classes;

namespace CLISimplified.Pages;

public partial class CLiInterface : ContentPage
{
    // Start in My Documents by default
    string currentPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public ConvenienceCommands CnvCommands = new ConvenienceCommands();
    public FileFolderOperations FileFolderOperations = new FileFolderOperations();
    public Helper Helper = new Helper();
    private static List<string> commandHistory = new List<string>();

    public CLiInterface()
    {
        InitializeComponent();
        UpdateUI();
        Output("WELCOME", "Ready to manage your files. Type 'help' to start.");
    }

    private async void OnCommandEntered(object sender, EventArgs e)
    {
        string input = CommandEntry.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(input)) return;

        CommandEntry.Text = "";

        // Fix: Split the input into Command and Arguments
        string[] parts = input.Split(' ', 2);
        string command = parts[0].ToLower();
        string args = parts.Length > 1 ? parts[1] : "";

        commandHistory.Add(input);

        switch (command)
        {
            case "help":
                CnvCommands.Help(ConsoleOutput);
                //  Output("HELP MENU", "list   -> View folders\nopen   -> Enter a folder\nback   -> Go back\nnew    -> Create folder\nfind   -> Search for a file\nrun    -> Open a file\nrename -> Change a name\nclear  -> Empty screen");
                break;

            case "list":
            case "ls":
                Output("FOLDER CONTENTS", $"Location: {Path.GetFileName(currentPath)}");
               await FileFolderOperations.ListFiles(currentPath, ConsoleOutput);
                break;



            case "open":
            case "goto":
                GoToPath(input); // Uses its own internal parsing
                break;

            case "new":
            case "createfolder":
                FileFolderOperations.CreateFolder(input, ConsoleOutput, currentPath);
                break;

            case "back":
            case "moveup":
                FileFolderOperations.MoveUp(input, currentPath, ConsoleOutput);
                var parent = Directory.GetParent(currentPath);
                if (parent != null) currentPath = parent.FullName;
                UpdateUI();
                break;

            case "find":
            case "search":
                if (string.IsNullOrEmpty(args))
                {
                    Output("ERROR", "What are we looking for? (e.g. search invoice)");
                }
                else
                {
                    Output("SEARCHING", $"Looking for '{args}'...");
                    FileFolderOperations.SearchItems(args, currentPath, ConsoleOutput);
                }
                break;

            case "rename":
                if (string.IsNullOrEmpty(args))
                {
                    Output("ERROR", "Usage: rename [oldname] [newname]");
                }
                else
                {
                    FileFolderOperations.RenameItem(input, currentPath, ConsoleOutput);
                }
                break;

            case "run":
            case "openfile":
                if (string.IsNullOrEmpty(args))
                {
                    Output("ERROR", "Which file should I run?");
                }
                else
                {
                    FileFolderOperations.OpenFile(args, currentPath, ConsoleOutput);
                }
                break;

            case "desktop":
                currentPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                UpdateUI();
                Output("JUMPED", "You are now on your Desktop.");
                break;

            case "downloads":
                currentPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                UpdateUI();
                Output("JUMPED", "You are now in your Downloads folder.");
                break;

            case "info":
                GetSystemInfo();
                break;

            case "clear":
                ConsoleOutput.Text = "";
                break;

            case "filter":
                if (string.IsNullOrEmpty(args))
                {
                    Output("ERROR", "Please specify an extension.\nUsage: filter [extension] (e.g., filter pdf)");
                }
                else
                {
                    Output("FILTERING", $"Showing only '{args}' files...");
                    await FileFolderOperations.FilterFiles(args, currentPath, ConsoleOutput);
                }
                break;

                case "history": 
                    CnvCommands.ShowHistory(commandHistory, ConsoleOutput);
                break;

            default:
                Output("UNKNOWN COMMAND", $"I don't know '{command}'. Try typing 'help'.");
                break;
        }
    }




private readonly SemaphoreSlim _typewriterLock = new SemaphoreSlim(1, 1);

public async void Output(string title, string message)
{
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
            await Task.Delay(10);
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


    private void OnQuickCommand(object sender, TappedEventArgs e)
    {
        if (e.Parameter is string cmd)
            CommandEntry.Text = cmd;
    }
    private void UpdateUI()
    {
        pastEntries.Text = $" 📍 {currentPath}";
    }


private void GetSystemInfo()
{
    try
    {
        var sb = new System.Text.StringBuilder();

        // 1. OS & Environment Info
        sb.AppendLine($"OS: {Environment.OSVersion} ({(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")})");
        sb.AppendLine($"Machine Name: {Environment.MachineName}");
        sb.AppendLine($"User: {Environment.UserName}");

        // 2. CPU Specs
        sb.AppendLine($"Processor: {Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")}");
        sb.AppendLine($"Cores: {Environment.ProcessorCount} logical threads");

        // 3. Memory (RAM) Tracking
        using (var process = Process.GetCurrentProcess())
        {
            // WorkingSet64 is the physical RAM currently allocated to your app
            double appRamMB = process.WorkingSet64 / 1024.0 / 1024.0;
            sb.AppendLine($"App RAM Usage: {appRamMB:F2} MB");
        }

        // Total System RAM (Requires a quick pinvoke or OS check, here is a clean cross-platform way for total allocated)
        long totalAllocatedBytes = GC.GetTotalMemory(false);
        sb.AppendLine($"Managed Heap Memory: {totalAllocatedBytes / 1024.0 / 1024.0:F2} MB");

        // 4. Storage Info (Cleaned up from before)
        string targetPath = string.IsNullOrWhiteSpace(currentPath) ? "C:\\" : currentPath;
        string root = Path.GetPathRoot(targetPath) ?? "C:\\";
        var drive = new DriveInfo(root);

        if (drive.IsReady)
        {
            double freeGB = drive.AvailableFreeSpace / 1024.0 / 1024.0 / 1024.0;
            double totalGB = drive.TotalSize / 1024.0 / 1024.0 / 1024.0;
            sb.AppendLine($"Drive {drive.Name} ({drive.DriveFormat}): {freeGB:F2} GB free of {totalGB:F2} GB");
        }
        else
        {
            sb.AppendLine($"Drive {root}: Not Ready");
        }

        // 5. Uptime & Time
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        sb.AppendLine($"System Uptime: {uptime.Days}d {uptime.Hours}h {uptime.Minutes}m");
        sb.AppendLine($"Time: {DateTime.Now:F}");

        Output("SYSTEM INFO", sb.ToString());
    }
    catch (Exception ex)
    {
        Output("ERROR", $"Could not gather comprehensive system info: {ex.Message}");
    }
}


    void GoToPath(string path)
    {
        string[] parts = path.Split(' ', 2);
        string args = parts.Length > 1 ? parts[1] : "";

        if (string.IsNullOrWhiteSpace(args))
        {
            Output("ERROR", "Please specify a folder name.\n Usage: open or goto [folder_name] (e.g., open Documents)");   
            return;
        }

        string fullPath = Path.IsPathRooted(args) ? args : Path.Combine(currentPath, args);
        if (Directory.Exists(fullPath)) 
        {
            currentPath = fullPath;
            UpdateUI();
            Output("DIRECTORY CHANGED", $"Successfully moved to {Path.GetFileName(currentPath)}");
        }
        else
        {
            Output("ERROR", $"Folder '{args}' could not be found.");
        }
    }

}


