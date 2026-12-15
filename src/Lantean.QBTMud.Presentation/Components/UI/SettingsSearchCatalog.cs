namespace Lantean.QBTMud.Components.UI
{
    /// <summary>
    /// Tracks the searchable controls rendered by one settings page.
    /// </summary>
    public sealed class SettingsSearchCatalog
    {
        private readonly List<SettingsSearchField> _fields = [];
        private TaskCompletionSource<bool>? _pendingRender;

        internal void Register(SettingsSearchField field)
        {
            _fields.Add(field);
        }

        internal void Unregister(SettingsSearchField field)
        {
            _fields.Remove(field);
        }

        internal SettingsSearchField[] GetFields()
        {
            return _fields.Where(field => !string.IsNullOrWhiteSpace(field.Label))
                .OrderBy(field => field.TabIndex)
                .ToArray();
        }

        internal Task WaitForRender()
        {
            _pendingRender ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _pendingRender.Task;
        }

        internal void CompleteRender()
        {
            var pendingRender = _pendingRender;
            _pendingRender = null;
            pendingRender?.TrySetResult(true);
        }
    }
}
