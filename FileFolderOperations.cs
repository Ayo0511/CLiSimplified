using System.Text;

namespace CLISimplified
{
    public class FileFolderOperations
    {


        public void CreateFolder(string command, Editor output, string currentPath)
        {
            string folderName = command.Trim();

            // Remove "new" prefix if present
            if (folderName.StartsWith("new ", StringComparison.OrdinalIgnoreCase))
                folderName = folderName[4..].Trim();

            if (string.IsNullOrWhiteSpace(folderName))
            {
                ConsoleOutput("❌ Error: No folder name provided.", output);
                return;
            }

            // Validate folder name
            if (folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                ConsoleOutput("❌ Error: Invalid folder name.", output);
                return;
            }

            string path = Path.Combine(currentPath, folderName);

            if (Directory.Exists(path))
            {
                ConsoleOutput("⚠️ Warning: Folder already exists!", output);
                return;
            }

            Directory.CreateDirectory(path);
            ConsoleOutput($"✅ Success: Folder '{folderName}' created.", output);
        }

        public void DeleteFolder(string command, string currentPath, Editor editor)
        {
            string[] parts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 2)
            {
                ConsoleOutput("❌ Error: No folder name provided.", editor);
                return;
            }
            string folderName = parts[1];
            string FolderPath = Path.Combine(currentPath, folderName);
            if (Directory.Exists(FolderPath))
            {
                Directory.Delete(FolderPath, true);
                ConsoleOutput($"🗑️ Deleted: {folderName}", editor);
            }
            else
            {
                ConsoleOutput("❌ Error: Folder does not exist!", editor);
            }
        }



