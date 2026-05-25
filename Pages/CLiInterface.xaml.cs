using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;


using System.Threading;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using CLISimplified.Classes;
using System.Collections.ObjectModel;

namespace CLISimplified.Pages;

public partial class CLiInterface : ContentPage
{
    // Start in My Documents by default
    string currentPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private ConvenienceCommands CnvCommands = new ConvenienceCommands();
    private FileFolderOperations FileFolderOperations = new FileFolderOperations();
    public Helper Helper = new Helper();
    private PowerShellCommands PowerShellCommands = new PowerShellCommands();

    public ObservableCollection<string> Commands { get; set; } = new ObservableCollection<string>{  "list", "search", "filter","history","clear","desktop","downloads","documents","back","info","showpath","weather","tip","copy" };
    private static List<string> commandHistory = new List<string>();

    CancellationTokenSource  _cts;

    private Dictionary<string, Func<string, Task>> _commandRegistry = new();

    public int StaticScrollSpeed; // Default scroll speed for typewriter effect (lower is faster)

    private IDispatcherTimer _cpuTimer;


    public CLiInterface()
    {
        InitializeComponent();
        UpdateUI();
        this.BindingContext = this;
        _= Helper.Output("WELCOME", $"Ready to manage your files. Type 'help' to start. \n{currentPath}", StaticScrollSpeed, ConsoleOutput); 
        _cts = new CancellationTokenSource();
        InitializeCommands();
       
     
        StaticScrollSpeed = (int)ScrollSpeedSlider.Value;

        UpdateStorageProgress(currentPath);
        StartCpuMonitoring();
    }

 

    private void InitializeCommands()
    {
        _commandRegistry = new Dictionary<string, Func<string, Task>>
    {
        // Convenience commands
        { "help",          async (args) => await CnvCommands.Help(ConsoleOutput) },
        { "what-can-i-do", async (args) => await CnvCommands.Help(ConsoleOutput) },

        { "history",       async (args) => await CnvCommands.ShowHistory(commandHistory, ConsoleOutput) },
        { "clear",         async (args) => ConsoleOutput.Text = "" },
        { "info",          async (args) => await GetSystemInfo() },
        { "showpath",      async (args) => await CnvCommands.ShowDir(currentPath, ConsoleOutput) },
        { "copypath",      async (args) => await CnvCommands.CopyCurrentDir(currentPath, ConsoleOutput) },
        { "copy",          async (args) => await CnvCommands.CopyCurrentDir(currentPath, ConsoleOutput) },
        { "weather",       async (args) => await CnvCommands.GetWeather(args, ConsoleOutput) },
        { "tip",           async (args) => await Helper.Output("TIP: ", CnvCommands.GetRandomTip(), StaticScrollSpeed, ConsoleOutput) },
        { "exit",        async (args) => await HandleExit()  },
        { "close",        async (args) => await HandleExit()  },
            


        // Navigation
        { "desktop",       async (args) => await JumpToFolder(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "You are now on your Desktop.") },
        { "downloads",     async (args) => await JumpToFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "You are now in your Downloads folder.") },
        { "documents",     async (args) => await JumpToFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents"), "You are now in your Documents folder.") },

        { "back",          async (args) => await HandleMoveUp(args) },
        { "moveup",        async (args) => await HandleMoveUp(args) },
        { "open",          async (args) => await HandleGoTo(args) },
        { "goto",          async (args) => await HandleGoTo(args) },

        // File operations
        { "list",          async (args) => { await HandleList(args); } },
        { "ls",            async (args) => { await HandleList(args); } },
        { "new",           async (args) => FileFolderOperations.CreateFolder(args, ConsoleOutput, currentPath) },
        { "createfolder",  async (args) => FileFolderOperations.CreateFolder(args, ConsoleOutput, currentPath) },
        { "rename",        async (args) => await HandleRename(args) },
        { "run",           async (args) => await HandleRun(args) },
        { "openfile",      async (args) => await HandleRun(args) },
        { "filter",        async (args) => await HandleFilter(args) },
        
        // Search
        { "search",        async (args) => await HandleSearch(args) },
        { "find",          async (args) => await HandleSearch(args) },
       
    };
    }

