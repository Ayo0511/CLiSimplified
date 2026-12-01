using System.Text;

namespace CLISimplified.Classes
{
    public class CommandRegistry
    {
        public static readonly string[] CategoryOrder =
        {
            "Moving around", "Files and folders", "Finding things", "Your computer", "This app", "Advanced",
        };

        private readonly List<AppCommand> _commands = new();
        private readonly Dictionary<string, AppCommand> _lookup = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<AppCommand> All => _commands;

        public void Add(AppCommand command)
        {
            _commands.Add(command);
            foreach (var name in command.AllNames)
                _lookup[name] = command;
        }

        public bool TryGet(string name, out AppCommand command) => _lookup.TryGetValue(name, out command!);

        /// <summary>Finds the command the user probably meant when they made a typo (e.g. "lsit" → list).</summary>
        public AppCommand? DidYouMean(string word)
        {
            if (string.IsNullOrWhiteSpace(word)) return null;
            word = word.ToLowerInvariant();

            AppCommand? best = null;
            int bestScore = int.MaxValue;
            foreach (var (name, command) in _lookup)
            {
                string candidate = name.ToLowerInvariant();
                int score = word.Length >= 2 && candidate.StartsWith(word) ? 0 : Distance(word, candidate);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = command;
                }
            }

            int allowed = word.Length <= 4 ? 1 : 2;
            return bestScore <= allowed ? best : null;
        }

        /// <summary>Typo distance: insertions, deletions, substitutions and swapped neighbours each count as 1.</summary>
        public static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                        d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }
            return d[a.Length, b.Length];
        }

        public string BuildHelp()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Click an action on the left, or type one of these and press Enter.");
            sb.AppendLine("<dim>Want more detail? Type</> <cmd>help</> <dim>and a command, e.g.</> <cmd>help rename</>");

            foreach (var category in CategoryOrder)
            {
                var commands = _commands.Where(c => c.Category == category).ToList();
                if (commands.Count == 0) continue;

                sb.AppendLine();
                sb.AppendLine($"<b>{category}</>");
                foreach (var c in commands)
                    sb.AppendLine($"  <cmd>{(c.Usage ?? c.Name).PadRight(30)}</> {c.Summary}");
            }
            return sb.ToString().TrimEnd();
        }

        public string Explain(AppCommand c)
        {
            var sb = new StringBuilder();
            sb.AppendLine(c.Summary);
            sb.AppendLine();
            sb.AppendLine($"<dim>How to use it:</>   <cmd>{c.Usage ?? c.Name}</>");
            if (c.Example != null) sb.AppendLine($"<dim>Example:</>         <cmd>{c.Example}</>");
            if (c.Aliases.Length > 0) sb.AppendLine($"<dim>Also works:</>      <cmd>{string.Join("</>, <cmd>", c.Aliases)}</>");
            if (c.ButtonLabel != null) sb.AppendLine($"<dim>Button:</>          {c.ButtonLabel} <dim>(on the left)</>");

            if (c.PowerShell != null)
            {
                string exampleArgs = c.Example?.Split(' ', 2) is { Length: 2 } parts ? parts[1] : "";
                if (c.PowerShell(exampleArgs) is string ps)
                    sb.AppendLine($"<dim>In PowerShell:</>   <ps>{ps}</>");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