        public async Task ListFiles(string currentPath, Editor output)
        {
            int dirCount = 0;
            int fileCount = 0;

            // Pre-allocate — avoids repeated reallocs on large directories
            var buffer = new StringBuilder(4096);
            var flushBuffer = new List<string>(50);

            async Task FlushToUI()
            {
                if (flushBuffer.Count == 0) return;

                // Snapshot and clear before crossing to main thread
                string chunk = string.Join(Environment.NewLine, flushBuffer) + Environment.NewLine;
                flushBuffer.Clear();

                await MainThread.InvokeOnMainThreadAsync(() => output.Text += chunk);
            }

            try
            {
                // Single pass — dirs then files, same flush logic
                var entries = Directory.EnumerateDirectories(currentPath)
                                       .Select(d => (label: $" 📁 📂 [DIR]  {Path.GetFileName(d).ToUpper()}", isDir: true))
                                       .Concat(
                                           Directory.EnumerateFiles(currentPath)
                                                    .Select(f => (label: $" 📄 [FILE] {Path.GetFileName(f)}", isDir: false))
                                       );

                await Task.Run(async () =>
                {
                    foreach (var (label, isDir) in entries)
                    {
                        flushBuffer.Add(label);

                        if (isDir) dirCount++;
                        else fileCount++;

                        if (flushBuffer.Count >= 50)
                            await FlushToUI();
                    }
                });

                // Final flush + summary
                flushBuffer.Add("________________________________________________");
                flushBuffer.Add($" TOTAL: {dirCount} folders, {fileCount} files");
                await FlushToUI();

                await MainThread.InvokeOnMainThreadAsync(() =>
                    output.CursorPosition = output.Text.Length);
            }
            catch (Exception ex)
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                    output.Text += $"  ❌ Error: {ex.Message}{Environment.NewLine}");
            }
        }




        public void MoveUp(string command, string path, Editor editor)
        {
            var parent = Directory.GetParent(path);
            if (parent is not null)
            {
                ConsoleOutput($"⬆️ Moved up to: {parent.Name}", editor);
            }
            else
            {
                ConsoleOutput("🛑 You are already at the root directory.", editor);
            }
        }
        public void SearchItems(string query, string currentPath, Editor Output)
        {
            try
            {
                // Search top-level files and folders for the text
                var results = Directory.GetFileSystemEntries(currentPath, $"*{query}*");

                ConsoleOutput($"🔍 SEARCH RESULTS FOR '{query}':", Output);
                if (results.Length == 0) ConsoleOutput("   (No matches found)", Output);

                foreach (var path in results)
                {
                    bool isDir = Directory.Exists(path);
                    string icon = isDir ? "📁" : "📄";
                    ConsoleOutput($"   ∟ {icon} {Path.GetFileName(path)}", Output);
                }
            }
            catch (Exception ex) { ConsoleOutput($"❌ Search failed: {ex.Message}", Output); }
        }


        public void RenameItem(string command, string currentPath, Editor Output)
        {
            // Expected: rename "oldname" "newname"
            // Simple split for now, but handling quotes is better for non-devs
            string[] parts = command.Split(' ', 3);
            if (parts.Length < 3)
            {
                ConsoleOutput("❌ Usage: rename [old_name] [new_name]", Output);
                return;
            }

            string oldPath = Path.Combine(currentPath, parts[1]);
            string newPath = Path.Combine(currentPath, parts[2]);

            try
            {
                if (File.Exists(oldPath))
                {
                    File.Move(oldPath, newPath);
                    ConsoleOutput($"✅ File renamed to {parts[2]}", Output);
                }
                else if (Directory.Exists(oldPath))
                {
                    Directory.Move(oldPath, newPath);
                    ConsoleOutput($"✅ Folder renamed to {parts[2]}", Output);
                }
                else
                {
                    ConsoleOutput("❌ Item not found.", Output);
                }
            }
            catch (Exception ex) { ConsoleOutput($"❌ Error: {ex.Message}", Output); }
        }


        public async void OpenFile(string fileName, string currentPath, Editor Output)
        {
            string fullPath = Path.Combine(currentPath, fileName);
            if (File.Exists(fullPath))
            {
                ConsoleOutput($"🚀 Opening {fileName}...", Output);
                // MAUI built-in way to open files in default apps (Word, PDF reader, etc)
                await Launcher.Default.OpenAsync(new OpenFileRequest
                {
                    File = new ReadOnlyFile(fullPath)
                });
            }
            else
            {
                ConsoleOutput("❌ File not found.", Output);
            }
        }


        public async Task FilterFiles(string extension, string currentPath, Editor Output)
        {
            StringBuilder sb = new StringBuilder();
            int matchCount = 0;

            // Clean up the extension input (e.g., "pdf" or ".pdf")
            string cleanExt = extension.StartsWith(".") ? extension : "." + extension;

            try
            {
                await Task.Run(() =>
                {
                    // We use a search pattern like "*.pdf"
                    foreach (var file in Directory.EnumerateFiles(currentPath, "*" + cleanExt))
                    {
                        sb.AppendLine($"  📄 [MATCH] {Path.GetFileName(file)}");
                        matchCount++;

                        // Push to UI every 50 items for speed
                        if (matchCount % 50 == 0)
                        {
                            string partial = sb.ToString();
                            sb.Clear();
                            MainThread.BeginInvokeOnMainThread(() => Output.Text += partial);
                        }
                    }
                });

                if (matchCount == 0)
                {
                    sb.AppendLine($"  ⚠️ No files found ending in '{cleanExt}'");
                }
                else
                {
                    sb.AppendLine("________________________________________________");
                    sb.AppendLine($" ✅ Found {matchCount} files matching '{cleanExt}'");
                }

                string final = sb.ToString();
                MainThread.BeginInvokeOnMainThread(() => {
                    Output.Text += final;
                    Output.CursorPosition = Output.Text.Length;
                });
            }
            catch (Exception ex)
            {
                MainThread.BeginInvokeOnMainThread(() => Output.Text += $"  ❌ Filter failed: {ex.Message}\n");
            }
        }





        // Safe Global Search: Searches current folder and ALL subfolders
        // Added CancellationToken to stop the search midway
        public async Task GlobalSearch(string query, string currentPath, Editor Output, CancellationToken token)
        {
            StringBuilder sb = new StringBuilder();
            int matchCount = 0;
            //consoleOutput.Text += $"[GLOBAL SEARCH] Searching for '{args}'...\n";
         //   consoleOutput.Text += "----------------------------------------\n";

            try
            {
                await Task.Run(() =>
                {
                    var options = new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        AttributesToSkip = FileAttributes.System
                    };

                    foreach (var file in Directory.EnumerateFiles(currentPath, $"*{query}*", options))
                    {
                        // CHECK FOR CANCELLATION
                        if (token.IsCancellationRequested) return;

                        matchCount++;
                        string relativePath = file.Replace(currentPath, "");
                        sb.AppendLine($"  🔍 FOUND: ...{relativePath}");

                        if (matchCount % 30 == 0)
                        {
                            string partial = sb.ToString();
                            sb.Clear();
                            MainThread.BeginInvokeOnMainThread(() => Output.Text += partial);
                        }
                    }
                }, token);

                if (token.IsCancellationRequested) return;

                sb.AppendLine("________________________________________________");
                sb.AppendLine(matchCount > 0 ? $" ✅ Search complete. Found {matchCount} matches." : $" ⚠️ No files matching '{query}' were found.");

                MainThread.BeginInvokeOnMainThread(() => {
                    Output.Text += sb.ToString();
                    Output.CursorPosition = Output.Text.Length;
                });
            }
            catch (OperationCanceledException) { /* Do nothing, we expected this */ }
            catch (Exception ex) { MainThread.BeginInvokeOnMainThread(() => Output.Text += $"  ❌ Search Error: {ex.Message}\n"); }
        }




        private void ConsoleOutput(string text, Editor editorput)
        {
            if (editorput == null) return;
            editorput.Text += text + Environment.NewLine;
            editorput.CursorPosition = editorput.Text.Length;
        }
    }
}

   
