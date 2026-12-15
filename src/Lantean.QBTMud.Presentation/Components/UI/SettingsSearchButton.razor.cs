using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;

namespace Lantean.QBTMud.Components.UI
{
    public partial class SettingsSearchButton : IDisposable
    {
        private Task? _searchPreparation;
        private bool _disposed;
        private bool _searchOpen;

        private string SearchLabel => LanguageLocalizer.Translate("AppSettingsSearch", "Search settings");

        [Inject]
        private IJSRuntime JSRuntime { get; set; } = default!;

        [Inject]
        private IAppBuildInfoService AppBuildInfoService { get; set; } = default!;

        [Inject]
        private IDialogService DialogService { get; set; } = default!;

        [Inject]
        private ISnackbarWorkflow SnackbarWorkflow { get; set; } = default!;

        [Inject]
        private ILanguageLocalizer LanguageLocalizer { get; set; } = default!;

        /// <summary>
        /// Gets or sets whether searching is unavailable while the page loads.
        /// </summary>
        [Parameter]
        public bool Disabled { get; set; }

        /// <summary>
        /// Gets or sets the catalogue of settings available on the page.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public SettingsSearchCatalog Catalog { get; set; } = default!;

        /// <summary>
        /// Gets or sets the callback that renders settings from unvisited tabs.
        /// </summary>
        [Parameter]
        public Func<Task> PrepareSearch { get; set; } = default!;

        /// <summary>
        /// Gets or sets the callback that selects the tab containing a search result.
        /// </summary>
        [Parameter]
        public EventCallback<int> ActivateTab { get; set; }

        protected override Task OnAfterRenderAsync(bool firstRender)
        {
            if (Disabled || _searchPreparation is not null)
            {
                return Task.CompletedTask;
            }

            return _searchPreparation = PrepareAfterRender();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _disposed = true;
        }

        private async Task PrepareAfterRender()
        {
            // Finish the visible render before requesting the inactive tabs.
            await Task.Yield();
            if (!_disposed)
            {
                await PrepareSearch();
            }
        }

        private async Task OpenSearch()
        {
            if (Disabled || _searchOpen)
            {
                return;
            }

            _searchOpen = true;
            try
            {
                await (_searchPreparation ??= PrepareSearch());
                if (_disposed)
                {
                    return;
                }

                var fields = Catalog.GetFields();
                var entries = fields.Select((field, index) => new SettingsSearchEntry
                {
                    Id = index,
                    Name = field.Label.Trim(),
                    Tab = field.TabName,
                    Section = field.SectionName
                }).ToArray();
                var version = Uri.EscapeDataString(AppBuildInfoService.GetCurrentBuildInfo().Version);
                await using var module = await JSRuntime.InvokeAsync<IJSObjectReference>("import", $"./_content/Lantean.QBTMud.Presentation/settings-search.module.js?v={version}");
                var parameters = new DialogParameters<SettingsSearchDialog>
                {
                    { dialog => dialog.Entries, entries },
                    { dialog => dialog.SearchModule, module }
                };

                var dialog = await DialogService.ShowAsync<SettingsSearchDialog>(SearchLabel, parameters, DialogWorkflow.FormDialogOptions);
                if (await dialog.Result is { Canceled: false, Data: int id })
                {
                    var field = fields[id];
                    await ActivateTab.InvokeAsync(field.TabIndex);
                    await field.Expand.InvokeAsync();
                    if (!await module.InvokeAsync<bool>("focusSetting", field.Element, SettingsSearchDialog.GetResultsId(dialog.Id)))
                    {
                        SnackbarWorkflow.ShowTransientMessage(LanguageLocalizer.Translate("AppSettingsSearch", "This setting is no longer available."), Severity.Warning);
                    }
                }
            }
            finally
            {
                _searchOpen = false;
            }
        }
    }
}
