using Microsoft.AspNetCore.Components;

namespace Lantean.QBTMud.Components.UI
{
    public partial class SettingsSearchTab
    {
        /// <summary>Gets or sets the index of the containing settings tab.</summary>
        [Parameter]
        public int Index { get; set; }

        /// <summary>Gets or sets the display name of the settings tab.</summary>
        [Parameter]
        public string Name { get; set; } = string.Empty;

        /// <summary>Gets or sets the settings rendered in the tab.</summary>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        /// <summary>Gets or sets the attributes of the underlying tab panel.</summary>
        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
    }
}
