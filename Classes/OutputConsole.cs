using System.Text.RegularExpressions;

namespace CLISimplified.Classes
{
    /// <summary>
    /// The results area: a scrolling list of coloured text blocks.
    ///
    /// Text can be coloured with simple tags, closed with &lt;/&gt;:
    ///   &lt;ok&gt;Created the folder&lt;/&gt;   green   (success)
    ///   &lt;err&gt;Not found&lt;/&gt;          red     (errors)
    ///   &lt;warn&gt;Almost full&lt;/&gt;       amber   (warnings)
    ///   &lt;dir&gt;Photos&lt;/&gt;             blue    (folders)
    ///   &lt;cmd&gt;rename&lt;/&gt;             teal    (things you can type)
    ///   &lt;ps&gt;Get-ChildItem&lt;/&gt;      purple  (real PowerShell, for learn mode)
    ///   &lt;dim&gt;27 KB&lt;/&gt;              grey    (secondary details)
    ///   &lt;b&gt;Files&lt;/&gt;                 bright  (sub-headings)
    ///   &lt;h&gt; &lt;h-ok&gt; &lt;h-err&gt; &lt;h-warn&gt;   bold blue / green / red / amber (block headings)
    /// Windows file names can't contain &lt; or &gt;, so names never clash with the tags.
    /// </summary>
    public partial class OutputConsole
    {
        public static readonly Color Default = Color.FromArgb("#D4D4D4");
        public static readonly Color Green = Color.FromArgb("#73C991");
        public static readonly Color Red = Color.FromArgb("#F1707B");
        public static readonly Color Amber = Color.FromArgb("#E5C07B");
        public static readonly Color Blue = Color.FromArgb("#6FA8F7");
        public static readonly Color Teal = Color.FromArgb("#4EC9B0");
        public static readonly Color Grey = Color.FromArgb("#7A7A7A");
        public static readonly Color Bright = Color.FromArgb("#F0F0F0");
        public static readonly Color Purple = Color.FromArgb("#C586C0");

        /// <summary>Marks result labels so MauiProgram can make them selectable.</summary>
        public const string SelectableClassId = "console-text";

        private const int MaxBlocks = 400;
        private const string Font = "Consolas";

        private readonly ScrollView _scroll;
        private readonly VerticalStackLayout _lines;
        private bool _scrollQueued;

        public OutputConsole(ScrollView scroll, VerticalStackLayout lines)
        {
            _scroll = scroll;
            _lines = lines;
        }

        public void Clear() => RunOnUi(() => _lines.Children.Clear());

        /// <summary>Adds a block instantly. Safe to call from any thread.</summary>
        /// <param name="gapAfter">False to make the next block continue straight on (e.g. a long list in batches).</param>
        public void WriteLines(string markup, bool gapAfter = true) =>
            RunOnUi(() => AddLabel(Parse(markup), gapAfter));

        /// <summary>Adds a block with a typing effect: at most ~30 steps, so it never feels slow.</summary>
        public async Task WriteAnimated(string markup, int speed)
        {
            var parts = Parse(markup);
            int total = parts.Sum(p => p.Text.Length);

            var (chunk, delayMs) = speed switch
            {
                <= 0 => (total, 0),
                1 => (8, 10),
                2 => (3, 15),
                _ => (1, 25),
            };
            if (total > 1500) chunk = total; // long output appears at once
            const int maxSteps = 30;
            if (chunk > 0 && total / chunk > maxSteps) chunk = (int)Math.Ceiling(total / (double)maxSteps);

            if (chunk >= total)
            {
                await MainThread.InvokeOnMainThreadAsync(() => AddLabel(parts, gapAfter: true));
                return;
            }

            // Start with empty spans and reveal the text a chunk at a time.
            var spans = parts.Select(p => MakeSpan("", p.Color, p.Bold)).ToList();
            await MainThread.InvokeOnMainThreadAsync(() => AddLabel(spans, gapAfter: true));

            int shown = 0;
            while (shown < total)
            {
                shown = Math.Min(total, shown + chunk);
                int remaining = shown;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    for (int i = 0; i < parts.Count; i++)
                    {
                        int take = Math.Min(parts[i].Text.Length, remaining);
                        spans[i].Text = parts[i].Text[..take];
                        remaining -= take;
                    }
                    ScrollToEnd();
                });
                if (shown < total) await Task.Delay(delayMs);
            }
        }

        private void AddLabel(List<(string Text, Color Color, bool Bold)> parts, bool gapAfter) =>
            AddLabel(parts.Select(p => MakeSpan(p.Text, p.Color, p.Bold)).ToList(), gapAfter);

        // Spans don't inherit the label's font on Windows, so set it on each one
        // (monospace keeps columns like file sizes lined up).
        private static Span MakeSpan(string text, Color color, bool bold) => new()
        {
            Text = text,
            TextColor = color,
            FontFamily = Font,
            FontSize = 14,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
        };

        private void AddLabel(List<Span> spans, bool gapAfter)
        {
            var text = new FormattedString();
            foreach (var span in spans) text.Spans.Add(span);

            _lines.Children.Add(new Label
            {
                ClassId = SelectableClassId,
                FormattedText = text,
                FontFamily = Font,
                FontSize = 14,
                TextColor = Default,
                LineHeight = 1.15,
                Margin = new Thickness(0, 0, 0, gapAfter ? 14 : 0),
            });

            while (_lines.Children.Count > MaxBlocks)
                _lines.Children.RemoveAt(0);

            ScrollToEnd();
        }

        private void ScrollToEnd()
        {
            if (_scrollQueued) return;
            _scrollQueued = true;
            // Let layout finish first, then jump to the bottom.
            _scroll.Dispatcher.Dispatch(async () =>
            {
                _scrollQueued = false;
                await Task.Yield();
                await _scroll.ScrollToAsync(0, Math.Max(0, _lines.Height - _scroll.Height + 40), false);
            });
        }

        private static void RunOnUi(Action action)
        {
            if (MainThread.IsMainThread) action();
            else MainThread.BeginInvokeOnMainThread(action);
        }

        [GeneratedRegex(@"<(ok|err|warn|dir|cmd|ps|dim|b|h|h-ok|h-err|h-warn)>(.*?)</>", RegexOptions.Singleline)]
        private static partial Regex TagPattern();

        /// <summary>Splits tagged text into coloured pieces.</summary>
        public static List<(string Text, Color Color, bool Bold)> Parse(string markup)
        {
            var parts = new List<(string, Color, bool)>();
            int last = 0;
            foreach (Match m in TagPattern().Matches(markup))
            {
                if (m.Index > last) parts.Add((markup[last..m.Index], Default, false));
                var (color, bold) = m.Groups[1].Value switch
                {
                    "ok" => (Green, false),
                    "err" => (Red, false),
                    "warn" => (Amber, false),
                    "dir" => (Blue, false),
                    "cmd" => (Teal, false),
                    "dim" => (Grey, false),
                    "ps" => (Purple, false),   // real PowerShell commands (learn mode)
                    "h" => (Blue, true),       // headings: colour shows how it went
                    "h-ok" => (Green, true),
                    "h-err" => (Red, true),
                    "h-warn" => (Amber, true),
                    _ => (Bright, true),
                };
                parts.Add((m.Groups[2].Value, color, bold));
                last = m.Index + m.Length;
            }
            if (last < markup.Length) parts.Add((markup[last..], Default, false));
            return parts;
        }
    }
}
