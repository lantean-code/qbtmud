using System.Net;
using Bunit;
using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.BrowserCapabilities;
using Lantean.QBTMud.Core.Models;
using Lantean.QBTMud.Helpers;
using Lantean.QBTMud.Infrastructure.Configuration;
using Lantean.QBTMud.Infrastructure.Services;
using Lantean.QBTMud.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using QBittorrent.ApiClient;

namespace Lantean.QBTMud.TestSupport.Infrastructure
{
    internal sealed class ComponentTestContext : BunitContext
    {
        private const string _apiClientName = "API";

        private static readonly Uri _baseAddress = new Uri("http://localhost:8080");

        private static readonly IReadOnlyDictionary<string, object?> _defaultLocalStorageValues = new Dictionary<string, object?>
        {
            [WelcomeWizardStorageKeys.Completed] = true,
            [WelcomeWizardStorageKeys.State] = new WelcomeWizardState
            {
                AcknowledgedStepIds = new HashSet<string>(WelcomeWizardStepCatalog.KnownStepIds, StringComparer.Ordinal)
            }
        };

        private readonly TestHttpMessageHandler _httpHandler;
        private readonly TestLocalStorageService _localStorage;
        private readonly TestSessionStorageService _sessionStorage;
        private readonly TestClipboardService _clipboard;

