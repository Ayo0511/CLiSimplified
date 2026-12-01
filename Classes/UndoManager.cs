namespace CLISimplified.Classes
{
    /// <summary>Remembers recent changes (rename, new folder, delete) so they can be taken back.</summary>
    public class UndoManager
    {
        private const int MaxEntries = 25;
        private readonly List<(string Description, Func<string> Undo)> _entries = new();

        public event Action? Changed;

        public bool CanUndo => _entries.Count > 0;
        public string? NextDescription => CanUndo ? _entries[^1].Description : null;

        /// <param name="description">Plain English, e.g. "renamed 'a.txt' to 'b.txt'".</param>
        /// <param name="undo">Reverses the change and returns a message. Throws with a friendly message if it can't.</param>
        public void Push(string description, Func<string> undo)
        {
            _entries.Add((description, undo));
            if (_entries.Count > MaxEntries) _entries.RemoveAt(0);
            Changed?.Invoke();
        }

        public string UndoLast()
        {
            if (!CanUndo) return "There's nothing to undo.";

            var entry = _entries[^1];
            _entries.RemoveAt(_entries.Count - 1);
            Changed?.Invoke();
            return entry.Undo();
        }
    }
}
