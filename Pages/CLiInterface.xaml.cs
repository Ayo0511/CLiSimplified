using CLISimplified.Classes;

namespace CLISimplified.Pages;

/// <summary>
/// The main screen. UI wiring lives here; the commands themselves are defined in CLiInterface.Commands.cs.
/// </summary>
public partial class CLiInterface : ContentPage
{
    // Start in My Documents by default
    string currentPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private readonly ConvenienceCommands CnvCommands;
    private readonly FileFolderOperations FileFolderOperations = new FileFolderOperations();
    public Helper Helper = new Helper();
    private readonly PowerShellCommands PowerShellCommands = new PowerShellCommands();
    private readonly CommandRegistry Registry = new CommandRegistry();
    private readonly UndoManager Undo = new UndoManager();
    private readonly InputAssist Assist;

    /// <summary>The coloured results area.</summary>
    private readonly OutputConsole ConsoleOutput;

    // Command history (↑ / ↓)
    private readonly List<string> commandHistory = new List<string>();
    private int _historyIndex;
    private string _draftBeforeHistory = "";

    // Long-running work (search, PowerShell) shares this so Stop can cancel it.
    private CancellationTokenSource? _cts;
    private int _busyCount;
    private int _stoppableCount;

    /// <summary>Text speed level: 0 instant, 1 fast, 2 normal, 3 slow.</summary>
    public int StaticScrollSpeed = 1;
    private bool _learnMode;

    // Suggestions under the input box
    private List<Suggestion> _suggestions = new();
    private int _suggestionIndex;
    private bool _keepSuggestions;

    private IDispatcherTimer? _cpuTimer;

    // Same palette as the Resources in CLiInterface.xaml
    private static readonly Color PrimaryText = Color.FromArgb("#D4D4D4");
    private static readonly Color MutedColor = Color.FromArgb("#8B8B8B");
    private static readonly Color FaintColor = Color.FromArgb("#5F5F5F");
    private static readonly Color AccentColor = Color.FromArgb("#4A88F7");
    private static readonly Color HoverColor = Color.FromArgb("#2A2A2A");
    private static readonly Color TokenColor = Color.FromArgb("#252525");