        public ComponentTestContext()
        {
            TestIdHelper.EnableTestIds();
            DefaultWaitTimeout = TimeSpan.FromMinutes(1);

            _httpHandler = new TestHttpMessageHandler();
            _localStorage = new TestLocalStorageService(_defaultLocalStorageValues);
            _sessionStorage = new TestSessionStorageService();
            _clipboard = new TestClipboardService();

            // Keep JS interop permissive while bootstrapping tests.
            JSInterop.Mode = JSRuntimeMode.Loose;

            // Logging/options
            Services.AddLogging(b =>
            {
                b.ClearProviders();
                b.SetMinimumLevel(LogLevel.Debug);
            });
            Services.AddOptions();

            // Core UI services
            Services.AddMudServices(options =>
            {
                options.PopoverOptions.CheckForPopoverProvider = false;
            });

            // Deterministic infrastructure shims
            Services.AddSingleton<ILocalStorageService>(_localStorage);
            Services.AddSingleton<ILocalStorageEntryAdapter, LocalStorageEntryAdapter>();
            Services.AddSingleton<ISettingsStorageService>(_localStorage);
            Services.AddSingleton<IClientDataCacheInvalidationService>(_localStorage);
            Services.AddSingleton<ISessionStorageService>(_sessionStorage);
            Services.AddSingleton<IClipboardService>(_clipboard);
            Services
                .AddOptions<ApiUrlResolverOptions>()
                .Configure(options => options.ApiBaseAddress = new Uri(_baseAddress, "/api/v2/"));
            Services.AddSingleton<IApiUrlResolver, ApiUrlResolver>();
            Services.AddSingleton(typeof(RoutingMode), RoutingMode.Path);
            Services.AddScoped<IInternalUrlProvider, InternalUrlProvider>();
            Services.AddScoped<IMagnetLinkService, MagnetLinkService>();
            // Message handlers used by your HttpClient pipeline
            Services.AddTransient<CookieHandler>();
            Services.AddScoped<HttpLogger>();

            // Named HttpClient "API" like in Program.cs, but with an in-memory handler
            Services
                .AddHttpClient(_apiClientName, client =>
                {
                    client.BaseAddress = new Uri(_baseAddress, "/api/v2/");
                })
                .ConfigurePrimaryHttpMessageHandler(() => _httpHandler)
                .AddHttpMessageHandler<CookieHandler>()
                .RemoveAllLoggers()
                .AddLogger<HttpLogger>(wrapHandlersPipeline: true);

            // App services
            Services.AddQBittorrentApiClient(_apiClientName);
            Services.AddScoped<ILostConnectionWorkflow, LostConnectionWorkflow>();
            Services.AddScoped<IShellSessionWorkflow, ShellSessionWorkflow>();
            Services.AddScoped<IPendingDownloadWorkflow, PendingDownloadWorkflow>();
            Services.AddScoped<IStartupExperienceWorkflow, StartupExperienceWorkflow>();
            Services.AddScoped<IStatusBarWorkflow, StatusBarWorkflow>();
            Services.AddScoped<ITorrentQueryState, TorrentQueryState>();
            Services.AddScoped<IDialogWorkflow, DialogWorkflow>();
            Services.AddScoped<IApiFeedbackWorkflow, ApiFeedbackWorkflow>();
            Services.AddScoped<IAppSettingsService, AppSettingsService>();
            Services.AddSingleton(Mock.Of<IThemeManagerService>());
            Services.AddSingleton(Mock.Of<IAppBuildInfoService>(service =>
                service.GetCurrentBuildInfo() == new AppBuildInfo("Version", "Source")));
            var capabilities = Mock.Of<IWebApiCapabilityService>();
            Mock.Get(capabilities).Setup(service => service.GetCapabilityStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new WebApiCapabilityState(null, false));
            Services.AddSingleton(capabilities);
            Services.AddScoped<IClientDataStorageAdapter, ClientDataStorageAdapter>();
            Services.AddSingleton<IStorageCatalogService, StorageCatalogService>();
            Services.AddScoped<IStorageRoutingService, StorageRoutingService>();
            Services.AddScoped<ClientDataCacheState>();
            Services.AddSingleton<IPendingClientDataJournal>(_localStorage);
            Services.AddScoped<IWelcomeWizardStateService, WelcomeWizardStateService>();
            Services.AddScoped<IWelcomeWizardPlanBuilder, WelcomeWizardPlanBuilder>();
            Services.AddScoped<ISnackbarWorkflow, SnackbarWorkflow>();
            Services.AddScoped<IPwaInstallPromptService, PwaInstallPromptService>();
            Services.AddScoped<IAppSettingsStateService, AppSettingsStateService>();
            Services.AddScoped<IQBittorrentPreferencesStateService, QBittorrentPreferencesStateService>();

            Services.AddSingleton<ITorrentDataManager, TorrentDataManager>();
            Services.AddSingleton<IPeerDataManager, PeerDataManager>();
            Services.AddSingleton<IPreferencesDataManager, PreferencesDataManager>();
            Services.AddSingleton<IRssDataManager, RssDataManager>();
            Services.AddSingleton<IPeriodicTimerFactory, PeriodicTimerFactory>();
            Services.AddSingleton<IManagedTimerRegistry, ManagedTimerRegistry>();
            Services.AddSingleton<IManagedTimerFactory, ManagedTimerFactory>();
            Services.AddScoped<ISpeedHistoryService, SpeedHistoryService>();

            Services.AddTransient<IKeyboardService, KeyboardService>();

            var browserCapabilitiesService = Mock.Of<IBrowserCapabilitiesService>();
            var browserCapabilitiesMock = Mock.Get(browserCapabilitiesService);
            browserCapabilitiesMock.Setup(service => service.IsInitialized).Returns(true);
            browserCapabilitiesMock.Setup(service => service.Capabilities).Returns(new BrowserCapabilityState(
                SupportsHoverPointer: true,
                SupportsHover: true,
                SupportsFinePointer: true,
                SupportsCoarsePointer: false,
                SupportsPointerEvents: true,
                HasTouchInput: false,
                MaxTouchPoints: 0,
                PrefersReducedMotion: false,
                PrefersReducedData: false,
                PrefersDarkColorScheme: false,
                ForcedColorsActive: false,
                PrefersHighContrast: false,
                SupportsClipboardRead: true,
                SupportsClipboardWrite: true,
                SupportsShareApi: true,
                SupportsInstallPrompt: false,
                IsAppleMobilePlatform: false,
                IsStandaloneDisplayMode: false));
            browserCapabilitiesMock.Setup(service => service.EnsureInitialized(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
            Services.AddSingleton(browserCapabilitiesService);

            var languageLocalizer = Mock.Of<ILanguageLocalizer>();
            var localizerMock = Mock.Get(languageLocalizer);
            localizerMock
                .Setup(localizer => localizer.Translate(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object[]>()))
                .Returns((string _, string source, object[] __) => source);
            Services.AddSingleton(languageLocalizer);

            var languageCatalog = Mock.Of<ILanguageCatalog>();
            var languageCatalogMock = Mock.Get(languageCatalog);
            languageCatalogMock
                .Setup(catalog => catalog.Languages)
                .Returns(new List<LanguageCatalogItem> { new("en", "English") });
            languageCatalogMock
                .Setup(catalog => catalog.EnsureInitialized(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            Services.AddSingleton(languageCatalog);

            var languageInitializationService = Mock.Of<ILanguageInitializationService>();
            var languageInitializationMock = Mock.Get(languageInitializationService);
            languageInitializationMock
                .Setup(service => service.EnsureLanguageResourcesInitialized(It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);
            Services.AddSingleton(languageInitializationService);
        }

        public TestLocalStorageService LocalStorage => _localStorage;

        public TestSessionStorageService SessionStorage => _sessionStorage;

        public TestClipboardService Clipboard => _clipboard;

        /// <summary>
        /// Replace IApiClient with a Moq mock (Strict by default). Returns the mock so you can set expectations.
        /// </summary>
        public Mock<IApiClient> UseApiClientMock(MockBehavior behavior = MockBehavior.Strict)
        {
            RemoveServiceDescriptor<IApiClient>();
            var mock = new Mock<IApiClient>(behavior);
            Services.AddSingleton(mock.Object);
            return mock;
        }

        public Mock<ISnackbar> UseSnackbarMock(MockBehavior behavior = MockBehavior.Strict)
        {
            RemoveServiceDescriptor<ISnackbar>();
            var mock = new Mock<ISnackbar>(behavior);
            Services.AddSingleton(mock.Object);
            return mock;
        }

        /// <summary>
        /// Add any singleton instance (helpful for substituting stubs).
        /// </summary>
        public T AddSingleton<T>(T instance) where T : class
        {
            RemoveServiceDescriptor<T>();
            Services.AddSingleton(instance);
            return instance;
        }

        /// <summary>
        /// Add a Moq singleton for any service type (loose/strict).
        /// </summary>
        public Mock<T> AddSingletonMock<T>(MockBehavior behavior = MockBehavior.Strict) where T : class
        {
            RemoveServiceDescriptor<T>();
            var mock = new Mock<T>(behavior);
            Services.AddSingleton(mock.Object);
            return mock;
        }

        /// <summary>
        /// Configure the in-memory HTTP pipeline used by the named "API" HttpClient.
        /// Use this if you want to exercise ApiClient instead of mocking IApiClient.
        /// </summary>
        public void WhenHttp(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _httpHandler.SetResponder(responder);
        }

        /// <summary>
        /// Convenience overload for simple synchronous responders.
        /// </summary>
        public void WhenHttp(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _httpHandler.SetResponder((req, _) => Task.FromResult(responder(req)));
        }

        private void RemoveServiceDescriptor<T>()
        {
            for (var i = Services.Count - 1; i >= 0; i--)
            {
                if (Services[i].ServiceType == typeof(T))
                {
                    Services.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// In-memory primary handler for the named HttpClient ("API").
        /// </summary>
        private sealed class TestHttpMessageHandler : HttpMessageHandler
        {
            private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? _responder;

            public void SetResponder(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (_responder != null)
                {
                    return _responder(request, cancellationToken);
                }

                var notConfigured = new HttpResponseMessage(HttpStatusCode.NotImplemented)
                {
                    Content = new StringContent("{\"error\":\"Test handler not configured\"}")
                };
                return Task.FromResult(notConfigured);
            }
        }
    }
}
