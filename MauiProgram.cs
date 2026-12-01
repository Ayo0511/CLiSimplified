using Microsoft.Extensions.Logging;

namespace CLISimplified
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if DEBUG
    		builder.Logging.AddDebug();
#endif

            RemoveNativeTextBoxChrome();

            return builder.Build();
        }

        /// <summary>
        /// Windows draws its own border, underline and focus background on text boxes.
        /// The app supplies its own subtle field styling, so strip the native chrome.
        /// </summary>
        private static void RemoveNativeTextBoxChrome()
        {
#if WINDOWS
            static void Flatten(Microsoft.UI.Xaml.Controls.TextBox box)
            {
                var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
                box.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                foreach (var key in new[]
                {
                    "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled",
                    "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                })
                {
                    box.Resources[key] = clear;
                }
                box.Background = clear;
            }

            Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Flat", (handler, _) => Flatten(handler.PlatformView));
            Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("Flat", (handler, _) => Flatten(handler.PlatformView));

            // Result text is made of labels; let people select and copy it (e.g. a file path).
            // Only result labels: clickable labels elsewhere must keep receiving taps.
            Microsoft.Maui.Handlers.LabelHandler.Mapper.AppendToMapping("Selectable", (handler, view) =>
            {
                if (view is Label { ClassId: CLISimplified.Classes.OutputConsole.SelectableClassId })
                    handler.PlatformView.IsTextSelectionEnabled = true;
            });
#endif
        }
    }
}
