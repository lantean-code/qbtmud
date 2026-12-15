using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Core.Filter;
using Lantean.QBTMud.Core.Models;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using QBittorrent.ApiClient;
using QBittorrent.ApiClient.Models;
using MudCategory = Lantean.QBTMud.Core.Models.Category;
using MudTorrent = Lantean.QBTMud.Core.Models.Torrent;

namespace Lantean.QBTMud.Services
{
    public sealed class DialogWorkflow : IDialogWorkflow
    {
        private const string _addNewTorrentDialogContext = "AddNewTorrentDialog";
        private const string _appContext = "App";
        private const string _confirmRecheckContext = "confirmRecheckDialog";
        private const string _downloadFromUrlContext = "downloadFromURL";
        private const string _peersAdditionContext = "PeersAdditionDialog";
        private const string _speedLimitContext = "SpeedLimit";
        private const string _trackersAdditionContext = "TrackersAdditionDialog";
        private const string _transferListContext = "TransferListWidget";

        private const long _maxFileSize = 4194304;

        public static readonly DialogOptions ConfirmDialogOptions = new()
        {
            BackgroundClass = "background-blur",
            MaxWidth = MaxWidth.Small,
            FullWidth = true,
        };

        public static readonly DialogOptions FormDialogOptions = new()
        {
            CloseButton = true,
            MaxWidth = MaxWidth.Medium,
            BackgroundClass = "background-blur",
            FullWidth = true,
        };

        public static readonly DialogOptions FullScreenDialogOptions = new()
        {
            CloseButton = true,
            MaxWidth = MaxWidth.ExtraExtraLarge,
            BackgroundClass = "background-blur",
            FullWidth = true,
        };

        public static readonly DialogOptions NonBlurConfirmDialogOptions = new()
        {
            MaxWidth = MaxWidth.Small,
            FullWidth = true,
        };

        public static readonly DialogOptions NonBlurFormDialogOptions = new()
        {
            CloseButton = true,
            MaxWidth = MaxWidth.Medium,
            FullWidth = true,
        };

        private readonly IDialogService _dialogService;
        private readonly IApiClient _apiClient;
        private readonly ISnackbarWorkflow _snackbarWorkflow;
        private readonly ILanguageLocalizer _languageLocalizer;
        private readonly IAppSettingsService _appSettingsService;
        private readonly IApiFeedbackWorkflow _apiFeedbackWorkflow;
        private readonly IPreferencesDataManager _preferencesDataManager;
        private readonly IQBittorrentPreferencesStateService _qBittorrentPreferencesStateService;

        private readonly IWebApiCapabilityService _webApiCapabilityService;

        /// <summary>
        /// Initializes the dialog workflows and their API and presentation dependencies.
        /// </summary>
        /// <param name="dialogService">The dialog service.</param>
        /// <param name="apiClient">The qBittorrent API client.</param>
        /// <param name="snackbarWorkflow">The notification workflow.</param>
        /// <param name="languageLocalizer">The language localizer.</param>
        /// <param name="appSettingsService">The application settings service.</param>
        /// <param name="apiFeedbackWorkflow">The API failure feedback workflow.</param>
        /// <param name="preferencesDataManager">The preferences mapper.</param>
        /// <param name="qBittorrentPreferencesStateService">The current preferences state.</param>
        /// <param name="webApiCapabilityService">The detected API capabilities.</param>
        public DialogWorkflow(
            IDialogService dialogService,
            IApiClient apiClient,
            ISnackbarWorkflow snackbarWorkflow,
            ILanguageLocalizer languageLocalizer,
            IAppSettingsService appSettingsService,
            IApiFeedbackWorkflow apiFeedbackWorkflow,
            IPreferencesDataManager preferencesDataManager,
            IQBittorrentPreferencesStateService qBittorrentPreferencesStateService,
            IWebApiCapabilityService webApiCapabilityService)
        {
            _dialogService = dialogService;
            _apiClient = apiClient;
            _snackbarWorkflow = snackbarWorkflow;
            _languageLocalizer = languageLocalizer;
            _appSettingsService = appSettingsService;
            _apiFeedbackWorkflow = apiFeedbackWorkflow;
            _preferencesDataManager = preferencesDataManager;
            _qBittorrentPreferencesStateService = qBittorrentPreferencesStateService;
            _webApiCapabilityService = webApiCapabilityService;
        }

