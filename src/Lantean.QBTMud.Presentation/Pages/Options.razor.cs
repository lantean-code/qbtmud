using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.Components.Options;
using Lantean.QBTMud.Components.UI;
using Lantean.QBTMud.Core;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;
using QBittorrent.ApiClient;
using QBittorrent.ApiClient.Models;

namespace Lantean.QBTMud.Pages
{
    public partial class Options
    {
        private const string _languageReloadSnackbarKey = "options-language-reload";
        private readonly SettingsSearchCatalog _settingsSearch = new();
        private int _preferencesVersion;
        private bool _includeSearchFields;

        [Inject]
        protected IWebApiCapabilityService WebApiCapabilityService { get; set; } = default!;

        [Inject]
        protected IDialogWorkflow DialogWorkflow { get; set; } = default!;

        [Inject]
        protected ISnackbarWorkflow SnackbarWorkflow { get; set; } = default!;

        [Inject]
        protected NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        protected IApiClient ApiClient { get; set; } = default!;

        [Inject]
        protected IPreferencesDataManager PreferencesDataManager { get; set; } = default!;

        [Inject]
        protected IQBittorrentPreferencesStateService QBittorrentPreferencesStateService { get; set; } = default!;

        [Inject]
        protected ISettingsStorageService SettingsStorage { get; set; } = default!;

        [Inject]
        protected IApiFeedbackWorkflow ApiFeedbackWorkflow { get; set; } = default!;

        [CascadingParameter(Name = "DrawerOpen")]
        public bool DrawerOpen { get; set; }

        protected int ActiveTab { get; set; }

        protected Preferences? Preferences { get; set; }

        protected WebApiCompatibilityProfile? Compatibility { get; set; }

        protected string? WebUiApiKey { get; set; }

        protected BehaviourOptions? BehaviourOptions { get; set; }

        protected DownloadsOptions? DownloadsOptions { get; set; }

        protected ConnectionOptions? ConnectionOptions { get; set; }

        protected SpeedOptions? SpeedOptions { get; set; }

        protected BitTorrentOptions? BitTorrentOptions { get; set; }

        protected RSSOptions? RSSOptions { get; set; }

        protected WebUIOptions? WebUIOptions { get; set; }

        protected AdvancedOptions? AdvancedOptions { get; set; }

        private UpdatePreferences? UpdatePreferences { get; set; }

        protected bool IsSaving { get; private set; }

        protected override async Task OnInitializedAsync()
        {
            var preferencesResult = await ApiClient.GetApplicationPreferencesAsync();
            if (preferencesResult.IsFailure)
            {
                await ApiFeedbackWorkflow.HandleFailureAsync(preferencesResult);
                return;
            }

            Preferences = preferencesResult.Value;
            var capabilities = await WebApiCapabilityService.GetCapabilityStateAsync();
            Compatibility = capabilities.CompatibilityProfile;
        }

        protected override void OnAfterRender(bool firstRender)
        {
            _settingsSearch.CompleteRender();
        }

        private Task PrepareSettingsSearch()
        {
            if (_includeSearchFields)
            {
                return Task.CompletedTask;
            }

            _includeSearchFields = true;
            var render = _settingsSearch.WaitForRender();
            StateHasChanged();
            return render;
        }

        private void ActivateSearchTab(int tabIndex)
        {
            ActiveTab = tabIndex;
        }

        protected void PreferencesChanged(UpdatePreferences preferences)
        {
            UpdatePreferences = PreferencesDataManager.MergePreferences(UpdatePreferences, preferences);
            _preferencesVersion++;
        }

        protected async Task ValidateExit(LocationChangingContext context)
        {
            if (UpdatePreferences is null)
            {
                return;
            }

            var exit = await DialogWorkflow.ShowConfirmDialog(
                TranslateOptions("Unsaved Changes"),
                TranslateOptions("Are you sure you want to leave without saving your changes?"));

            if (!exit)
            {
                context.PreventNavigation();
            }
        }

        protected void NavigateBack()
        {
            NavigationManager.NavigateToHome();
        }

        protected async Task Undo()
        {
            if (IsSaving)
            {
                return;
            }

            if (BehaviourOptions is not null)
            {
                await BehaviourOptions.ResetAsync();
            }
            if (DownloadsOptions is not null)
            {
                await DownloadsOptions.ResetAsync();
            }
            if (ConnectionOptions is not null)
            {
                await ConnectionOptions.ResetAsync();
            }
            if (SpeedOptions is not null)
            {
                await SpeedOptions.ResetAsync();
            }
            if (BitTorrentOptions is not null)
            {
                await BitTorrentOptions.ResetAsync();
            }
            if (RSSOptions is not null)
            {
                await RSSOptions.ResetAsync();
            }
            if (WebUIOptions is not null)
            {
                await WebUIOptions.ResetAsync();
            }
            if (AdvancedOptions is not null)
            {
                await AdvancedOptions.ResetAsync();
            }

            UpdatePreferences = null;

            await InvokeAsync(StateHasChanged);
        }

