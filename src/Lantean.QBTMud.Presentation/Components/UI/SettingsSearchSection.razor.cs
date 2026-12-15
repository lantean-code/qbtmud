using Microsoft.AspNetCore.Components;

namespace Lantean.QBTMud.Components.UI
{
    public partial class SettingsSearchSection
    {
        /// <summary>Gets or sets the display name of the settings section.</summary>
        [Parameter]
        public string Title { get; set; } = string.Empty;

        /// <summary>Gets or sets the CSS classes of the underlying card.</summary>
        [Parameter]
        public string? Class { get; set; }

        /// <summary>Gets or sets the settings rendered in the section.</summary>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }
    }
}
