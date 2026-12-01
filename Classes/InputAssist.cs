namespace CLISimplified.Classes
{
    /// <param name="Label">What the suggestion chip shows.</param>
    /// <param name="FillText">What goes into the input box when it's picked.</param>
    public record Suggestion(string Label, string FillText);

    /// <summary>Works out suggestions (commands and file/folder names) for what the user is typing.</summary>
    public class InputAssist
    {
        private readonly CommandRegistry _registry;
        private string? _cachedPath;
        private List<(string Name, bool IsDir)> _entries = new();

        public InputAssist(CommandRegistry registry)
        {
            _registry = registry;
        }

        /// <summary>Call when the current folder or its contents change.</summary>
        public void Invalidate() => _cachedPath = null;

        public List<Suggestion> GetSuggestions(string text, string currentPath, int max = 8)
        {
            var result = new List<Suggestion>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            int space = text.IndexOf(' ');

            // Still typing the command name → suggest commands.
            if (space < 0)
            {
                foreach (var command in _registry.All)
                {
                    string? match = command.AllNames.FirstOrDefault(n => n.StartsWith(text, StringComparison.OrdinalIgnoreCase));
                    if (match == null) continue;
                    if (command.Arg == ArgKind.None && match.Equals(text, StringComparison.OrdinalIgnoreCase)) continue;

                    result.Add(new Suggestion(match, command.Arg == ArgKind.None ? match : match + " "));
                    if (result.Count >= max) break;
                }
                return result;
            }

            // Typing a name after the command → suggest files/folders in the current folder.
            if (!_registry.TryGet(text[..space], out var cmd) || cmd.Arg is ArgKind.None or ArgKind.Text)
                return result;

            string rest = text[(space + 1)..];
            int tokenStart = 0;
            // For two-name commands, a space might be inside the first name ("rename my n" → "my notes.txt"),
            // so keep treating everything as the first name while it still matches something here.
            bool stillTypingFirstName = !rest.Contains('"') && GetEntries(currentPath).Any(e =>
                e.Name.StartsWith(rest, StringComparison.OrdinalIgnoreCase) && !e.Name.Equals(rest, StringComparison.OrdinalIgnoreCase));
            if (cmd.TakesTwoNames && !stillTypingFirstName)
            {
                // Only help with the first name; the second one is new.
                tokenStart = rest.Count(c => c == '"') % 2 == 1 ? rest.LastIndexOf('"') : rest.LastIndexOf(' ') + 1;
                if (Helper.SplitArgs(rest[..tokenStart]).Count > 0) return result;
            }

            string before = text[..(space + 1)] + rest[..tokenStart];
            string partial = rest[tokenStart..].TrimStart().TrimStart('"');

            foreach (var (name, isDir) in GetEntries(currentPath))
            {
                if (cmd.Arg == ArgKind.Folder && !isDir) continue;
                if (cmd.Arg == ArgKind.File && isDir) continue;
                if (!name.StartsWith(partial, StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals(partial, StringComparison.Ordinal)) continue;

                string fill = before + (cmd.TakesTwoNames && name.Contains(' ') ? $"\"{name}\" " : cmd.TakesTwoNames ? name + " " : name);
                result.Add(new Suggestion(name, fill));
                if (result.Count >= max) break;
            }
            return result;
        }

        /// <summary>Finds a file/folder name close to what was typed (for "did you mean").</summary>
        public string? ClosestName(string typed, string currentPath)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            string lower = typed.ToLowerInvariant();

            string? best = null;
            int bestScore = int.MaxValue;
            foreach (var (name, _) in GetEntries(currentPath))
            {
                string candidate = name.ToLowerInvariant();
                int score = candidate.StartsWith(lower) ? 0 : CommandRegistry.Distance(lower, candidate);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = name;
                }
            }
            return bestScore <= (lower.Length <= 4 ? 1 : 2) ? best : null;
        }

        private List<(string Name, bool IsDir)> GetEntries(string path)
        {
            if (_cachedPath == path) return _entries;
            try
            {
                // Skips hidden/system files (desktop.ini etc.) — non-technical users never need them.
                var options = new EnumerationOptions { IgnoreInaccessible = true };
                _entries = new DirectoryInfo(path).EnumerateFileSystemInfos("*", options)
                    .Take(5000)
                    .Select(i => (i.Name, i is DirectoryInfo))
                    .OrderByDescending(e => e.Item2)
                    .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch
            {
                _entries = new();
            }
            _cachedPath = path;
            return _entries;
        }
    }
}
