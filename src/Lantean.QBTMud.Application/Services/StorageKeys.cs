namespace Lantean.QBTMud.Application.Services
{
    /// <summary>
    /// Provides storage key constants used by qbtmud persistence services.
    /// </summary>
    public static class StorageKeys
    {
        /// <summary>
        /// The qbtmud key prefix used by all qbtmud-owned storage entries.
        /// </summary>
        public const string Prefix = "QbtMud.";

        /// <summary>
        /// Gets the storage key for the main drawer preference.
        /// </summary>
        public const string DrawerOpen = "MainLayout.DrawerOpen";
    }
}
