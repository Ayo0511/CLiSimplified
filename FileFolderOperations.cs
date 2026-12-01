using CLISimplified.Classes;
using System.Text;

namespace CLISimplified
{
    /// <summary>
    /// File and folder actions. Output uses colour tags (see OutputConsole):
    /// green for success, red for errors, amber for warnings, blue for folders, grey for details.
    /// </summary>
    public class FileFolderOperations
    {
        /// <summary>Creates a folder. Returns its full path, or null if it wasn't created.</summary>
        public string? CreateFolder(string folderName, OutputConsole output, string currentPath)
        {
            folderName = folderName.Trim();

            if (string.IsNullOrWhiteSpace(folderName))
            {
                output.WriteLines("<err>Please type a name for the new folder.</>");
                return null;
            }

            if (folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                output.WriteLines("<err>Folder names can't contain these characters:</>  \\ / : * ? \" < > |");
                return null;
            }

            string path = Path.Combine(currentPath, folderName);

            if (Directory.Exists(path) || File.Exists(path))
            {
                output.WriteLines($"<warn>There's already something called '{folderName}' here.</>");
                return null;
            }

            Directory.CreateDirectory(path);
            output.WriteLines($"<ok>Created the folder</> <dir>{folderName}</>");
            return path;
        }

        /// <summary>
        /// Resolves a name typed by the user to an item that sits directly inside currentPath.
        /// Returns null for anything that would escape the folder (e.g. "..", "C:\Windows", "a\b").
        /// </summary>
        public static string? ResolveChild(string name, string currentPath)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
                return null;

            string full = Path.GetFullPath(Path.Combine(currentPath, name));
            string? parent = Path.GetDirectoryName(full);
            return parent != null && string.Equals(
                       Path.TrimEndingDirectorySeparator(parent),
                       Path.TrimEndingDirectorySeparator(Path.GetFullPath(currentPath)),
                       StringComparison.OrdinalIgnoreCase)
                ? full
                : null;
        }

        /// <summary>Moves a file or folder to the Recycle Bin. Caller must confirm with the user first.</summary>
        public bool DeleteItem(string fullPath, OutputConsole output)
        {
            string name = Path.GetFileName(fullPath);
            try
            {
                RecycleBin.Send(fullPath);
                output.WriteLines($"<ok>Moved '{name}' to the Recycle Bin.</> <dim>You can undo this.</>");
                return true;
            }
            catch (Exception ex)
            {
                output.WriteLines($"<err>I couldn't delete '{name}'.</> {ex.Message}");
                return false;
            }
        }

        public async Task ListFiles(string currentPath, OutputConsole output)
        {
            int dirCount = 0;
            int fileCount = 0;
            var buffer = new List<string>(50);

            void Flush(bool gapAfter = false)
            {
                if (buffer.Count == 0) return;
                output.WriteLines(string.Join("\n", buffer), gapAfter);
                buffer.Clear();
            }

            try
            {
                // Skips hidden/system files (desktop.ini etc.)
                var options = new EnumerationOptions { IgnoreInaccessible = true };
                var dir = new DirectoryInfo(currentPath);

                await Task.Run(() =>
                {
                    foreach (var folder in dir.EnumerateDirectories("*", options).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        if (dirCount == 0) buffer.Add("<b>Folders</>");
                        buffer.Add($"  <dir>{folder.Name}</>");
                        dirCount++;
                        if (buffer.Count >= 50) Flush();
                    }

                    foreach (var file in dir.EnumerateFiles("*", options).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        if (fileCount == 0)
                        {
                            if (dirCount > 0) buffer.Add("");
                            buffer.Add("<b>Files</>");
                        }
                        buffer.Add($"  {file.Name,-50} <dim>{Helper.FormatBytes(file.Length),10}</>");
                        fileCount++;
                        if (buffer.Count >= 50) Flush();
                    }
                });

                buffer.Add("");
                buffer.Add(dirCount + fileCount == 0
                    ? "<dim>This folder is empty.</>"
                    : $"{Plural(dirCount, "folder")} and {Plural(fileCount, "file")}. <dim>Type</> <cmd>open</> <dim>and a name to open one.</>");
                Flush(gapAfter: true);
            }
            catch (Exception ex)
            {
                Flush();
                output.WriteLines($"<err>I couldn't look inside this folder.</> {ex.Message}");
            }
        }

        private static string Plural(int count, string word) => $"{count} {word}{(count == 1 ? "" : "s")}";

        public void MoveUp(string path, OutputConsole output)
        {
            var parent = Directory.GetParent(path);
            if (parent is not null)
                output.WriteLines($"Moved up to <dir>{parent.Name}</>");
            else
                output.WriteLines("<warn>You're already at the top. There's no folder above this one.</>");
        }

        /// <summary>Renames an item in currentPath. Returns true on success.</summary>
        public bool RenameItem(string oldName, string newName, string currentPath, OutputConsole output)
        {
            string? oldPath = ResolveChild(oldName, currentPath);
            string? newPath = ResolveChild(newName, currentPath);
            if (oldPath == null || newPath == null)
            {
                output.WriteLines("<err>Names can't contain these characters:</>  \\ / : * ? \" < > |");
                return false;
            }

            bool onlyCaseChanges = string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);