        /// <inheritdoc />
        public async Task<string?> InvokeAddCategoryDialog(string? initialCategory = null, string? initialSavePath = null)
        {
            var parameters = new DialogParameters();
            var capabilities = await _webApiCapabilityService.GetCapabilityStateAsync();
            var supportsCategoryOptions = capabilities.CompatibilityProfile?.SupportsCategoryShareLimitOptions == true;
            parameters.Add(nameof(CategoryPropertiesDialog.SupportsCategoryOptions), supportsCategoryOptions);
            if (initialCategory is not null)
            {
                parameters.Add(nameof(CategoryPropertiesDialog.Category), initialCategory);
            }

            if (initialSavePath is not null)
            {
                parameters.Add(nameof(CategoryPropertiesDialog.SavePath), initialSavePath);
            }

            AddCurrentPreferences(parameters, nameof(CategoryPropertiesDialog.Preferences));

            var reference = await _dialogService.ShowAsync<CategoryPropertiesDialog>(_languageLocalizer.Translate("TransferListWidget", "New Category"), parameters, NonBlurFormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            var category = (MudCategory)dialogResult.Data;
            var addCategoryResult = supportsCategoryOptions && category.Options is not null
                ? await _apiClient.AddCategoryAsync(category.Name, category.Options)
                : await _apiClient.AddCategoryAsync(category.Name, category.SavePath);
            if (!await _apiFeedbackWorkflow.ProcessResultAsync(addCategoryResult))
            {
                return null;
            }

            return category.Name;
        }

        /// <inheritdoc />
        public async Task InvokeAddTorrentFileDialog(IReadOnlyList<IBrowserFile>? initialFiles = null)
        {
            var parameters = new DialogParameters();
            if (initialFiles is not null)
            {
                parameters.Add(nameof(AddTorrentFileDialog.InitialFiles), initialFiles);
            }

            AddCurrentPreferences(parameters, nameof(AddTorrentFileDialog.Preferences));

            var result = await _dialogService.ShowAsync<AddTorrentFileDialog>(
                _languageLocalizer.Translate("MainWindow", "Add Torrent File..."),
                parameters,
                FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return;
            }

            var options = (AddTorrentFileOptions)dialogResult.Data;
            await UploadTorrentFiles(options.Files, CreateAddTorrentParams(options));
        }

        /// <inheritdoc />
        public Task AddTorrentFilesWithDefaults(IReadOnlyList<IBrowserFile> files)
        {
            return UploadTorrentFiles(files, new AddTorrentParams());
        }

        private async Task UploadTorrentFiles(IReadOnlyList<IBrowserFile> browserFiles, AddTorrentParams addTorrentParams)
        {
            var streams = new List<Stream>();
            var files = new Dictionary<string, Stream>();

            foreach (var file in browserFiles)
            {
                try
                {
                    var stream = file.OpenReadStream(_maxFileSize);
                    streams.Add(stream);

                    var fileName = GetUniqueFileName(file.Name, files.Keys);
                    files.Add(fileName, stream);
                }
                catch (Exception exception)
                {
                    await DisposeStreamsAsync(streams);
                    _snackbarWorkflow.ShowTransientMessage(TranslateApp("Unable to read \"%1\": %2", file.Name, exception.Message), Severity.Error);
                    return;
                }
            }

            addTorrentParams.Torrents = files;

            AddTorrentResult? addTorrentResult = null;
            bool isPending = false;
            try
            {
                var addTorrentResultResult = await _apiClient.AddTorrentAsync(addTorrentParams);
                if (addTorrentResultResult.IsFailure)
                {
                    await _apiFeedbackWorkflow.HandleFailureAsync(
                        addTorrentResultResult,
                        _ => TranslateApp("Unable to add torrent. Please try again."));
                    return;
                }

                if (addTorrentResultResult.IsPending)
                {
                    isPending = true;
                    addTorrentResult = addTorrentResultResult.PendingValue;
                }
                else
                {
                    addTorrentResult = addTorrentResultResult.SuccessValue;
                }
            }
            finally
            {
                foreach (var stream in streams)
                {
                    await stream.DisposeAsync();
                }
            }

            await ShowAddTorrentSnackbarMessage(addTorrentResult!, isPending);
        }

        private static string GetUniqueFileName(string fileName, IEnumerable<string> existingNames)
        {
            if (!existingNames.Contains(fileName, StringComparer.OrdinalIgnoreCase))
            {
                return fileName;
            }

            var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            var counter = 1;

            while (true)
            {
                var candidate = $"{nameWithoutExtension} ({counter}){extension}";
                if (!existingNames.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                {
                    return candidate;
                }

                counter++;
            }
        }

        /// <inheritdoc />
        public async Task InvokeAddTorrentLinkDialog(string? url = null)
        {
            await InvokeAddTorrentLinkDialogWithOutcome(url);
        }

        /// <inheritdoc />
        public async Task<AddTorrentLinkDialogOutcome> InvokeAddTorrentLinkDialogWithOutcome(string? url = null)
        {
            var parameters = new DialogParameters
            {
                { nameof(AddTorrentLinkDialog.Url), url },
            };
            AddCurrentPreferences(parameters, nameof(AddTorrentLinkDialog.Preferences));

            var result = await _dialogService.ShowAsync<AddTorrentLinkDialog>(
                _languageLocalizer.Translate(_downloadFromUrlContext, "Download from URLs"),
                parameters,
                FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return AddTorrentLinkDialogOutcome.Cancelled;
            }

            var options = (AddTorrentLinkOptions)dialogResult.Data;
            var addTorrentParams = CreateAddTorrentParams(options);
            addTorrentParams.Urls = options.Urls;

            AddTorrentResult? addTorrentResult = null;
            bool isPending = false;
            var addTorrentResultResult = await _apiClient.AddTorrentAsync(addTorrentParams);
            if (addTorrentResultResult.IsFailure)
            {
                await _apiFeedbackWorkflow.HandleFailureAsync(
                    addTorrentResultResult,
                    _ => TranslateApp("Unable to add torrent. Please try again."));
                return AddTorrentLinkDialogOutcome.Failed;
            }
            if (addTorrentResultResult.IsPending)
            {
                isPending = true;
                addTorrentResult = addTorrentResultResult.PendingValue;
            }
            else
            {
                addTorrentResult = addTorrentResultResult.SuccessValue;
            }

            await ShowAddTorrentSnackbarMessage(addTorrentResult!, isPending);
            if (addTorrentResult!.SuccessCount == 0 && addTorrentResult.FailureCount > 0 && addTorrentResult.PendingCount == 0)
            {
                return AddTorrentLinkDialogOutcome.Failed;
            }

            return isPending ? AddTorrentLinkDialogOutcome.Pending : AddTorrentLinkDialogOutcome.Added;
        }

        /// <inheritdoc />
        public async Task<bool> InvokeDeleteTorrentDialog(bool confirmTorrentDeletion, params string[] hashes)
        {
            return await InvokeDeleteTorrentDialog(confirmTorrentDeletion, false, hashes);
        }

        /// <inheritdoc />
        public async Task<bool> InvokeDeleteTorrentDialog(bool confirmTorrentDeletion, bool deleteTorrentContentFiles, params string[] hashes)
        {
            if (hashes.Length == 0)
            {
                return false;
            }

            if (!confirmTorrentDeletion)
            {
                var deleteResult = await _apiClient.DeleteTorrentsAsync(TorrentSelector.FromHashes(hashes), deleteTorrentContentFiles);
                var deleteSucceeded = await _apiFeedbackWorkflow.ProcessResultAsync(deleteResult);
                return deleteSucceeded;
            }

            var parameters = new DialogParameters
            {
                { nameof(DeleteDialog.Count), hashes.Length },
                { nameof(DeleteDialog.DefaultDeleteFiles), deleteTorrentContentFiles },
                { nameof(DeleteDialog.SaveDeleteFilesPreference), new Func<bool, Task>(SaveDeleteFilesPreference) },
            };
            if (hashes.Length == 1)
            {
                string? torrentName = null;
                var hash = hashes[0];
                var torrentResult = await _apiClient.GetTorrentAsync(hash, CancellationToken.None);
                if (torrentResult.IsFailure)
                {
                    torrentName = null;
                }
                else
                {
                    var torrent = torrentResult.Value;
                    torrentName = torrent?.Name;
                }

                if (string.IsNullOrWhiteSpace(torrentName))
                {
                    torrentName = hashes[0];
                }
                parameters.Add(nameof(DeleteDialog.TorrentName), torrentName);
            }

            var dialogTitle = _languageLocalizer.Translate("confirmDeletionDlg", "Remove torrent(s)");
            var reference = await _dialogService.ShowAsync<DeleteDialog>(dialogTitle, parameters, ConfirmDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return false;
            }

            if (dialogResult.Data is not bool deleteFiles)
            {
                return false;
            }

            var confirmedDeleteResult = await _apiClient.DeleteTorrentsAsync(TorrentSelector.FromHashes(hashes), deleteFiles);
            var confirmedDeleteSucceeded = await _apiFeedbackWorkflow.ProcessResultAsync(confirmedDeleteResult);
            return confirmedDeleteSucceeded;

            async Task SaveDeleteFilesPreference(bool deleteFiles)
            {
                var savePreferencesResult = await _apiClient.SetApplicationPreferencesAsync(new UpdatePreferences
                {
                    DeleteTorrentContentFiles = deleteFiles,
                });
                if (await _apiFeedbackWorkflow.ProcessResultAsync(savePreferencesResult))
                {
                    await RefreshRuntimePreferencesAsync();
                }
            }
        }

        /// <inheritdoc />
        public async Task ForceRecheckAsync(IEnumerable<string> hashes, bool confirmTorrentRecheck)
        {
            var hashArray = hashes?.ToArray() ?? Array.Empty<string>();
            if (hashArray.Length == 0)
            {
                return;
            }

            if (confirmTorrentRecheck)
            {
                var content = _languageLocalizer.Translate(_confirmRecheckContext, "Are you sure you want to recheck the selected torrent(s)?");
                var confirmed = await ShowConfirmDialog(
                    _languageLocalizer.Translate(_confirmRecheckContext, "Recheck confirmation"),
                    content);
                if (!confirmed)
                {
                    return;
                }
            }

            var recheckResult = await _apiClient.RecheckTorrentsAsync(TorrentSelector.FromHashes(hashArray));
            await _apiFeedbackWorkflow.ProcessResultAsync(recheckResult);
        }

        /// <inheritdoc />
        public async Task InvokeDownloadRateDialog(long rate, IEnumerable<string> hashes)
        {
            var appliedRate = await ShowRateLimitDialog(
                rate,
                _languageLocalizer.Translate(_transferListContext, "Torrent Download Speed Limiting"),
                _languageLocalizer.Translate(_speedLimitContext, "Download limit:"),
                4096L,
                Limits.NoTransferRateLimit);
            if (!appliedRate.HasValue)
            {
                return;
            }

            var setRateResult = await _apiClient.SetTorrentDownloadLimitAsync(TorrentSelector.FromHashes(hashes), appliedRate.Value);
            await _apiFeedbackWorkflow.ProcessResultAsync(setRateResult);
        }

        /// <inheritdoc />
        public async Task<long?> InvokeGlobalDownloadRateDialog(long rate)
        {
            var appliedRate = await ShowRateLimitDialog(
                rate,
                _languageLocalizer.Translate("MainWindow", "Global Download Speed Limit"),
                _languageLocalizer.Translate(_speedLimitContext, "Download limit:"),
                10000L,
                0L);
            if (!appliedRate.HasValue)
            {
                return null;
            }

            var setRateResult = await _apiClient.SetGlobalDownloadLimitAsync(appliedRate.Value);
            if (!await _apiFeedbackWorkflow.ProcessResultAsync(setRateResult))
            {
                return null;
            }

            return appliedRate.Value;
        }

        /// <inheritdoc />
        public async Task<string?> InvokeEditCategoryDialog(string categoryName)
        {
            var categoriesResult = await _apiClient.GetAllCategoriesAsync();
            if (categoriesResult.IsFailure)
            {
                await _apiFeedbackWorkflow.HandleFailureAsync(categoriesResult);
                return null;
            }

            var categories = categoriesResult.Value;
            var category = categories.FirstOrDefault(c => c.Key == categoryName).Value;
            var capabilities = await _webApiCapabilityService.GetCapabilityStateAsync();
            var supportsCategoryOptions = capabilities.CompatibilityProfile?.SupportsCategoryShareLimitOptions == true;
            var parameters = new DialogParameters
            {
                { nameof(CategoryPropertiesDialog.Category), category?.Name },
                { nameof(CategoryPropertiesDialog.SavePath), category?.SavePath },
                { nameof(CategoryPropertiesDialog.OriginalCategory), category },
                { nameof(CategoryPropertiesDialog.SupportsCategoryOptions), supportsCategoryOptions },
            };
            AddCurrentPreferences(parameters, nameof(CategoryPropertiesDialog.Preferences));

            var reference = await _dialogService.ShowAsync<CategoryPropertiesDialog>(_languageLocalizer.Translate("TransferListWidget", "Edit Category"), parameters, NonBlurFormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            var updatedCategory = (MudCategory)dialogResult.Data;
            var editCategoryResult = supportsCategoryOptions && updatedCategory.Options is not null
                ? await _apiClient.EditCategoryAsync(updatedCategory.Name, updatedCategory.Options)
                : await _apiClient.EditCategoryAsync(updatedCategory.Name, updatedCategory.SavePath);
            if (!await _apiFeedbackWorkflow.ProcessResultAsync(editCategoryResult))
            {
                return null;
            }

            return updatedCategory.Name;
        }

        /// <inheritdoc />
        public async Task InvokeRenameFilesDialog(string hash)
        {
            var parameters = new DialogParameters
            {
                { nameof(RenameFilesDialog.Hash), hash },
            };

            await _dialogService.ShowAsync<RenameFilesDialog>(
                _languageLocalizer.Translate(_transferListContext, "Renaming"),
                parameters,
                FullScreenDialogOptions);
        }

        /// <inheritdoc />
        public async Task InvokeRssRulesDialog()
        {
            await _dialogService.ShowAsync<RssRulesDialog>(_languageLocalizer.Translate("AutomatedRssDownloader", "Rss Downloader"), FullScreenDialogOptions);
        }

        /// <inheritdoc />
        public async Task InvokeSetLocationDialog(string? savePath, IEnumerable<string> hashes)
        {
            var hashArray = hashes?.ToArray() ?? Array.Empty<string>();
            if (hashArray.Length == 0)
            {
                return;
            }

            var parameters = new DialogParameters
            {
                { nameof(SetLocationDialog.Location), savePath },
            };

            var result = await _dialogService.ShowAsync<SetLocationDialog>(
                _languageLocalizer.Translate(_transferListContext, "Set location"),
                parameters,
                FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return;
            }

            var location = (string)dialogResult.Data;
            var setLocationResult = await _apiClient.SetTorrentLocationAsync(TorrentSelector.FromHashes(hashArray), location);
            await _apiFeedbackWorkflow.ProcessResultAsync(setLocationResult);
        }

        /// <inheritdoc />
        public async Task InvokeShareRatioDialog(IEnumerable<MudTorrent> torrents)
        {
            var torrentList = torrents.ToList();
            if (torrentList.Count == 0)
            {
                return;
            }

            var shareLimitValues = torrentList
                .Select(t => new ShareLimitMax
                {
                    InactiveSeedingTimeLimit = (int)t.InactiveSeedingTimeLimit,
                    MaxInactiveSeedingTime = (int)t.MaxInactiveSeedingTime,
                    MaxRatio = (float)t.MaxRatio,
                    MaxSeedingTime = t.MaxSeedingTime,
                    RatioLimit = (float)t.RatioLimit,
                    SeedingTimeLimit = t.SeedingTimeLimit,
                    ShareLimitAction = t.ShareLimitAction,
                    ShareLimitsMode = t.ShareLimitsMode,
                })
                .ToList();

            var referenceValue = shareLimitValues[0];
            var capabilities = await _webApiCapabilityService.GetCapabilityStateAsync();
            var supportsMode = capabilities.CompatibilityProfile?.SupportsShareLimitsMode == true;
            var torrentsHaveSameShareRatio = shareLimitValues.Distinct().Count() == 1;

            var parameters = new DialogParameters
            {
                { nameof(ShareRatioDialog.Value), torrentsHaveSameShareRatio ? referenceValue : null },
                { nameof(ShareRatioDialog.CurrentValue), referenceValue },
                { nameof(ShareRatioDialog.SupportsShareLimitsMode), supportsMode },
            };

            var result = await _dialogService.ShowAsync<ShareRatioDialog>(_languageLocalizer.Translate("UpDownRatioDialog", "Torrent Upload/Download Ratio Limiting"), parameters, FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return;
            }

            var shareLimit = (ShareLimit)dialogResult.Data;
            var setShareLimitResult = supportsMode
                ? await _apiClient.SetTorrentShareLimitAsync(
                    TorrentSelector.FromHashes(torrentList.Select(t => t.Hash)),
                    shareLimit.RatioLimit,
                    shareLimit.SeedingTimeLimit,
                    shareLimit.InactiveSeedingTimeLimit,
                    shareLimit.ShareLimitAction ?? ShareLimitAction.Default,
                    shareLimit.ShareLimitsMode ?? ShareLimitsMode.Default)
                : await _apiClient.SetTorrentShareLimitAsync(
                TorrentSelector.FromHashes(torrentList.Select(t => t.Hash)),
                shareLimit.RatioLimit,
                shareLimit.SeedingTimeLimit,
                shareLimit.InactiveSeedingTimeLimit,
                shareLimit.ShareLimitAction ?? ShareLimitAction.Default);
            await _apiFeedbackWorkflow.ProcessResultAsync(setShareLimitResult);
        }

        /// <inheritdoc />
        public async Task InvokeStringFieldDialog(string title, string label, string? value, Func<string, Task> onSuccess)
        {
            var result = await ShowStringFieldDialog(title, label, value);
            if (result is not null)
            {
                await onSuccess(result);
            }
        }

        private static async Task DisposeStreamsAsync(List<Stream> streams)
        {
            foreach (var stream in streams)
            {
                await stream.DisposeAsync();
            }

            streams.Clear();
        }

        /// <inheritdoc />
        public async Task InvokeUploadRateDialog(long rate, IEnumerable<string> hashes)
        {
            var appliedRate = await ShowRateLimitDialog(
                rate,
                _languageLocalizer.Translate(_transferListContext, "Torrent Upload Speed Limiting"),
                _languageLocalizer.Translate(_speedLimitContext, "Upload limit:"),
                4096L,
                Limits.NoTransferRateLimit);
            if (!appliedRate.HasValue)
            {
                return;
            }

            var setRateResult = await _apiClient.SetTorrentUploadLimitAsync(TorrentSelector.FromHashes(hashes), appliedRate.Value);
            await _apiFeedbackWorkflow.ProcessResultAsync(setRateResult);
        }

        /// <inheritdoc />
        public async Task<long?> InvokeGlobalUploadRateDialog(long rate)
        {
            var appliedRate = await ShowRateLimitDialog(
                rate,
                _languageLocalizer.Translate("MainWindow", "Global Upload Speed Limit"),
                _languageLocalizer.Translate(_speedLimitContext, "Upload limit:"),
                10000L,
                0L);
            if (!appliedRate.HasValue)
            {
                return null;
            }

            var setRateResult = await _apiClient.SetGlobalUploadLimitAsync(appliedRate.Value);
            if (!await _apiFeedbackWorkflow.ProcessResultAsync(setRateResult))
            {
                return null;
            }

            return appliedRate.Value;
        }

        /// <inheritdoc />
        public async Task<HashSet<PeerId>?> ShowAddPeersDialog()
        {
            var reference = await _dialogService.ShowAsync<AddPeerDialog>(
                _languageLocalizer.Translate(_peersAdditionContext, "Add Peers"),
                NonBlurFormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return (HashSet<PeerId>)dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<HashSet<string>?> ShowAddTagsDialog()
        {
            var reference = await _dialogService.ShowAsync<AddTagDialog>(
                _languageLocalizer.Translate(_transferListContext, "Add tags"),
                NonBlurFormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return (HashSet<string>)dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<HashSet<string>?> ShowAddTrackersDialog()
        {
            var reference = await _dialogService.ShowAsync<AddTrackerDialog>(
                _languageLocalizer.Translate(_trackersAdditionContext, "Add trackers"),
                NonBlurFormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return (HashSet<string>)dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<(HashSet<string> SelectedColumns, Dictionary<string, int?> ColumnWidths, Dictionary<string, int> ColumnOrder)> ShowColumnsOptionsDialog<T>(
            List<ColumnDefinition<T>> columnDefinitions,
            HashSet<string> selectedColumns,
            Dictionary<string, int?> widths,
            Dictionary<string, int> order)
        {
            var parameters = new DialogParameters
            {
                { nameof(ColumnOptionsDialog<>.Columns), columnDefinitions },
                { nameof(ColumnOptionsDialog<>.SelectedColumns), selectedColumns },
                { nameof(ColumnOptionsDialog<>.Widths), widths },
                { nameof(ColumnOptionsDialog<>.Order), order },
            };

            var reference = await _dialogService.ShowAsync<ColumnOptionsDialog<T>>(
                _languageLocalizer.Translate("AppColumnOptionsDialog", "Choose Columns"),
                parameters,
                FormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return default;
            }

            return ((HashSet<string>, Dictionary<string, int?>, Dictionary<string, int>))dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<bool> ShowConfirmDialog(string title, string content)
        {
            var parameters = new DialogParameters
            {
                { nameof(ConfirmDialog.Content), content },
            };

            var result = await _dialogService.ShowAsync<ConfirmDialog>(title, parameters, ConfirmDialogOptions);
            var dialogResult = await result.Result;

            return dialogResult is not null && !dialogResult.Canceled;
        }

        /// <inheritdoc />
        public async Task ShowConfirmDialog(string title, string content, Func<Task> onSuccess)
        {
            var parameters = new DialogParameters
            {
                { nameof(ConfirmDialog.Content), content },
            };

            var result = await _dialogService.ShowAsync<ConfirmDialog>(title, parameters, ConfirmDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return;
            }

            await onSuccess();
        }

        /// <inheritdoc />
        public async Task ShowConfirmDialog(string title, string content, Action onSuccess)
        {
            await ShowConfirmDialog(
                title,
                content,
                () =>
                {
                    onSuccess();
                    return Task.CompletedTask;
                });
        }

        public async Task<List<PropertyFilterDefinition<T>>?> ShowFilterOptionsDialog<T>(List<PropertyFilterDefinition<T>>? propertyFilterDefinitions)
        {
            var parameters = new DialogParameters
            {
                { nameof(FilterOptionsDialog<>.FilterDefinitions), propertyFilterDefinitions },
            };

            var result = await _dialogService.ShowAsync<FilterOptionsDialog<T>>(
                _languageLocalizer.Translate("AppFilterOptionsDialog", "Filters"),
                parameters,
                FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return (List<PropertyFilterDefinition<T>>?)dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<string?> ShowPathBrowserDialog(string title, string? initialPath, DirectoryContentMode mode, bool allowFolderSelection)
        {
            var parameters = new DialogParameters
            {
                { nameof(PathBrowserDialog.InitialPath), initialPath },
                { nameof(PathBrowserDialog.Mode), mode },
                { nameof(PathBrowserDialog.AllowFolderSelection), allowFolderSelection },
            };

            var reference = await _dialogService.ShowAsync<PathBrowserDialog>(title, parameters, FormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            if (dialogResult.Data is not string selectedPath || string.IsNullOrWhiteSpace(selectedPath))
            {
                return null;
            }

            return selectedPath;
        }

        /// <inheritdoc />
        public async Task<string?> ShowStringFieldDialog(string title, string label, string? value)
        {
            var parameters = new DialogParameters
            {
                { nameof(StringFieldDialog.Label), label },
                { nameof(StringFieldDialog.Value), value },
            };

            var result = await _dialogService.ShowAsync<StringFieldDialog>(title, parameters, FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return (string)dialogResult.Data;
        }

        /// <inheritdoc />
        public async Task<ApplicationCookie?> ShowCookiePropertiesDialog(string title, ApplicationCookie? cookie)
        {
            var parameters = new DialogParameters();
            if (cookie is not null)
            {
                parameters.Add(nameof(CookiePropertiesDialog.Cookie), cookie);
            }

            var reference = await _dialogService.ShowAsync<CookiePropertiesDialog>(title, parameters, FormDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            return dialogResult.Data as ApplicationCookie;
        }

        /// <inheritdoc />
        public async Task ShowSubMenu(IEnumerable<string> hashes, UIAction parent, Dictionary<string, MudTorrent> torrents, QBittorrentPreferences? preferences, HashSet<string> tags, Dictionary<string, MudCategory> categories)
        {
            var parameters = new DialogParameters
            {
                { nameof(SubMenuDialog.ParentAction), parent },
                { nameof(SubMenuDialog.Hashes), hashes },
                { nameof(SubMenuDialog.Torrents), torrents },
                { nameof(SubMenuDialog.Preferences), preferences },
                { nameof(SubMenuDialog.Tags), tags },
                { nameof(SubMenuDialog.Categories), categories },
            };

            await _dialogService.ShowAsync<SubMenuDialog>(parent.Text, parameters, FormDialogOptions);
        }

        /// <inheritdoc />
        public async Task<bool> ShowSearchPluginsDialog()
        {
            var reference = await _dialogService.ShowAsync<SearchPluginsDialog>(_languageLocalizer.Translate("PluginSelectDlg", "Search plugins"), FullScreenDialogOptions);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return false;
            }

            return dialogResult.Data is bool changed && changed;
        }

        /// <summary>
        /// Shows a theme preview dialog.
        /// </summary>
        /// <param name="items">The themes available for preview.</param>
        /// <param name="selectedThemeId">The initially selected theme identifier.</param>
        /// <param name="mode">The preview mode.</param>
        /// <param name="isDarkMode">Whether the preview starts in dark mode.</param>
        /// <param name="currentThemeId">The currently applied persisted theme identifier.</param>
        /// <param name="currentSelectionThemeId">The currently selected pending theme identifier.</param>
        /// <param name="canSaveAndApply">A value indicating whether the details-mode action is enabled.</param>
        /// <returns>The selected theme identifier when confirmed; otherwise, <c>null</c>.</returns>
        public async Task<string?> ShowThemePreviewDialog(
            IReadOnlyList<ThemePreviewDialogItem> items,
            string selectedThemeId,
            ThemePreviewDialogMode mode,
            bool isDarkMode,
            string? currentThemeId = null,
            string? currentSelectionThemeId = null,
            bool canSaveAndApply = false)
        {
            ArgumentNullException.ThrowIfNull(items);

            if (items.Count == 0)
            {
                throw new ArgumentException("At least one preview theme is required.", nameof(items));
            }

            var parameters = new DialogParameters
            {
                { nameof(ThemePreviewDialog.Items), items },
                { nameof(ThemePreviewDialog.SelectedThemeId), selectedThemeId },
                { nameof(ThemePreviewDialog.Mode), mode },
                { nameof(ThemePreviewDialog.IsDarkMode), isDarkMode },
                { nameof(ThemePreviewDialog.CurrentThemeId), currentThemeId },
                { nameof(ThemePreviewDialog.CurrentSelectionThemeId), currentSelectionThemeId },
                { nameof(ThemePreviewDialog.CanSaveAndApply), canSaveAndApply }
            };
            var options = FullScreenDialogOptions with
            {
                FullScreen = false,
                NoHeader = true,
                FullWidth = false
            };

            var reference = await _dialogService.ShowAsync<ThemePreviewDialog>(_languageLocalizer.Translate("AppThemePreviewDialog", "Theme Preview"), parameters, options);
            var dialogResult = await reference.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is not string confirmedThemeId || string.IsNullOrWhiteSpace(confirmedThemeId))
            {
                return null;
            }

            return confirmedThemeId;
        }

        private async Task ShowAddTorrentSnackbarMessage(AddTorrentResult result, bool isPending)
        {
            var settings = await GetAppSettingsSafeAsync();
            if (settings.NotificationsEnabled && settings.TorrentAddedNotificationsEnabled && !settings.TorrentAddedSnackbarsEnabledWithNotifications)
            {
                ShowFailureOnlyAddTorrentSnackbarMessage(result, isPending);
                return;
            }

            ShowDefaultAddTorrentSnackbarMessage(result, isPending);
        }

        private void ShowFailureOnlyAddTorrentSnackbarMessage(AddTorrentResult result, bool isPending)
        {
            if (result.FailureCount <= 0)
            {
                return;
            }

            string failureMessage;
            if (isPending)
            {
                failureMessage = result.FailureCount == 1
                    ? TranslateApp("failed to add %1 torrent", result.FailureCount)
                    : TranslateApp("failed to add %1 torrents", result.FailureCount);
            }
            else
            {
                failureMessage = TranslateApp("failed to add torrent(s)");
            }

            var message = char.ToUpperInvariant(failureMessage[0]) + failureMessage[1..] + ".";
            _snackbarWorkflow.ShowTransientMessage(message, Severity.Error);
        }

        private void ShowDefaultAddTorrentSnackbarMessage(AddTorrentResult result, bool isPending)
        {
            var fragments = new List<string>(3);
            if (result.SuccessCount > 0)
            {
                if (isPending)
                {
                    fragments.Add(result.SuccessCount == 1
                        ? TranslateApp("Added %1 torrent", result.SuccessCount)
                        : TranslateApp("Added %1 torrents", result.SuccessCount));
                }
                else
                {
                    fragments.Add(TranslateApp("Added torrent(s)"));
                }
            }

            if (result.FailureCount > 0)
            {
                string failureMessage;
                if (isPending)
                {
                    failureMessage = result.FailureCount == 1
                        ? TranslateApp("failed to add %1 torrent", result.FailureCount)
                        : TranslateApp("failed to add %1 torrents", result.FailureCount);
                }
                else
                {
                    failureMessage = TranslateApp("failed to add torrent(s)");
                }

                if (fragments.Count == 0)
                {
                    failureMessage = char.ToUpperInvariant(failureMessage[0]) + failureMessage[1..];
                }

                fragments.Add(failureMessage);
            }

            if (isPending && result.PendingCount > 0)
            {
                fragments.Add(result.PendingCount == 1
                    ? TranslateApp("Pending %1 torrent", result.PendingCount)
                    : TranslateApp("Pending %1 torrents", result.PendingCount));
            }

            if (fragments.Count == 0)
            {
                fragments.Add(TranslateApp("No torrents processed"));
            }

            var message = string.Join(" and ", fragments) + '.';

            var severity = Severity.Success;
            if (result.SuccessCount > 0 && result.FailureCount > 0)
            {
                severity = Severity.Warning;
            }
            else if (result.FailureCount > 0)
            {
                severity = Severity.Error;
            }
            else if (result.PendingCount > 0)
            {
                severity = Severity.Info;
            }

            _snackbarWorkflow.ShowTransientMessage(message, severity);
        }

        private async Task<AppSettings> GetAppSettingsSafeAsync()
        {
            try
            {
                return await _appSettingsService.GetSettingsAsync();
            }
            catch
            {
                return AppSettings.Default.Clone();
            }
        }

        private async Task<long?> ShowRateLimitDialog(long rate, string title, string label, long max, long noLimitValue)
        {
            Func<long, string> valueDisplayFunc = v => v == noLimitValue ? "∞" : v.ToString();
            Func<string, long?> valueTryGetFunc = value =>
            {
                if (value == "∞")
                {
                    return noLimitValue;
                }

                if (long.TryParse(value, out var parsedValue) && parsedValue >= noLimitValue && parsedValue <= long.MaxValue / 1024)
                {
                    return parsedValue;
                }

                return null;
            };

            var parameters = new DialogParameters
            {
                { nameof(SliderFieldDialog<>.Min), noLimitValue },
                { nameof(SliderFieldDialog<>.Max), max },
                { nameof(SliderFieldDialog<>.Value), rate / 1024 },
                { nameof(SliderFieldDialog<>.ValueDisplayFunc), valueDisplayFunc },
                { nameof(SliderFieldDialog<>.ValueTryGetFunc), valueTryGetFunc },
                { nameof(SliderFieldDialog<>.InputErrorText), TranslateApp("Enter a valid rate limit.") },
                { nameof(SliderFieldDialog<>.Label), label },
                { nameof(SliderFieldDialog<>.Adornment), Adornment.End },
                { nameof(SliderFieldDialog<>.AdornmentText), _languageLocalizer.Translate(_speedLimitContext, "KiB/s") },
            };

            var result = await _dialogService.ShowAsync<SliderFieldDialog<long>>(
                title,
                parameters,
                FormDialogOptions);
            var dialogResult = await result.Result;
            if (dialogResult is null || dialogResult.Canceled || dialogResult.Data is null)
            {
                return null;
            }

            var kibs = (long)dialogResult.Data;
            return kibs * 1024;
        }

        private string TranslateApp(string source, params object[] arguments)
        {
            return _languageLocalizer.Translate(_appContext, source, arguments);
        }

        private static AddTorrentParams CreateAddTorrentParams(TorrentOptions options)
        {
            var addTorrentParams = new AddTorrentParams
            {
                AddToTopOfQueue = options.AddToTopOfQueue,
                AutoTorrentManagement = options.TorrentManagementMode,
                Category = options.Category,
                DownloadLimit = options.DownloadLimit,
                FirstLastPiecePriority = options.DownloadFirstAndLastPiecesFirst,
                InactiveSeedingTimeLimit = options.InactiveSeedingTimeLimit,
                RatioLimit = options.RatioLimit,
                RenameTorrent = options.RenameTorrent,
                SeedingTimeLimit = options.SeedingTimeLimit,
                SequentialDownload = options.DownloadInSequentialOrder,
                SkipChecking = options.SkipHashCheck,
                Stopped = !options.StartTorrent,
                Tags = options.Tags,
                UploadLimit = options.UploadLimit,
            };

            addTorrentParams.ContentLayout = options.ContentLayout;

            if (!string.IsNullOrWhiteSpace(options.DownloadPath))
            {
                addTorrentParams.DownloadPath = options.DownloadPath;
            }

            if (!options.TorrentManagementMode)
            {
                addTorrentParams.SavePath = options.SavePath;
            }

            if (!string.IsNullOrWhiteSpace(options.Cookie))
            {
                addTorrentParams.Cookie = options.Cookie;
            }

            addTorrentParams.ShareLimitAction = options.ShareLimitAction;
            addTorrentParams.StopCondition = options.StopCondition;

            if (options.UseDownloadPath.HasValue)
            {
                addTorrentParams.UseDownloadPath = options.UseDownloadPath;
            }

            return addTorrentParams;
        }

        private async Task RefreshRuntimePreferencesAsync()
        {
            var preferencesResult = await _apiClient.GetApplicationPreferencesAsync();
            if (preferencesResult.IsFailure)
            {
                await _apiFeedbackWorkflow.HandleFailureAsync(preferencesResult);
                return;
            }

            var preferences = preferencesResult.Value;
            _qBittorrentPreferencesStateService.SetPreferences(_preferencesDataManager.CreateQBittorrentPreferences(preferences));
        }

        private void AddCurrentPreferences(DialogParameters parameters, string parameterName)
        {
            var preferences = _qBittorrentPreferencesStateService.Current;
            if (preferences is not null)
            {
                parameters.Add(parameterName, preferences);
            }
        }
    }
}
