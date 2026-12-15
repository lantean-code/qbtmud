namespace Lantean.QBTMud.Components.Dialogs
{
    /// <summary>
    /// Describes a rendered field and its location in the settings page.
    /// </summary>
    public sealed record SettingsSearchEntry
    {
        public int Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public string Tab { get; init; } = string.Empty;

        public string Section { get; init; } = string.Empty;
    }
}