    public CLiInterface()
    {
        InitializeComponent();
        ConsoleOutput = new OutputConsole(ConsoleScroll, ConsoleLines);
        CnvCommands = new ConvenienceCommands(Helper, () => StaticScrollSpeed);
        RegisterCommands();
        Assist = new InputAssist(Registry);

        StaticScrollSpeed = Math.Clamp(LoadSetting("TextSpeed", 1), 0, Helper.SpeedNames.Length - 1);
        SpeedPicker.SelectedIndex = StaticScrollSpeed;
        _learnMode = LoadSetting("LearnMode", false);
        LearnSwitch.IsChecked = _learnMode;

        BuildQuickActions();
        Undo.Changed += UpdateUndoUI;
        UpdateUndoUI();
        UpdateUI();
        StartCpuMonitoring();

#if WINDOWS
        CommandEntry.HandlerChanged += HookKeyboard;
        HookKeyboard(null, EventArgs.Empty);
#endif

        _ = Helper.Output("WELCOME",
            "Hi! I help you find, open and organise your files.\n" +
            "Click an action on the left, or type what you want to do below and press Enter.\n" +
            "<dim>Not sure where to start? Type</> <cmd>help</>",
            StaticScrollSpeed, ConsoleOutput);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Start with the cursor in the command box, ready to type. Windows assigns initial focus
        // itself after the page appears, so wait for that to finish and then take focus.
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(400), () => CommandEntry.Focus());
    }

    #region Running commands
    private async void OnCommandEntered(object? sender, EventArgs e)
    {
        string input = CommandEntry.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(input)) return;

        CommandEntry.Text = "";
        HideHint();
        await ExecuteAsync(input);
    }

    private async Task ExecuteAsync(string input)
    {
        if (commandHistory.Count == 0 || commandHistory[^1] != input)
            commandHistory.Add(input);
        _historyIndex = commandHistory.Count;

        // Show what was run, like a real terminal.
        await Helper.Echo(input, ConsoleOutput);

        string[] parts = input.Split(' ', 2);
        string word = parts[0];
        string args = parts.Length > 1 ? parts[1].Trim() : "";

        if (!Registry.TryGet(word, out var command))
        {
            await ExplainUnknown(input, word, args);
            return;
        }

        // Missing information? Ask for it instead of showing an error.
        if (command.NeedsArg && string.IsNullOrEmpty(args))
        {
            PrepareCommand(command);
            return;
        }

        BeginBusy(command.CanBeStopped);
        try
        {
            await command.Run(args);
        }
        catch (Exception ex)
        {
            await Helper.Output("SOMETHING WENT WRONG", $"<err>I couldn't finish</> <cmd>{word}</>\n{ex.Message}", StaticScrollSpeed, ConsoleOutput);
        }
        finally
        {
            EndBusy(command.CanBeStopped);
        }

        if (_learnMode && command.PowerShell?.Invoke(args) is string ps)
            await Helper.Note($"<dim>In PowerShell:</>  <ps>{ps}</>", StaticScrollSpeed, ConsoleOutput);
    }

    /// <summary>Puts "command " in the box and tells the user what to type next.</summary>
    private void PrepareCommand(AppCommand command)
    {
        SetEntryText(command.Name + " ");
        ShowHint(command.ArgPrompt ?? $"Type what you want to {command.Name}, then press Enter.");
    }

    private async Task ExplainUnknown(string input, string word, string args)
    {
        var guess = Registry.DidYouMean(word);
        if (guess != null)
        {
            string corrected = string.IsNullOrEmpty(args) ? guess.Name : $"{guess.Name} {args}";
            await Helper.Output("NOT RECOGNISED",
                $"I don't know '{word}'. Did you mean <cmd>{guess.Name}</>? <dim>({guess.Summary})</>\n<dim>Choose the suggestion below to use it.</>",
                StaticScrollSpeed, ConsoleOutput);
            ShowSuggestions(new List<Suggestion> { new(corrected, corrected) });
            return;
        }

        bool looksLikePowerShell = word.Contains('-') || word.StartsWith('$');
        string message = $"I don't know how to '{word}' yet.\n<dim>Click an action on the left, or type</> <cmd>help</> <dim>to see everything I can do.</>";
        var options = new List<Suggestion> { new("help", "help") };

        if (looksLikePowerShell)
        {
            message += $"\n\n<dim>For experienced users: to run this as a PowerShell command, type</>  <cmd>powershell {input}</>";
            options.Add(new Suggestion($"powershell {input}", $"powershell {input}"));
        }

        await Helper.Output("NOT RECOGNISED", message, StaticScrollSpeed, ConsoleOutput);
        ShowSuggestions(options);
    }
    #endregion

    #region Busy / stop
    private CancellationToken BeginOperation()
    {
        if (_cts == null || _cts.IsCancellationRequested)
            _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    private void BeginBusy(bool stoppable)
    {
        _busyCount++;
        if (stoppable) _stoppableCount++;
        UpdateStatus();
    }

    private void EndBusy(bool stoppable)
    {
        _busyCount--;
        if (stoppable) _stoppableCount--;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        bool busy = _busyCount > 0;
        StatusLabel.Text = busy ? "Working..." : "Ready";
        StatusLabel.TextColor = busy ? AccentColor : MutedColor;
        StopButton.IsVisible = _stoppableCount > 0;
    }

    private async void OnStopClicked(object? sender, EventArgs e) => await HandleStop("");

    private void OnClearClicked(object? sender, EventArgs e) => CnvCommands.ClearConsole(ConsoleOutput);
    #endregion

    #region Quick actions, hint and suggestions
    private static readonly string[] QuickActionOrder =
    {
        "list", "open", "back", "search", "new", "rename", "delete", "desktop", "downloads", "documents", "storage", "help",
    };

    /// <summary>
    /// One row per action: the plain-English label on the left, and the command you'd type
    /// shown faintly on the right, so clicking also teaches the typed version.
    /// </summary>
    private void BuildQuickActions()
    {
        QuickActions.Children.Clear();

        foreach (var name in QuickActionOrder)
        {
            if (!Registry.TryGet(name, out var command) || command.ButtonLabel == null) continue;

            var row = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
                Padding = new Thickness(10, 7),
            };
            row.Add(new Label { Text = command.ButtonLabel, FontSize = 14, TextColor = PrimaryText, VerticalOptions = LayoutOptions.Center });
            row.Add(new Label { Text = command.Name, FontSize = 12, FontFamily = "Consolas", TextColor = FaintColor, VerticalOptions = LayoutOptions.Center }, 1);
            ToolTipProperties.SetText(row, command.Summary);

            MakeClickable(row, async () =>
            {
                if (command.NeedsArg) PrepareCommand(command);
                else await ExecuteAsync(command.Name);
            });
            QuickActions.Add(row);
        }
    }

    /// <summary>Tap handler plus a subtle background on hover.</summary>
    private static void MakeClickable(View view, Func<Task> onTap, Color? normalBackground = null)
    {
        var normal = normalBackground ?? Colors.Transparent;
        view.BackgroundColor = normal;

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await onTap();
        view.GestureRecognizers.Add(tap);

        var hover = new PointerGestureRecognizer();
        hover.PointerEntered += (_, _) => view.BackgroundColor = HoverColor;
        hover.PointerExited += (_, _) => view.BackgroundColor = normal;
        view.GestureRecognizers.Add(hover);
    }

    private void ShowHint(string text)
    {
        HintLabel.Text = text;
        HintLabel.IsVisible = true;
    }

    private void HideHint() => HintLabel.IsVisible = false;

    private void OnCommandTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.NewTextValue)) HideHint();
        if (_keepSuggestions) return; // cycling through suggestions with Tab

        _suggestionIndex = 0;
        ShowSuggestions(Assist.GetSuggestions(e.NewTextValue ?? "", currentPath));
    }

    private void ShowSuggestions(List<Suggestion> suggestions)
    {
        _suggestions = suggestions;
        SuggestionsBar.Children.Clear();
        // The row keeps its space even when empty, so the input box doesn't jump around.
        if (suggestions.Count == 0) return;

        SuggestionsBar.Children.Add(new Label { Text = "Suggestions", FontSize = 12, TextColor = FaintColor, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 4, 0) });
        foreach (var suggestion in suggestions)
        {
            var token = new Label
            {
                Text = suggestion.Label,
                FontSize = 13,
                FontFamily = "Consolas",
                TextColor = PrimaryText,
                Padding = new Thickness(8, 4),
                VerticalOptions = LayoutOptions.Center,
            };
            MakeClickable(token, () => { ApplySuggestion(suggestion, keepList: false); return Task.CompletedTask; }, TokenColor);
            SuggestionsBar.Children.Add(token);
        }
    }

    private void ApplySuggestion(Suggestion suggestion, bool keepList)
    {
        _keepSuggestions = keepList;
        SetEntryText(suggestion.FillText);
        _keepSuggestions = false;
    }

    /// <summary>Tab: use the suggestion. With several, each Tab moves to the next one.</summary>
    private void AcceptSuggestion()
    {
        if (_suggestions.Count == 0) return;
        if (_suggestions.Count == 1)
        {
            ApplySuggestion(_suggestions[0], keepList: false);
            return;
        }
        var suggestion = _suggestions[_suggestionIndex % _suggestions.Count];
        _suggestionIndex++;
        ApplySuggestion(suggestion, keepList: true);
    }

    private void SetEntryText(string text)
    {
        CommandEntry.Text = text;
        CommandEntry.Focus();
        CommandEntry.CursorPosition = text.Length;
    }
    #endregion

    #region Keyboard: ↑ ↓ history, Tab completion, Esc
    private void ShowPreviousCommand()
    {
        if (commandHistory.Count == 0) return;
        if (_historyIndex >= commandHistory.Count) _draftBeforeHistory = CommandEntry.Text ?? "";
        if (_historyIndex > 0) _historyIndex--;
        SetEntryText(commandHistory[_historyIndex]);
    }

    private void ShowNextCommand()
    {
        if (_historyIndex >= commandHistory.Count) return;
        _historyIndex++;
        SetEntryText(_historyIndex == commandHistory.Count ? _draftBeforeHistory : commandHistory[_historyIndex]);
    }

