using System;
using System.Windows;

namespace FreyjasWireGuardManager.Services
{
    public static class ThemeService
    {
        /// <summary>
        /// Swaps the active application theme dictionary at runtime.
        /// </summary>
        /// <param name="themeName">The name of the theme ("Dark" or "Light").</param>
        public static void ApplyTheme(string themeName)
        {
            // Determine the correct relative file path based on the chosen theme
            var uri = themeName.Equals("Light", StringComparison.OrdinalIgnoreCase)
                ? new Uri("Themes/LightTheme.xaml", UriKind.Relative)
                : new Uri("Themes/DarkTheme.xaml", UriKind.Relative);

            // Create a new ResourceDictionary instance for the target theme file
            var newThemeDictionary = new ResourceDictionary { Source = uri };

            // Access the application's global merged dictionary collection
            var mergedDictionaries = Application.Current.Resources.MergedDictionaries;

            // Clear out the previous theme dictionary to prevent memory leaks or duplicate brush keys
            mergedDictionaries.Clear();

            // Inject the new theme dictionary globally so all open windows update instantly
            mergedDictionaries.Add(newThemeDictionary);
        }
    }
}