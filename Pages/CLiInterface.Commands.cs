using System.Diagnostics;
using CLISimplified.Classes;

namespace CLISimplified.Pages;

/// <summary>
/// Every command the app understands. To add one: call Registry.Add with a new AppCommand.
/// Help, quick-action buttons, suggestions and learn mode all pick it up automatically.
/// </summary>
public partial class CLiInterface
{
    /// <summary>Quotes a name for PowerShell when needed.</summary>
    private static string Q(string s) => s.Contains(' ') || s.Contains('\'') ? $"'{s.Replace("'", "''")}'" : s;

    private void RegisterCommands()
    {
        const string Moving = "Moving around", Files = "Files and folders", Finding = "Finding things",
            Computer = "Your computer", App = "This app", Advanced = "Advanced";

        // ── Moving around ─────────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "open", Aliases = new[] { "goto", "cd", "run", "openfile" }, Category = Moving,
            Summary = "Go into a folder, or open a file in its usual app",
            Usage = "open [folder or file]", Example = "open Documents",
            Arg = ArgKind.FileOrFolder, ButtonLabel = "Open a file or folder",
            ArgPrompt = "Type the name of a folder or file (or click one below), then press Enter.",
            PowerShell = a => File.Exists(Path.Combine(currentPath, Helper.SingleArg(a)))
                ? $"Invoke-Item {Q(Helper.SingleArg(a))}"
                : $"Set-Location {Q(Helper.SingleArg(a))}",
            Run = HandleOpen,
        });
        Registry.Add(new AppCommand
        {
            Name = "back", Aliases = new[] { "up", "moveup", "cd.." }, Category = Moving,
            Summary = "Go up to the folder that contains this one",
            ButtonLabel = "Go up one folder", PowerShell = _ => "Set-Location ..", Run = HandleMoveUp,
        });
        Registry.Add(new AppCommand
        {
            Name = "desktop", Category = Moving, Summary = "Jump to your Desktop", ButtonLabel = "Desktop",
            PowerShell = _ => "Set-Location $HOME\\Desktop",
            Run = _ => JumpToFolder(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "You're now on your Desktop."),
        });
        Registry.Add(new AppCommand
        {
            Name = "downloads", Category = Moving, Summary = "Jump to your Downloads folder", ButtonLabel = "Downloads",
            PowerShell = _ => "Set-Location $HOME\\Downloads",
            Run = _ => JumpToFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "You're now in your Downloads folder."),
        });
        Registry.Add(new AppCommand
        {
            Name = "documents", Category = Moving, Summary = "Jump to your Documents folder", ButtonLabel = "Documents",
            PowerShell = _ => "Set-Location $HOME\\Documents",
            Run = _ => JumpToFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "You're now in your Documents folder."),
        });
        Registry.Add(new AppCommand
        {
            Name = "where", Aliases = new[] { "showpath", "pwd" }, Category = Moving,
            Summary = "Show exactly where you are right now",
            PowerShell = _ => "Get-Location", Run = _ => CnvCommands.ShowDir(currentPath, ConsoleOutput),
        });
        Registry.Add(new AppCommand
        {
            Name = "copypath", Aliases = new[] { "copy" }, Category = Moving,
            Summary = "Copy this folder's location so you can paste it somewhere else",
            PowerShell = _ => "Get-Location | Set-Clipboard", Run = _ => CnvCommands.CopyCurrentDir(currentPath, ConsoleOutput),
        });

        // ── Files and folders ─────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "list", Aliases = new[] { "ls", "dir", "files", "show" }, Category = Files,
            Summary = "Show everything in this folder", ButtonLabel = "Show files",
            PowerShell = _ => "Get-ChildItem", Run = HandleList,
        });
        Registry.Add(new AppCommand
        {
            Name = "new", Aliases = new[] { "newfolder", "createfolder", "mkdir" }, Category = Files,
            Summary = "Make a new folder here", Usage = "new [folder name]", Example = "new Holiday Photos",
            Arg = ArgKind.Text, ButtonLabel = "New folder",
            ArgPrompt = "Type a name for the new folder, then press Enter.",
            PowerShell = a => $"New-Item -ItemType Directory -Name {Q(Helper.SingleArg(a))}",
            Run = HandleCreateFolder,
        });
        Registry.Add(new AppCommand
        {
            Name = "rename", Aliases = new[] { "ren" }, Category = Files,
            Summary = "Change the name of a file or folder", Usage = "rename [old name] [new name]",
            Example = "rename notes.txt ideas.txt",
            Arg = ArgKind.FileOrFolder, TakesTwoNames = true, ButtonLabel = "Rename",
            ArgPrompt = "Click (or type) what to rename, then type the new name. If a name has spaces, put it in \"quotes\".",
            PowerShell = a => Helper.SplitArgs(a) is { Count: 2 } n ? $"Rename-Item {Q(n[0])} {Q(n[1])}" : null,
            Run = HandleRename,
        });
        Registry.Add(new AppCommand
        {
            Name = "delete", Aliases = new[] { "del", "remove", "rm" }, Category = Files,
            Summary = "Move a file or folder to the Recycle Bin (I'll ask first)", Usage = "delete [name]",
            Example = "delete old notes.txt",
            Arg = ArgKind.FileOrFolder, ButtonLabel = "Delete",
            ArgPrompt = "Click (or type) the file or folder to delete. It goes to the Recycle Bin, and I'll ask you first.",
            PowerShell = a => $"Remove-Item {Q(Helper.SingleArg(a))}    (careful: this skips the Recycle Bin!)",
            Run = HandleDelete,
        });
        Registry.Add(new AppCommand
        {
            Name = "undo", Category = Files,
            Summary = "Take back your last rename, new folder or delete",
            Run = HandleUndo,
        });
        Registry.Add(new AppCommand
        {
            Name = "filter", Aliases = new[] { "only" }, Category = Files,
            Summary = "Show only one kind of file, like pdf or jpg", Usage = "filter [kind]", Example = "filter pdf",
            Arg = ArgKind.Text, ArgPrompt = "Type the kind of file to show, like pdf, jpg or docx, then press Enter.",
            PowerShell = a => $"Get-ChildItem -Filter *.{Helper.SingleArg(a).TrimStart('*', '.')}",
            Run = HandleFilter,
        });

        // ── Finding things ────────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "search", Aliases = new[] { "find" }, Category = Finding,
            Summary = "Look for a file here and in every folder inside", Usage = "search [part of a name]",
            Example = "search invoice",
            Arg = ArgKind.Text, ButtonLabel = "Find a file", CanBeStopped = true,
            ArgPrompt = "Type part of the name you're looking for, then press Enter. I'll look in this folder and every folder inside it.",
            PowerShell = a => $"Get-ChildItem -Recurse -Filter *{Helper.SingleArg(a)}*",
            Run = HandleSearch,
        });

        // ── Your computer ─────────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "storage", Aliases = new[] { "disk", "space" }, Category = Computer,
            Summary = "See how full this drive is", ButtonLabel = "Disk space",
            PowerShell = _ => $"Get-PSDrive {(Path.GetPathRoot(currentPath) ?? "C").TrimEnd(':', '\\')}",
            Run = _ => ShowStorage(),
        });
        Registry.Add(new AppCommand
        {
            Name = "info", Aliases = new[] { "system", "computer" }, Category = Computer,
            Summary = "Show details about this computer",
            PowerShell = _ => "Get-ComputerInfo", Run = _ => GetSystemInfo(),
        });
        Registry.Add(new AppCommand
        {
            Name = "time", Aliases = new[] { "date" }, Category = Computer, Summary = "Show today's date and the time",
            PowerShell = _ => "Get-Date",
            Run = _ => Helper.Output("TIME", DateTime.Now.ToString("F"), StaticScrollSpeed, ConsoleOutput),
        });
        Registry.Add(new AppCommand
        {
            Name = "weather", Category = Computer, Summary = "Show the weather (add a city, or leave blank for where you are)",
            Usage = "weather [city]", Example = "weather London", Arg = ArgKind.Text, ArgOptional = true,
            PowerShell = a => $"Invoke-RestMethod \"wttr.in/{Uri.EscapeDataString(a.Trim())}?format=3\"",
            Run = a => CnvCommands.GetWeather(a, ConsoleOutput),
        });

        // ── This app ──────────────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "help", Aliases = new[] { "what-can-i-do", "?" }, Category = App,
            Summary = "See everything I can do, or learn about one command", Usage = "help [command]",
            Example = "help rename", Arg = ArgKind.Text, ArgOptional = true, ButtonLabel = "Help",
            Run = HandleHelp,
        });
        Registry.Add(new AppCommand
        {
            Name = "history", Category = App, Summary = "Show the commands you've typed",
            PowerShell = _ => "Get-History", Run = _ => CnvCommands.ShowHistory(commandHistory, ConsoleOutput),
        });
        Registry.Add(new AppCommand
        {
            Name = "clear", Aliases = new[] { "cls" }, Category = App, Summary = "Clear the results for a fresh screen",
            PowerShell = _ => "Clear-Host",
            Run = _ => { CnvCommands.ClearConsole(ConsoleOutput); return Task.CompletedTask; },
        });
        Registry.Add(new AppCommand
        {
            Name = "stop", Aliases = new[] { "cancel" }, Category = App,
            Summary = "Stop a search or command that's taking too long", Run = HandleStop,
        });
        Registry.Add(new AppCommand
        {
            Name = "learn", Category = App,
            Summary = "Turn learn mode on or off (shows the real PowerShell commands)",
            Run = _ => { LearnSwitch.IsChecked = !LearnSwitch.IsChecked; return Task.CompletedTask; },
        });
        Registry.Add(new AppCommand
        {
            Name = "tip", Aliases = new[] { "tips" }, Category = App, Summary = "Show a helpful tip",
            Run = _ => Helper.Output("TIP", CnvCommands.GetRandomTip(), StaticScrollSpeed, ConsoleOutput),
        });
        Registry.Add(new AppCommand
        {
            Name = "exit", Aliases = new[] { "close", "quit" }, Category = App, Summary = "Close the app",
            PowerShell = _ => "exit", Run = _ => HandleExit(),
        });

        // ── Advanced ──────────────────────────────────────────────────
        Registry.Add(new AppCommand
        {
            Name = "powershell", Aliases = new[] { "ps" }, Category = Advanced,
            Summary = "Run a real PowerShell command (for experienced users)", Usage = "powershell [command]",
            Example = "powershell Get-Process", Arg = ArgKind.Text, CanBeStopped = true,
            ArgPrompt = "Type the PowerShell command to run, then press Enter.",
            Run = RunPowerShell,
        });
    }

    #region Command handlers
    private async Task HandleOpen(string args)
    {
        string target = Helper.SingleArg(args);

        string fullPath;
        try
        {
            // GetFullPath also resolves "..", so 'open ..' works like 'back'.
            fullPath = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(currentPath, target));
        }
        catch (Exception)
        {
            await Helper.Output("CAN'T OPEN THAT", $"'{target}' isn't a name I can open.", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        if (Directory.Exists(fullPath))
        {
            currentPath = fullPath;
            UpdateUI();
            await Helper.Output("OPENED FOLDER", $"You're now in <dir>{DisplayName(currentPath)}</>\n<dim>Choose 'Show files' or type</> <cmd>list</> <dim>to see what's inside.</>", StaticScrollSpeed, ConsoleOutput);
        }
        else if (File.Exists(fullPath))
        {
            await FileFolderOperations.OpenFile(fullPath, currentPath, ConsoleOutput);
        }
        else
        {
            string? close = Assist.ClosestName(target, currentPath);
            if (close != null)
            {
                await Helper.Output("NOT FOUND", $"There's nothing called '{target}' here. Did you mean <cmd>{close}</>?", StaticScrollSpeed, ConsoleOutput);
                ShowSuggestions(new List<Suggestion> { new($"open {close}", $"open {close}") });
            }
            else
            {
                await Helper.Output("NOT FOUND", $"There's nothing called '{target}' here.\n<dim>Choose 'Show files' to see what's in this folder.</>", StaticScrollSpeed, ConsoleOutput);
            }
        }
    }

    private async Task JumpToFolder(string targetPath, string successMessage)
    {
        if (!Directory.Exists(targetPath))
        {
            await Helper.Output("FOLDER NOT FOUND", $"I couldn't find that folder on this computer:\n<dim>{targetPath}</>", StaticScrollSpeed, ConsoleOutput);
            return;
        }
        currentPath = targetPath;
        UpdateUI();
        await Helper.Output("MOVED", successMessage, StaticScrollSpeed, ConsoleOutput);
    }

    private Task HandleMoveUp(string args)
    {
        FileFolderOperations.MoveUp(currentPath, ConsoleOutput);
        var parent = Directory.GetParent(currentPath);
        if (parent != null)
        {
            currentPath = parent.FullName;
            UpdateUI();
        }
        return Task.CompletedTask;
    }

    private Task HandleCreateFolder(string args)
    {
        string name = Helper.SingleArg(args);
        string? created = FileFolderOperations.CreateFolder(name, ConsoleOutput, currentPath);
        if (created != null)
        {
            Undo.Push($"made the folder '{name}'", () =>
            {
                if (!Directory.Exists(created))
                    throw new InvalidOperationException($"The folder '{name}' isn't there anymore.");
                if (Directory.EnumerateFileSystemEntries(created).Any())
                    throw new InvalidOperationException($"The folder '{name}' has things in it now, so I left it alone to keep them safe.");
                Directory.Delete(created);
                RefreshFolder();
                return $"Removed the new folder '{name}'.";
            });
        }
        RefreshFolder();
        return Task.CompletedTask;
    }

    private async Task HandleRename(string args)
    {
        var names = Helper.SplitArgs(args);
        if (names.Count != 2)
        {
            await Helper.Output("TWO NAMES NEEDED",
                "I need two names: what it's called now, and what to call it.\n" +
                " Example:  rename notes.txt ideas.txt\n" +
                " If a name has spaces, put it in quotes:  rename \"old name.txt\" \"new name.txt\"",
                StaticScrollSpeed, ConsoleOutput);
            return;
        }

        string oldName = names[0], newName = names[1];
        if (!FileFolderOperations.RenameItem(oldName, newName, currentPath, ConsoleOutput)) return;

        string oldPath = FileFolderOperations.ResolveChild(oldName, currentPath)!;
        string newPath = FileFolderOperations.ResolveChild(newName, currentPath)!;
        Undo.Push($"renamed '{oldName}' to '{newName}'", () =>
        {
            bool onlyCase = string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);
            if (!onlyCase && (File.Exists(oldPath) || Directory.Exists(oldPath)))
                throw new InvalidOperationException($"Something new called '{oldName}' is there now, so I can't change the name back.");

            if (File.Exists(newPath)) File.Move(newPath, oldPath);
            else if (Directory.Exists(newPath)) Directory.Move(newPath, oldPath);
            else throw new InvalidOperationException($"I can't find '{newName}' anymore.");

            RefreshFolder();
            return $"Changed the name back to '{oldName}'.";
        });
        RefreshFolder();
    }

    private async Task HandleDelete(string args)
    {
        string name = Helper.SingleArg(args);

        if (!RecycleBin.IsSupported)
        {
            await Helper.Output("SORRY", "Deleting only works on Windows.", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        string? fullPath = FileFolderOperations.ResolveChild(name, currentPath);
        bool isFolder = fullPath != null && Directory.Exists(fullPath);
        if (fullPath == null || (!isFolder && !File.Exists(fullPath)))
        {
            await Helper.Output("NOT FOUND", $"There's nothing called '{name}' in this folder.\n<dim>Choose 'Show files' to see what's here.</>", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        string what = isFolder ? "folder (and everything inside it)" : "file";
        bool confirmed = await DisplayAlert("Delete this?", $"Move the {what} '{name}' to the Recycle Bin?\n\nYou can get it back with Undo, or from the Recycle Bin.", "Yes, delete", "No, keep it");
        if (!confirmed)
        {
            await Helper.Output("DELETE", "<dim>OK, I didn't delete anything.</>", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        if (FileFolderOperations.DeleteItem(fullPath, ConsoleOutput))
        {
            Undo.Push($"deleted '{name}'", () =>
            {
                RecycleBin.Restore(fullPath);
                RefreshFolder();
                return $"Brought '{name}' back from the Recycle Bin.";
            });
        }
        RefreshFolder();
    }

    private async Task HandleUndo(string args)
    {
        if (!Undo.CanUndo)
        {
            await Helper.Output("UNDO", "<dim>There's nothing to undo right now.</>", StaticScrollSpeed, ConsoleOutput);
            return;
        }
        try
        {
            await Helper.Output("UNDONE", $"<ok>{Undo.UndoLast()}</>", StaticScrollSpeed, ConsoleOutput);
        }
        catch (Exception ex)
        {
            await Helper.Output("COULDN'T UNDO", ex.Message, StaticScrollSpeed, ConsoleOutput);
        }
    }

    private async Task HandleFilter(string args)
    {
        string ext = Helper.SingleArg(args);
        await Helper.Output("FILTERING", $"Showing only <b>{ext}</> files in <dir>{DisplayName(currentPath)}</>", StaticScrollSpeed, ConsoleOutput);
        await FileFolderOperations.FilterFiles(ext, currentPath, ConsoleOutput);
    }

    private async Task HandleList(string args)
    {
        await Helper.Output("WHAT'S IN " + DisplayName(currentPath), $"<dim>{currentPath}</>", StaticScrollSpeed, ConsoleOutput);
        await FileFolderOperations.ListFiles(currentPath, ConsoleOutput);
    }

    private async Task HandleSearch(string args)
    {
        string query = Helper.SingleArg(args);

        if (Path.GetPathRoot(currentPath) == currentPath)
            await Helper.Output("HEADS UP", "You're at the very top of the drive, so this search will look through EVERYTHING and may take a while.\n Click Stop if you get tired of waiting.", StaticScrollSpeed, ConsoleOutput);

        await Helper.Output("SEARCHING", $"Looking for <b>{query}</> in <dir>{DisplayName(currentPath)}</> and every folder inside it...\n<dim>Click Stop if it takes too long.</>", StaticScrollSpeed, ConsoleOutput);
        await FileFolderOperations.GlobalSearch(query, currentPath, ConsoleOutput, BeginOperation());
    }

    private async Task HandleHelp(string args)
    {
        string topic = Helper.SingleArg(args);
        if (topic.Length == 0)
        {
            await Helper.Output("HERE'S WHAT I CAN DO", Registry.BuildHelp(), StaticScrollSpeed, ConsoleOutput);
            return;
        }

        if (Registry.TryGet(topic, out var command))
        {
            await Helper.Output($"HELP: {command.Name}", Registry.Explain(command), StaticScrollSpeed, ConsoleOutput);
            return;
        }

        var guess = Registry.DidYouMean(topic);
        await Helper.Output("HELP", guess != null
                ? $"I don't know '{topic}', but here's '{guess.Name}':\n\n {Registry.Explain(guess)}"
                : $"I don't know '{topic}'. Type 'help' on its own to see everything I can do.",
            StaticScrollSpeed, ConsoleOutput);
    }

    private async Task HandleStop(string args)
    {
        if (_stoppableCount == 0)
        {
            await Helper.Output("STOP", "<dim>Nothing is running right now.</>", StaticScrollSpeed, ConsoleOutput);
            return;
        }
        _cts?.Cancel();
        await Helper.Output("STOP", "Stopping…", StaticScrollSpeed, ConsoleOutput);
    }

    private async Task HandleExit()
    {
        await Helper.Output("GOODBYE", "Closing now. Thanks for using File Assistant!", StaticScrollSpeed, ConsoleOutput);
        await Task.Delay(1000);
        CnvCommands.Exit();
    }

    private async Task RunPowerShell(string input)
    {
        try
        {
            await Helper.Output("POWERSHELL", $"<dim>Running</> <ps>{input}</>", StaticScrollSpeed, ConsoleOutput);
            string result = await PowerShellCommands.RunPowerShellCommand(input, currentPath, BeginOperation());
            await Helper.Output("POWERSHELL RESULT", string.IsNullOrWhiteSpace(result) ? "<dim>(it finished without printing anything)</>" : ColourPowerShell(result), StaticScrollSpeed, ConsoleOutput);
            RefreshFolder(); // the command may have changed files
        }
        catch (OperationCanceledException)
        {
            await Helper.Output("POWERSHELL", "<warn>Stopped.</>", StaticScrollSpeed, ConsoleOutput);
        }
    }

    /// <summary>PowerShell output as-is, with its error lines in red.</summary>
    private static string ColourPowerShell(string output) =>
        string.Join("\n", output.Split('\n').Select(line =>
            line.StartsWith("Error: ") ? $"<err>{line}</>" : line));

    private async Task GetSystemInfo()
    {
        var sb = new System.Text.StringBuilder();
        void Row(string label, string value) => sb.AppendLine($"<dim>{label.PadRight(17)}</>{value}");
        Row("Computer name", Environment.MachineName);
        Row("Signed in as", Environment.UserName);
        Row("Windows", $"{Environment.OSVersion.VersionString} ({(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")})");
        Row("Processor", Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "-");
        Row("Processor cores", Environment.ProcessorCount.ToString());
        using (var process = Process.GetCurrentProcess())
            Row("This app uses", $"{Helper.FormatBytes(process.WorkingSet64)} of memory");

        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        Row("Turned on for", $"{uptime.Days} days, {uptime.Hours} hours, {uptime.Minutes} minutes");

        await Helper.Output("ABOUT THIS COMPUTER", sb.ToString().TrimEnd(), StaticScrollSpeed, ConsoleOutput);
    }

    private async Task ShowStorage()
    {
        var drive = new DriveInfo(Path.GetPathRoot(currentPath) ?? "C:\\");
        if (!drive.IsReady)
        {
            await Helper.Output("DISK SPACE", $"Drive {drive.Name} isn't ready.", StaticScrollSpeed, ConsoleOutput);
            return;
        }

        double used = drive.TotalSize - drive.AvailableFreeSpace;
        double fraction = used / drive.TotalSize;
        const int width = 30;
        int filled = (int)Math.Round(fraction * width);
        // Green when there's room, amber when filling up, red when nearly full.
        string tag = fraction switch { > 0.95 => "err", > 0.85 => "warn", _ => "ok" };
        string verdict = fraction switch
        {
            > 0.95 => "Almost full. Try emptying the Recycle Bin or deleting old downloads.",
            > 0.85 => "Getting full. It might be time for a clear-out.",
            _ => "Plenty of room.",
        };
        string filledBar = new string('█', filled), emptyBar = new string('░', width - filled);

        await Helper.Output("DISK SPACE",
            $"Drive {drive.Name}\n" +
            $"<{tag}>{filledBar}</><dim>{emptyBar}</>  <{tag}>{fraction:P0} full</>\n" +
            $"{Helper.FormatBytes(used)} used, {Helper.FormatBytes(drive.AvailableFreeSpace)} free <dim>(out of {Helper.FormatBytes(drive.TotalSize)})</>\n" +
            $"<{tag}>{verdict}</>",
            StaticScrollSpeed, ConsoleOutput);
    }
    #endregion
}
