namespace CLISimplified.Classes
{
    /// <summary>What kind of thing a command expects after its name. Drives suggestions and prompts.</summary>
    public enum ArgKind
    {
        None,         // e.g. "list"
        Folder,       // suggest folders in the current folder
        File,         // suggest files in the current folder
        FileOrFolder, // suggest both
        Text,         // free text, no suggestions (e.g. a search term)
    }

    /// <summary>
    /// One command the user can type or click. Everything the app shows about a command
    /// (help, quick-action buttons, suggestions, learn mode) comes from this single definition.
    /// </summary>
    public sealed class AppCommand
    {
        public required string Name { get; init; }
        public string[] Aliases { get; init; } = Array.Empty<string>();
        public required string Category { get; init; }

        /// <summary>One plain-English line: what it does.</summary>
        public required string Summary { get; init; }

        /// <summary>How to type it, e.g. "rename [old name] [new name]". Defaults to the name.</summary>
        public string? Usage { get; init; }
        public string? Example { get; init; }

        public ArgKind Arg { get; init; } = ArgKind.None;
        public bool ArgOptional { get; init; }
        public bool TakesTwoNames { get; init; }

        /// <summary>Shown under the input box when the command needs more information.</summary>
        public string? ArgPrompt { get; init; }

        /// <summary>If set, the command appears as a quick-action button with this label.</summary>
        public string? ButtonLabel { get; init; }

        /// <summary>Shows the Stop button while running.</summary>
        public bool CanBeStopped { get; init; }

        /// <summary>Learn mode: the real PowerShell command that does the same thing.</summary>
        public Func<string, string?>? PowerShell { get; init; }

        public required Func<string, Task> Run { get; init; }

        public bool NeedsArg => Arg != ArgKind.None && !ArgOptional;
        public IEnumerable<string> AllNames => new[] { Name }.Concat(Aliases);
    }
}