#if WINDOWS

    private void HookKeyboard(object? sender, EventArgs e)
    {
        if (CommandEntry.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.TextBox textBox)
        {
            textBox.PreviewKeyDown -= OnEntryKeyDown;
            textBox.PreviewKeyDown += OnEntryKeyDown;
            // Put the cursor in the command box once Windows has actually created it.
            textBox.Loaded += (_, _) => textBox.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        }
    }

    private void OnEntryKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Up:
                ShowPreviousCommand();
                e.Handled = true;
                break;
            case Windows.System.VirtualKey.Down:
                ShowNextCommand();
                e.Handled = true;
                break;
            case Windows.System.VirtualKey.Tab:
                AcceptSuggestion();
                e.Handled = true;
                break;
            case Windows.System.VirtualKey.Escape:
                CommandEntry.Text = "";
                e.Handled = true;
                break;
        }
    }
#endif
    #endregion

    #region Where am I (header) and undo
    /// <summary>Refreshes everything that depends on the current folder.</summary>
    private void UpdateUI()
    {
        FolderTitle.Text = DisplayName(currentPath);
        BuildBreadcrumb();
        UpdateStorageProgress(currentPath);
        RefreshFolder();
    }

    /// <summary>Call after anything in the current folder changes.</summary>
    private void RefreshFolder()
    {
        Assist.Invalidate();
        UpdateFolderStats();
    }

    private static string DisplayName(string path)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrEmpty(name) ? path : name;
    }

    private void BuildBreadcrumb()
    {
        Breadcrumb.Children.Clear();

        var segments = new List<(string Label, string Path)>();
        for (var dir = new DirectoryInfo(currentPath); dir != null; dir = dir.Parent)
            segments.Insert(0, (dir.Parent == null ? dir.FullName.TrimEnd('\\', '/') : dir.Name, dir.FullName));

        for (int i = 0; i < segments.Count; i++)
        {
            if (i > 0)
                Breadcrumb.Children.Add(new Label { Text = "\\", FontSize = 13, TextColor = FaintColor, VerticalOptions = LayoutOptions.Center });

            var (label, path) = segments[i];
            bool isCurrent = i == segments.Count - 1;
            var segment = new Label
            {
                Text = label,
                FontSize = 13,
                TextColor = isCurrent ? PrimaryText : MutedColor,
                VerticalOptions = LayoutOptions.Center,
            };

            if (!isCurrent)
            {
                // Earlier folders are clickable: hover brightens them like a link.
                var tap = new TapGestureRecognizer();
                tap.Tapped += async (_, _) => await ExecuteAsync($"open {path}");
                segment.GestureRecognizers.Add(tap);
                var hover = new PointerGestureRecognizer();
                hover.PointerEntered += (_, _) => { segment.TextColor = AccentColor; segment.TextDecorations = TextDecorations.Underline; };
                hover.PointerExited += (_, _) => { segment.TextColor = MutedColor; segment.TextDecorations = TextDecorations.None; };
                segment.GestureRecognizers.Add(hover);
                ToolTipProperties.SetText(segment, $"Go back to {label}");
            }
            Breadcrumb.Children.Add(segment);
        }
    }

    private void UpdateUndoUI()
    {
        UndoLabel.TextColor = Undo.CanUndo ? PrimaryText : FaintColor;
        UndoDescription.TextColor = Undo.CanUndo ? MutedColor : FaintColor;
        UndoDescription.Text = Undo.NextDescription is string description
            ? $"You {description}."
            : "Nothing to undo yet.";
    }

    private async void OnUndoTapped(object? sender, TappedEventArgs e)
    {
        if (Undo.CanUndo) await ExecuteAsync("undo");
    }

    private void OnUndoPointerEntered(object? sender, PointerEventArgs e)
    {
        if (Undo.CanUndo) UndoRow.BackgroundColor = HoverColor;
    }

    private void OnUndoPointerExited(object? sender, PointerEventArgs e) => UndoRow.BackgroundColor = Colors.Transparent;
    #endregion

    #region Settings
    private void OnSpeedChanged(object? sender, EventArgs e)
    {
        if (SpeedPicker.SelectedIndex < 0) return;
        StaticScrollSpeed = SpeedPicker.SelectedIndex;
        SaveSetting("TextSpeed", StaticScrollSpeed);
    }

    private async void OnLearnToggled(object? sender, CheckedChangedEventArgs e)
    {
        if (_learnMode == e.Value) return;
        _learnMode = e.Value;
        SaveSetting("LearnMode", _learnMode);
        await Helper.Note(_learnMode
                ? "Learn mode is on. After each action I'll show you the real PowerShell command that does the same thing."
                : "Learn mode is off.",
            StaticScrollSpeed, ConsoleOutput);
    }

    private static T LoadSetting<T>(string key, T fallback)
    {
        try { return Preferences.Default.Get(key, fallback); }
        catch { return fallback; }
    }

    private static void SaveSetting<T>(string key, T value)
    {
        try { Preferences.Default.Set(key, value); }
        catch { /* settings just won't be remembered */ }
    }
    #endregion

    #region Sidebar stats
    /// <summary>Green when fine, amber when getting high, red when nearly maxed out.</summary>
    private static Color LevelColor(double value, double warnAt, double badAt) =>
        value >= badAt ? OutputConsole.Red : value >= warnAt ? OutputConsole.Amber : OutputConsole.Green;

    public void UpdateStorageProgress(string path)
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(path) ?? "C:\\");
            if (drive.IsReady)
            {
                double total = drive.TotalSize;
                double used = total - drive.AvailableFreeSpace;
                StorageBar.Progress = used / total;
                StorageBar.ProgressColor = LevelColor(used / total, warnAt: 0.85, badAt: 0.95);
                SidebarStorage.Text = $"{used / total:P0} full";
                ToolTipProperties.SetText(SidebarStorage, $"{Helper.FormatBytes(used)} used of {Helper.FormatBytes(total)}");
            }
        }
        catch
        {
            StorageBar.Progress = 0;
            SidebarStorage.Text = "--";
        }
    }

    /// <summary>Counts items in the current folder and the size of the files directly inside it.</summary>
    private async void UpdateFolderStats()
    {
        string path = currentPath;
        SidebarFolderCount.Text = "…";
        SidebarFolderSize.Text = "…";
        try
        {
            var (count, bytes) = await Task.Run(() =>
            {
                var options = new EnumerationOptions { IgnoreInaccessible = true };
                int c = 0;
                long b = 0;
                foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
                {
                    c++;
                    if (info is FileInfo fi) b += fi.Length;
                }
                return (c, b);
            });

            if (path != currentPath) return; // moved on while counting
            SidebarFolderCount.Text = count.ToString("N0");
            SidebarFolderSize.Text = Helper.FormatBytes(bytes);
        }
        catch
        {
            if (path != currentPath) return;
            SidebarFolderCount.Text = "--";
            SidebarFolderSize.Text = "--";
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
            double cpuUsage = Math.Clamp(CpuHelper.GetCpuUsage(), 0.0, 1.0);
            CpuBar.Progress = cpuUsage;
            CpuBar.ProgressColor = LevelColor(cpuUsage, warnAt: 0.6, badAt: 0.85);
            SidebarCpu.Text = $"{cpuUsage * 100:F0}%";
        }
        catch { }
    }
    #endregion
}