    private async void OnCommandEntered(object sender, EventArgs e)
    {
        string input = CommandEntry.Text?.Trim() ?? "";
      
        if (string.IsNullOrWhiteSpace(input)) return;
       
        CommandEntry.Text = "";
        commandHistory.Add(input);

        string[] parts = input.Split(' ', 2);
        string command = parts[0].ToLower();
        string args = parts.Length > 1 ? parts[1] : "";

       
        if (_commandRegistry.TryGetValue(command, out var commandAction))
        {
            try
            {
                await commandAction(args);
            }
            catch (Exception ex)
            {
                await Helper.Output("ERROR", $"Failed to execute '{command}': {ex.Message}", StaticScrollSpeed, ConsoleOutput);
            }
        }
        else
        {       
            var entireOutput = new System.Text.StringBuilder();

            // 2. Accumulate the lines quietly in the background
            var progress = new Progress<string>(line =>
            {
                entireOutput.Append(line);
            });

            try
            {
                
                ConsoleOutput.Text = "Running external command...";
                await  Task.Delay(500); 

             
               
            
                await PowerShellCommands.RunPowerShellCommand(input, progress, ConsoleOutput, currentPath);


                ConsoleOutput.Text = "";
                await Helper.Output("POWERSHELL OUTPUT", entireOutput.ToString(), StaticScrollSpeed, ConsoleOutput);
            }
            catch (Exception ex)
            {
                await Helper.Output("ERROR", ex.Message + Environment.NewLine+"try typing 'help'", StaticScrollSpeed, ConsoleOutput);
            }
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


private async Task GetSystemInfo()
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

        await Helper.Output("SYSTEM INFO", sb.ToString(), StaticScrollSpeed, ConsoleOutput);
    }
    catch (Exception ex)
    {
        await Helper.Output("ERROR", $"Could not gather comprehensive system info: {ex.Message}", StaticScrollSpeed, ConsoleOutput);
    }
}


   async Task GoToPath(string path)
    {
        string[] parts = path.Split(' ', 2);
        string args = parts.Length > 1 ? parts[1] : "";

        if (string.IsNullOrWhiteSpace(args))
        {
           await Helper.Output("ERROR", "Please specify a folder name.\n Usage: open or goto [folder_name] (e.g., open Documents)", StaticScrollSpeed, ConsoleOutput);   
            return;
        }

        string fullPath = Path.IsPathRooted(args) ? args : Path.Combine(currentPath, args);
        if (Directory.Exists(fullPath)) 
        {
            currentPath = fullPath;
            UpdateUI();
            await Helper.Output("DIRECTORY CHANGED", $"Successfully moved to {Path.GetFileName(currentPath)}", StaticScrollSpeed, ConsoleOutput);
        }
        else
        {
            await Helper.Output("ERROR", $"Folder '{args}' could not be found.", StaticScrollSpeed, ConsoleOutput);
        }
    }






