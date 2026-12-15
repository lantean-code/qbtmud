using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor;

namespace Lantean.QBTMud.Components.UI
{
    public partial class TorrentFileDrop : IAsyncDisposable
    {
        private InputFile _input = default!;
        private ElementReference _overlay;
        private Task<IJSObjectReference?>? _bindingTask;
        private bool _disposed;

        [Inject]
        private IJSRuntime JSRuntime { get; set; } = default!;

        [Inject]
        private IAppBuildInfoService AppBuildInfoService { get; set; } = default!;

        [Inject]
        private IAppSettingsStateService AppSettingsStateService { get; set; } = default!;

        [Inject]
        private IDialogWorkflow DialogWorkflow { get; set; } = default!;

        [Inject]
        private ISnackbarWorkflow SnackbarWorkflow { get; set; } = default!;

        [Inject]
        private ILanguageLocalizer LanguageLocalizer { get; set; } = default!;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                _bindingTask = Bind();
                await _bindingTask;
            }
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            _disposed = true;
            if (_bindingTask is not null && await _bindingTask is { } binding)
            {
                await using (binding)
                {
                    await binding.InvokeVoidAsync("dispose");
                }
            }
        }

        private async Task<IJSObjectReference?> Bind()
        {
            var version = Uri.EscapeDataString(AppBuildInfoService.GetCurrentBuildInfo().Version);
            await using var module = await JSRuntime.InvokeAsync<IJSObjectReference>("import", $"./_content/Lantean.QBTMud.Presentation/torrent-file-drop.module.js?v={version}");
            if (_disposed)
            {
                return null;
            }

            return await module.InvokeAsync<IJSObjectReference>("initialize", _input.Element, _overlay);
        }

        private async Task AddDroppedFiles(InputFileChangeEventArgs args)
        {
            if (_disposed || args.FileCount == 0)
            {
                return;
            }

            try
            {
                var files = args.GetMultipleFiles(args.FileCount)
                    .Where(file => file.Name.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                if (files.Length < args.FileCount)
                {
                    SnackbarWorkflow.ShowTransientMessage(LanguageLocalizer.Translate("AppTorrentFileDrop", "Only .torrent files can be added."), Severity.Warning);
                }

                if (files.Length == 0)
                {
                    return;
                }

                const int maximumFileCount = AddTorrentFileDialog.MaximumFileCount;
                if (files.Length > maximumFileCount)
                {
                    SnackbarWorkflow.ShowTransientMessage(LanguageLocalizer.Translate("AppTorrentFileDrop", "Drop up to %1 torrent files at a time.", maximumFileCount), Severity.Warning);
                    return;
                }

                if (AppSettingsStateService.Current?.QuickAddDroppedTorrents == true)
                {
                    await DialogWorkflow.AddTorrentFilesWithDefaults(files);
                }
                else
                {
                    await DialogWorkflow.InvokeAddTorrentFileDialog(files);
                }
            }
            finally
            {
                if (!_disposed && _bindingTask is not null && await _bindingTask is { } binding)
                {
                    await binding.InvokeVoidAsync("reset");
                }
            }
        }
    }
}