            try
            {
                if (!onlyCaseChanges && (File.Exists(newPath) || Directory.Exists(newPath)))
                {
                    output.WriteLines($"<warn>There's already something called '{newName}' here.</>");
                    return false;
                }

                if (File.Exists(oldPath))
                {
                    File.Move(oldPath, newPath);
                    output.WriteLines($"<ok>Renamed the file to</> {newName}");
                    return true;
                }

                if (Directory.Exists(oldPath))
                {
                    Directory.Move(oldPath, newPath);
                    output.WriteLines($"<ok>Renamed the folder to</> <dir>{newName}</>");
                    return true;
                }

                output.WriteLines($"<err>There's nothing called '{oldName}' in this folder.</> <dim>Type</> <cmd>list</> <dim>to see what's here.</>");
                return false;
            }
            catch (Exception ex)
            {
                output.WriteLines($"<err>I couldn't rename it.</> {ex.Message}");
                return false;
            }
        }

        public async Task OpenFile(string fileName, string currentPath, OutputConsole output)
        {
            string fullPath = Path.Combine(currentPath, fileName);
            if (File.Exists(fullPath))
            {
                output.WriteLines($"Opening {Path.GetFileName(fullPath)} <dim>in its usual app...</>");
                // MAUI built-in way to open files in default apps (Word, PDF reader, etc)
                bool opened = await Launcher.Default.OpenAsync(new OpenFileRequest
                {
                    File = new ReadOnlyFile(fullPath)
                });
                if (!opened) output.WriteLines("<err>None of your apps can open this kind of file.</>");
            }
            else
            {
                output.WriteLines("<err>File not found.</>");
            }
        }

        public async Task FilterFiles(string extension, string currentPath, OutputConsole output)
        {
            var lines = new List<string>();
            int matchCount = 0;

            // Accept "pdf", ".pdf" or "*.pdf"
            string cleanExt = "." + extension.Trim().TrimStart('*').TrimStart('.');

            try
            {
                await Task.Run(() =>
                {
                    var options = new EnumerationOptions { IgnoreInaccessible = true };
                    foreach (var file in Directory.EnumerateFiles(currentPath, "*" + cleanExt, options))
                    {
                        lines.Add($"  {Path.GetFileName(file)}");
                        matchCount++;

                        if (lines.Count >= 50)
                        {
                            output.WriteLines(string.Join("\n", lines), gapAfter: false);
                            lines.Clear();
                        }
                    }
                });

                if (lines.Count > 0)
                {
                    lines.Add("");
                    output.WriteLines(string.Join("\n", lines), gapAfter: false);
                }
                output.WriteLines(matchCount == 0
                    ? $"<warn>There are no '{cleanExt}' files in this folder.</>"
                    : $"<ok>Found {Plural(matchCount, cleanExt + " file")}.</>");
            }
            catch (Exception ex)
            {
                output.WriteLines($"<err>I couldn't filter this folder.</> {ex.Message}");
            }
        }

        /// <summary>Searches the current folder and every folder inside it. Stops when the token is cancelled.</summary>
        public async Task GlobalSearch(string query, string currentPath, OutputConsole output, CancellationToken token)
        {
            var lines = new List<string>();
            int matchCount = 0;

            void Flush()
            {
                if (lines.Count == 0) return;
                output.WriteLines(string.Join("\n", lines), gapAfter: false);
                lines.Clear();
            }

            try
            {
                await Task.Run(() =>
                {
                    var options = new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        AttributesToSkip = FileAttributes.System | FileAttributes.Hidden
                    };

                    foreach (var path in Directory.EnumerateFileSystemEntries(currentPath, $"*{query}*", options))
                    {
                        if (token.IsCancellationRequested) return;

                        matchCount++;
                        // Show where it is in grey, and the match itself in normal (or blue for folders).
                        string relative = Path.GetRelativePath(currentPath, path);
                        string? where = Path.GetDirectoryName(relative);
                        string name = Path.GetFileName(relative);
                        string prefix = string.IsNullOrEmpty(where) ? "" : $"<dim>{where}\\</>";
                        lines.Add(Directory.Exists(path) ? $"  {prefix}<dir>{name}</>" : $"  {prefix}{name}");

                        if (lines.Count >= 30) Flush();
                    }
                }, token);

                if (lines.Count > 0) lines.Add("");
                Flush();

                if (token.IsCancellationRequested)
                {
                    output.WriteLines($"<warn>Search stopped.</> Found {Plural(matchCount, "result")} before stopping.");
                    return;
                }

                output.WriteLines(matchCount > 0
                    ? $"<ok>Search complete. Found {Plural(matchCount, "result")}.</>"
                    : $"<warn>Nothing called '{query}' was found in this folder or the folders inside it.</>");
            }
            catch (OperationCanceledException)
            {
                Flush();
                output.WriteLines("<warn>Search stopped.</>");
            }
            catch (Exception ex)
            {
                output.WriteLines($"<err>The search ran into a problem.</> {ex.Message}");
            }
        }
    }
}