    // Sidebar Methods
    #region
    public void UpdateStorageProgress(string currentPath)
  {
    try
    {     
        string driveRoot = Path.GetPathRoot(currentPath);
        var drive = new DriveInfo(driveRoot);

        if (drive.IsReady)
        {
          
            double totalSpace = drive.TotalSize;
            double freeSpace = drive.AvailableFreeSpace;
            double usedSpace = totalSpace - freeSpace;

           
            double progressValue = usedSpace / totalSpace;

           
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StorageBar.Progress = progressValue;
                SidebarStorage.Text = $"{totalSpace / (1024.0 * 1024.0 * 1024.0):F1} GB";
              
            });
        }
    }
    catch
    {
        // Fallback if the drive isn't ready or accessible
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StorageBar.Progress = 0;
        });
    }
}
   
    public void StartCpuMonitoring()
    {
        _cpuTimer = Dispatcher.CreateTimer();
        _cpuTimer.Interval = TimeSpan.FromMilliseconds(1000);
        _cpuTimer.Tick += (s, e) => UpdateCpu();
        _cpuTimer.Start();
    }

    public void UpdateCpu()
    {
        try
        {
            double cpuUsage = CpuHelper.GetCpuUsage();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                CpuBar.Progress = Math.Clamp(cpuUsage, 0.0, 1.0);
                SidebarCpu.Text = $"{cpuUsage * 100:F1}%";
            });
        }
        catch { }
    }

    #endregion


    // ==========================================
    // HELPER METHODS (Must live inside this class)
    // ==========================================
    #region
    private async Task JumpToFolder(string targetPath, string successMessage)
    {
        currentPath = targetPath;
        UpdateUI();
        await Helper.Output("JUMPED", successMessage, StaticScrollSpeed, ConsoleOutput);
    }

    private async Task HandleMoveUp(string args)
    {
        FileFolderOperations.MoveUp(args, currentPath, ConsoleOutput);
        var parent = Directory.GetParent(currentPath);
        if (parent != null) currentPath = parent.FullName;
        UpdateUI();
    }

    private async Task HandleGoTo(string args)
    {
        if (string.IsNullOrEmpty(args))
        {
            await Helper.Output("ERROR", "Where do you want to go? Usage: open [folder name]", StaticScrollSpeed, ConsoleOutput);
            return;
        }
        await GoToPath(args);
    }

    private async Task HandleRename(string args)
    {
        if (string.IsNullOrEmpty(args))
        {
            await Helper.Output("ERROR", "Usage: rename [oldname] [newname]", StaticScrollSpeed, ConsoleOutput);
        }
        else
        {
            FileFolderOperations.RenameItem(args, currentPath, ConsoleOutput);
        }
    }

    private async Task HandleRun(string args)
    {
        if (string.IsNullOrEmpty(args))
        {
             await Helper.Output("ERROR", "Which file should I run?", StaticScrollSpeed, ConsoleOutput);
        }
        else
        {
            FileFolderOperations.OpenFile(args, currentPath, ConsoleOutput);
        }
    }

    private async Task HandleFilter(string args)
    {
        if (string.IsNullOrEmpty(args))
        {
            await Helper.Output("ERROR", "Please specify an extension.\nUsage: filter [extension] (e.g., filter pdf)", StaticScrollSpeed, ConsoleOutput);
        }
        else
        {
           await Helper.Output("FILTERING", $"Showing only '{args}' files...", StaticScrollSpeed, ConsoleOutput);
            await Task.Delay(1);
            await FileFolderOperations.FilterFiles(args, currentPath, ConsoleOutput);
        }
    }

    private async Task HandleList(string args)
    {
        await Helper.Output("FOLDER CONTENTS", $"Location: {Path.GetFileName(currentPath)}", StaticScrollSpeed, ConsoleOutput);
        await Task.Delay(1);
        await FileFolderOperations.ListFiles(currentPath, ConsoleOutput);
    }

    private async Task HandleSearch(string args)
    {
        if (string.IsNullOrEmpty(args))
        {
            await Helper.Output("ERROR", "What should I look for?\n Usage: search [name]", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        if (Path.GetPathRoot(currentPath) == currentPath)
        {
            await Helper.Output("SYSTEM", "⚠️ You are at the Root. Searching the ENTIRE drive will take some time...", StaticScrollSpeed, ConsoleOutput);
        }

        await Helper.Output("GLOBAL SEARCH", $"Searching for '{args}'...", StaticScrollSpeed, ConsoleOutput);
        await FileFolderOperations.GlobalSearch(args, currentPath, ConsoleOutput, _cts.Token);
    }


    private async Task HandleExit()
    {
        await Helper.Output("GOODBYE", "Exiting the application. Thanks for using CLISimplified!", StaticScrollSpeed, ConsoleOutput);
        await Task.Delay(1000); //pause
       
        CnvCommands.Exit();
    }



    private void CollectionView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      
        if (e.CurrentSelection != null && e.CurrentSelection.Count > 0)
       {
       
        if (e.CurrentSelection[0] is string selectedCommand)
        {
            CommandEntry.Text = selectedCommand;
                CommandsCollectionView.SelectedItem = null; // Clear selection 
            }
    }
    }

    

    private void ScrollSpeedSlider_ValueChanged(object sender, ValueChangedEventArgs e)
    {
        StaticScrollSpeed = (int)Math.Round(e.NewValue);
       // DisplayAlert("Scroll Speed Updated", $"Typewriter scroll speed set to {StaticScrollSpeed} ms per character.", "OK");
    }
}
#endregion