        protected async Task Save()
        {
            if (UpdatePreferences is null || IsSaving)
            {
                return;
            }

            IsSaving = true;
            try
            {
                await SaveCore(UpdatePreferences with { }, _preferencesVersion);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private async Task SaveCore(UpdatePreferences preferences, int version)
        {
            var selectedLocale = preferences.Locale;
            var localeChanged = !string.IsNullOrWhiteSpace(selectedLocale)
                && !string.Equals(selectedLocale, Preferences?.Locale, StringComparison.Ordinal);
            var preferencesToSave = await SaveSpeedLimitsAndPreparePreferences(preferences);
            if (preferencesToSave is null)
            {
                return;
            }

            var updateResult = await ApiClient.SetApplicationPreferencesAsync(preferencesToSave);
            if (updateResult.IsFailure)
            {
                await ApiFeedbackWorkflow.HandleFailureAsync(
                    updateResult,
                    _ => TranslateOptions("Unable to save options."));
                return;
            }

            if (localeChanged)
            {
                await SettingsStorage.SetItemAsStringAsync(LanguageStorageKeys.PreferredLocale, selectedLocale!);
            }

            if (version == _preferencesVersion)
            {
                UpdatePreferences = null;
            }
            SnackbarWorkflow.ShowTransient("AppOptions", "Options saved.", Severity.Success);

            var preferencesResult = await ApiClient.GetApplicationPreferencesAsync();
            if (preferencesResult.IsFailure)
            {
                await ApiFeedbackWorkflow.HandleFailureAsync(preferencesResult);
            }
            else
            {
                Preferences = preferencesResult.Value;
                QBittorrentPreferencesStateService.SetPreferences(PreferencesDataManager.CreateQBittorrentPreferences(Preferences));
            }

            if (localeChanged)
            {
                ShowLanguageReloadPrompt();
            }

            await InvokeAsync(StateHasChanged);
        }

        private async Task<UpdatePreferences?> SaveSpeedLimitsAndPreparePreferences(UpdatePreferences preferences)
        {
            if (Compatibility?.SupportsSpeedLimitBatchOperations != true
                || !(preferences.UpLimit.HasValue || preferences.DlLimit.HasValue
                    || preferences.AltUpLimit.HasValue || preferences.AltDlLimit.HasValue))
            {
                return preferences;
            }

            var limitsResult = await ApiClient.GetSpeedLimitsAsync();
            if (limitsResult.IsFailure)
            {
                await ApiFeedbackWorkflow.HandleFailureAsync(limitsResult, _ => TranslateOptions("Unable to save options."));
                return null;
            }

            var current = limitsResult.Value;
            var limits = new SpeedLimits(
                preferences.UpLimit ?? current.UploadLimit,
                preferences.DlLimit ?? current.DownloadLimit,
                preferences.AltUpLimit ?? current.AlternativeUploadLimit,
                preferences.AltDlLimit ?? current.AlternativeDownloadLimit);
            var updateResult = await ApiClient.SetSpeedLimitsAsync(limits);
            if (updateResult.IsFailure)
            {
                await ApiFeedbackWorkflow.HandleFailureAsync(updateResult, _ => TranslateOptions("Unable to save options."));
                return null;
            }

            return preferences with
            {
                UpLimit = null,
                DlLimit = null,
                AltUpLimit = null,
                AltDlLimit = null
            };
        }

        private void ShowLanguageReloadPrompt()
        {
            SnackbarWorkflow.ShowActionMessage(
                LanguageLocalizer.Translate("AppLocalization", "Language preference changed on server. Click Reload to apply it."),
                Severity.Warning,
                LanguageLocalizer.Translate("AppLocalization", "Reload"),
                _ =>
                {
                    NavigationManager.NavigateToHome(forceLoad: true);
                    return Task.CompletedTask;
                },
                key: _languageReloadSnackbarKey,
                configure: options =>
                {
                    options.CloseAfterNavigation = true;
                });
        }

        private string TranslateOptions(string source, params object[] arguments)
        {
            return LanguageLocalizer.Translate("AppOptions", source, arguments);
        }
    }
}
