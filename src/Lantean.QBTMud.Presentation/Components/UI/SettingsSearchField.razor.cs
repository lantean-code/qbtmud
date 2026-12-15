using Microsoft.AspNetCore.Components;

namespace Lantean.QBTMud.Components.UI
{
    public partial class SettingsSearchField : IDisposable
    {
        [CascadingParameter]
        private SettingsSearchCatalog? Catalog { get; set; }

        [CascadingParameter]
        private SettingsSearchTab? Tab { get; set; }

        [CascadingParameter]
        private SettingsSearchSection? Section { get; set; }

        internal ElementReference Element { get; private set; }
        internal int TabIndex => Tab?.Index ?? 0;
        internal string TabName => Tab?.Name ?? string.Empty;
        internal string SectionName => Section?.Title ?? string.Empty;

        /// <summary>Gets or sets the label shared by the field and its search result.</summary>
        [Parameter]
        [EditorRequired]
        public string Label { get; set; } = string.Empty;

        /// <summary>Gets or sets the field template. The context is the field label.</summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment<string>? ChildContent { get; set; }

        /// <summary>Gets or sets the callback that opens a collapsed section containing the field.</summary>
        [Parameter]
        public EventCallback Expand { get; set; }

        protected override void OnInitialized()
        {
            Catalog?.Register(this);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Catalog?.Unregister(this);
        }
    }
}
