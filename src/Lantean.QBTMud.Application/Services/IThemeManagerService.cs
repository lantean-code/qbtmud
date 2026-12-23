using Lantean.QBTMud.Core.Models;

namespace Lantean.QBTMud.Application.Services
{
    /// <summary>
    /// Provides access to the theme catalog and current theme selection.
    /// </summary>
    public interface IThemeManagerService
    {
        /// <summary>
        /// Occurs when the active theme changes.
        /// </summary>
        event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

        /// <summary>
        /// Occurs when the theme mode preference changes.
        /// </summary>
        event EventHandler<ThemeModePreferenceChangedEventArgs>? ThemeModePreferenceChanged;

        /// <summary>
        /// Gets the available themes.
        /// </summary>
        IReadOnlyList<ThemeCatalogItem> Themes { get; }

        /// <summary>
        /// Gets the currently applied theme.
        /// </summary>
        ThemeCatalogItem? CurrentTheme { get; }

        /// <summary>
        /// Gets the currently applied theme identifier.
        /// </summary>
        string? CurrentThemeId { get; }

        /// <summary>
        /// Gets the currently applied font family.
        /// </summary>
        string CurrentFontFamily { get; }

        /// <summary>
        /// Gets the current theme mode preference.
        /// </summary>
        ThemeModePreference CurrentThemeModePreference { get; }

        /// <summary>
        /// Resolves the effective storage type currently used for custom themes.
        /// </summary>
        /// <returns>The effective storage type for custom themes.</returns>
        Task<StorageType> GetLocalThemeStorageTypeAsync();

        /// <summary>
        /// Gets a value indicating whether the most recent theme-source reload had repository issues.
        /// </summary>
        bool LastReloadHadRepositoryIssues { get; }

        /// <summary>
        /// Ensures the theme catalog has been loaded.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task EnsureInitialized();

        /// <summary>
        /// Reloads the saved themes and applies the saved selection after storage routing changes.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task ReloadStoredThemes();

        /// <summary>
        /// Starts a non-blocking preload of repository themes when needed.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task PreloadRepositoryThemes();

        /// <summary>
        /// Ensures repository themes have been loaded, retrying after a failed preload when needed.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task EnsureRepositoryThemesLoaded();

        /// <summary>
        /// Reloads server-provided themes and rebuilds the catalog.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task ReloadServerThemes();

        /// <summary>
        /// Applies the specified theme.
        /// </summary>
        /// <param name="themeId">The theme identifier.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task ApplyTheme(string themeId);

        /// <summary>
        /// Applies a persisted theme mode preference for live shell consumers.
        /// </summary>
        /// <param name="themeModePreference">The persisted theme mode preference to apply.</param>
        void ApplyPersistedThemeModePreference(ThemeModePreference themeModePreference);

        /// <summary>
        /// Saves a local theme definition.
        /// </summary>
        /// <param name="definition">The theme definition to save.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task SaveLocalTheme(ThemeDefinition definition);

        /// <summary>
        /// Deletes a local theme definition.
        /// </summary>
        /// <param name="themeId">The theme identifier.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task DeleteLocalTheme(string themeId);
    }
}
