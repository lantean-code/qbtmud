using System.Net;
using AwesomeAssertions;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Core.Filter;
using Lantean.QBTMud.Core.Models;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Moq;
using MudBlazor;
using QBittorrent.ApiClient;
using QBittorrent.ApiClient.Models;
using MudCategory = Lantean.QBTMud.Core.Models.Category;
using MudTorrent = Lantean.QBTMud.Core.Models.Torrent;
using QbtCategory = QBittorrent.ApiClient.Models.Category;
using QbtTorrent = QBittorrent.ApiClient.Models.Torrent;

namespace Lantean.QBTMud.Presentation.Test.Services
{
    public sealed class DialogWorkflowTests
    {
        private readonly IDialogService _dialogService = Mock.Of<IDialogService>();
        private readonly IApiClient _apiClient = Mock.Of<IApiClient>();
        private readonly ISnackbarWorkflow _snackbarWorkflow = Mock.Of<ISnackbarWorkflow>();
        private readonly IAppSettingsService _appSettingsService = Mock.Of<IAppSettingsService>();
        private readonly ILostConnectionWorkflow _lostConnectionWorkflow = Mock.Of<ILostConnectionWorkflow>();
        private readonly IPreferencesDataManager _preferencesDataManager = Mock.Of<IPreferencesDataManager>();
        private readonly IQBittorrentPreferencesStateService _qBittorrentPreferencesStateService = Mock.Of<IQBittorrentPreferencesStateService>();
        private readonly ILanguageLocalizer _languageLocalizer;
        private readonly TestNavigationManager _navigationManager;
        private readonly IApiFeedbackWorkflow _apiFeedbackWorkflow;

        private readonly DialogWorkflow _target;

        private readonly IWebApiCapabilityService _webApiCapabilityService = Mock.Of<IWebApiCapabilityService>();

        public DialogWorkflowTests()
        {
            _languageLocalizer = Mock.Of<ILanguageLocalizer>();
            var localizerMock = Mock.Get(_languageLocalizer);
            localizerMock
                .Setup(localizer => localizer.Translate(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object[]>()))
                .Returns((string _, string source, object[] arguments) => FormatLocalizerString(source, arguments));
            _navigationManager = new TestNavigationManager();

            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = false,
                    TorrentAddedNotificationsEnabled = false,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            _apiFeedbackWorkflow = new ApiFeedbackWorkflow(_lostConnectionWorkflow, _snackbarWorkflow, _languageLocalizer, _navigationManager);
            _target = new DialogWorkflow(
                _dialogService,
                _apiClient,
                _snackbarWorkflow,
                _languageLocalizer,
                _appSettingsService,
                _apiFeedbackWorkflow,
                _preferencesDataManager,
                _qBittorrentPreferencesStateService,
                _webApiCapabilityService);
            Mock.Get(_webApiCapabilityService).Setup(service => service.GetCapabilityStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new WebApiCapabilityState(new Version(2, 15, 1), true));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task GIVEN_Version53Category_WHEN_Saved_THEN_UsesCategoryOptionsOverload(bool edit)
        {
            Mock.Get(_webApiCapabilityService).Setup(service => service.GetCapabilityStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new WebApiCapabilityState(new Version(2, 16, 2), true));
            var options = new TorrentCategoryOptions { SavePath = "SavePath", InheritDownloadPath = true, RatioLimit = -2, ShareLimitsMode = ShareLimitsMode.MatchAll };
            var category = new MudCategory("Category", "SavePath") { Options = options };
            Mock.Get(_dialogService).Setup(service => service.ShowAsync<CategoryPropertiesDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(CreateReference(DialogResult.Ok(category)));
            Mock.Get(_apiClient).Setup(client => client.GetAllCategoriesAsync())
                .ReturnsSuccessAsync(new Dictionary<string, QbtCategory> { ["Category"] = new QbtCategory("Category", "SavePath", null) });
            Mock.Get(_apiClient).Setup(client => client.AddCategoryAsync("Category", options, It.IsAny<CancellationToken>())).ReturnsAsync(ApiResult.CreateSuccess());
            Mock.Get(_apiClient).Setup(client => client.EditCategoryAsync("Category", options, It.IsAny<CancellationToken>())).ReturnsAsync(ApiResult.CreateSuccess());
            var result = edit ? await _target.InvokeEditCategoryDialog("Category") : await _target.InvokeAddCategoryDialog();
            result.Should().Be("Category");
            Mock.Get(_apiClient).Verify(client => client.AddCategoryAsync("Category", options, It.IsAny<CancellationToken>()), edit ? Times.Never() : Times.Once());
            Mock.Get(_apiClient).Verify(client => client.EditCategoryAsync("Category", options, It.IsAny<CancellationToken>()), edit ? Times.Once() : Times.Never());
        }

        [Theory]
        [InlineData(null)]
        [InlineData(ShareLimitsMode.MatchAny)]
        [InlineData(ShareLimitsMode.MatchAll)]
        public async Task GIVEN_Version53ShareLimits_WHEN_Saved_THEN_ForwardsExplicitMode(ShareLimitsMode? mode)
        {
            Mock.Get(_webApiCapabilityService).Setup(service => service.GetCapabilityStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new WebApiCapabilityState(new Version(2, 16, 2), true));
            Mock.Get(_dialogService).Setup(service => service.ShowAsync<ShareRatioDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(CreateReference(DialogResult.Ok(new ShareLimit { RatioLimit = 2, SeedingTimeLimit = 60, InactiveSeedingTimeLimit = 30, ShareLimitsMode = mode })));
            Mock.Get(_apiClient).Setup(client => client.SetTorrentShareLimitAsync(It.IsAny<TorrentSelector>(), 2, 60, 30, ShareLimitAction.Default, mode ?? ShareLimitsMode.Default, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess());
            await _target.InvokeShareRatioDialog(new[] { CreateTorrent("Hash", 2, 60, 30, ShareLimitAction.Default) });
            Mock.Get(_apiClient).Verify(client => client.SetTorrentShareLimitAsync(It.IsAny<TorrentSelector>(), 2, 60, 30, ShareLimitAction.Default, mode ?? ShareLimitsMode.Default, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GIVEN_CategoryCreated_WHEN_InvokeAddCategoryDialog_THEN_ShouldCallApi()
        {
            var reference = CreateReference(DialogResult.Ok(new MudCategory("Name", "SavePath")));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("New Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddCategoryAsync("Name", "SavePath"))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            var result = await _target.InvokeAddCategoryDialog();

            result.Should().Be("Name");
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_InitialValues_WHEN_InvokeAddCategoryDialog_THEN_ShouldPopulateParameters()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("New Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.InvokeAddCategoryDialog("Category", "SavePath");

            result.Should().BeNull();
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<CategoryPropertiesDialog>(
                    "New Category",
                    It.Is<DialogParameters>(parameters => HasCategoryPropertiesDialogParameters(parameters, "Category", "SavePath")),
                    DialogWorkflow.NonBlurFormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeAddCategoryDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("New Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.InvokeAddCategoryDialog();

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_AddCategoryFails_WHEN_InvokeAddCategoryDialog_THEN_ShouldReturnNullAndShowError()
        {
            var reference = CreateReference(DialogResult.Ok(new MudCategory("Name", "SavePath")));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("New Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddCategoryAsync("Name", "SavePath"))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeAddCategoryDialog();

            result.Should().BeNull();
            VerifySnackbar("Failure", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_FileOptions_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldUploadFilesAndDisposeStreams()
        {
            var streamOne = new TrackingStream();
            var streamTwo = new TrackingStream();
            var fileOne = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileOne.Setup(f => f.Name).Returns("Name");
            fileOne.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamOne);
            var fileTwo = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileTwo.Setup(f => f.Name).Returns("SecondName");
            fileTwo.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamTwo);

            var options = CreateTorrentOptions(false, false);
            options.ShareLimitAction = ShareLimitAction.Remove;
            var fileOptions = new AddTorrentFileOptions(new[] { fileOne.Object, fileTwo.Object }, options)
            {
                DownloadPath = "DownloadPath",
                InactiveSeedingTimeLimit = 4,
                RatioLimit = 5F,
                SeedingTimeLimit = 6,
                ShareLimitAction = ShareLimitAction.Remove,
                UseDownloadPath = true,
                Tags = new[] { "Tags" }
            };

            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 1));

            await _target.InvokeAddTorrentFileDialog();

            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.Is<AddTorrentParams>(parameters => MatchesAddTorrentFileParameters(parameters, streamOne, streamTwo))),
                Times.Once);

            streamOne.DisposeAsyncCalled.Should().BeTrue();
            streamTwo.DisposeAsyncCalled.Should().BeTrue();
            fileOne.VerifyAll();
            fileTwo.VerifyAll();

            VerifySnackbar("Added torrent(s) and failed to add torrent(s).", Severity.Warning);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GIVEN_DroppedTorrentFile_WHEN_QuickAdded_THEN_UploadsWithServerDefaultsAndReportsResult(bool accepted)
        {
            var stream = new TrackingStream();
            var file = new Mock<IBrowserFile>(MockBehavior.Strict);
            file.Setup(f => f.Name).Returns("Name.torrent");
            file.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(stream);
            Mock.Get(_apiClient)
                .Setup(client => client.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(accepted ? new AddTorrentResult(1, 0) : new AddTorrentResult(0, 1));

            await _target.AddTorrentFilesWithDefaults([file.Object]);

            Mock.Get(_apiClient).Verify(client => client.AddTorrentAsync(It.Is<AddTorrentParams>(parameters =>
                parameters.Torrents!.Count == 1
                && parameters.Torrents["Name.torrent"] == stream
                && parameters.SavePath == null
                && parameters.Stopped == null
                && parameters.AutoTorrentManagement == null
                && parameters.AddToTopOfQueue == null
                && parameters.ContentLayout == null
                && parameters.StopCondition == null)), Times.Once);
            Mock.Get(_dialogService).VerifyNoOtherCalls();
            stream.DisposeAsyncCalled.Should().BeTrue();
            VerifySnackbar(accepted ? "Added torrent(s)." : "Failed to add torrent(s).", accepted ? Severity.Success : Severity.Error);
        }

        [Fact]
        public async Task GIVEN_FileOpenFails_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldDisposeOpenedStreamsAndShowError()
        {
            var stream = new TrackingStream();
            var fileOne = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileOne.Setup(f => f.Name).Returns("First.torrent");
            fileOne.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(stream);
            var fileTwo = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileTwo.Setup(f => f.Name).Returns("Second.torrent");
            fileTwo.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Throws(new InvalidOperationException("fail"));

            var options = CreateTorrentOptions(false, false);
            var fileOptions = new AddTorrentFileOptions(new[] { fileOne.Object, fileTwo.Object }, options);
            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeAddTorrentFileDialog();

            stream.DisposeAsyncCalled.Should().BeTrue();
            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()), Times.Never);
            VerifySnackbar("Unable to read \"Second.torrent\": fail", Severity.Error);
            fileOne.VerifyAll();
            fileTwo.VerifyAll();
        }

        [Fact]
        public async Task GIVEN_AddTorrentFails_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldDisposeStreamsAndShowError()
        {
            var streamOne = new TrackingStream();
            var streamTwo = new TrackingStream();
            var fileOne = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileOne.Setup(f => f.Name).Returns("One.torrent");
            fileOne.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamOne);
            var fileTwo = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileTwo.Setup(f => f.Name).Returns("Two.torrent");
            fileTwo.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamTwo);

            var options = CreateTorrentOptions(false, false);
            var fileOptions = new AddTorrentFileOptions(new[] { fileOne.Object, fileTwo.Object }, options);
            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            await _target.InvokeAddTorrentFileDialog();

            streamOne.DisposeAsyncCalled.Should().BeTrue();
            streamTwo.DisposeAsyncCalled.Should().BeTrue();
            VerifySnackbar("Unable to add torrent. Please try again.", Severity.Error);
            fileOne.VerifyAll();
            fileTwo.VerifyAll();
        }

        [Fact]
        public async Task GIVEN_AddTorrentFilePending_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldShowPendingSnackbar()
        {
            var stream = new TrackingStream();
            var file = new Mock<IBrowserFile>(MockBehavior.Strict);
            file.Setup(f => f.Name).Returns("Name.torrent");
            file.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(stream);
            var options = CreateTorrentOptions(false, false);
            var fileOptions = new AddTorrentFileOptions(new[] { file.Object }, options);
            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(0, 0, 1, null));

            await _target.InvokeAddTorrentFileDialog();

            stream.DisposeAsyncCalled.Should().BeTrue();
            VerifySnackbar("Pending 1 torrent.", Severity.Info);
            file.VerifyAll();
        }

        [Fact]
        public async Task GIVEN_CurrentPreferences_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldForwardPreferences()
        {
            var preferences = PreferencesFactory.CreateQBittorrentPreferences(_ => { });
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_qBittorrentPreferencesStateService)
                .Setup(service => service.Current)
                .Returns(preferences);
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeAddTorrentFileDialog();

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<AddTorrentFileDialog>(
                    "Add Torrent File...",
                    It.Is<DialogParameters>(parameters => HasReferenceParameter(parameters, nameof(AddTorrentFileDialog.Preferences), preferences)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DuplicateFileNames_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldEnsureUniqueNames()
        {
            var streamOne = new TrackingStream();
            var streamTwo = new TrackingStream();
            var streamThree = new TrackingStream();
            var fileOne = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileOne.Setup(f => f.Name).Returns("Same.torrent");
            fileOne.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamOne);
            var fileTwo = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileTwo.Setup(f => f.Name).Returns("Same.torrent");
            fileTwo.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamTwo);
            var fileThree = new Mock<IBrowserFile>(MockBehavior.Strict);
            fileThree.Setup(f => f.Name).Returns("Same.torrent");
            fileThree.Setup(f => f.OpenReadStream(4194304, It.IsAny<CancellationToken>())).Returns(streamThree);

            var options = CreateTorrentOptions(false, false);
            var fileOptions = new AddTorrentFileOptions(new[] { fileOne.Object, fileTwo.Object, fileThree.Object }, options);
            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsAsync(ApiResult.CreateSuccess<AddTorrentResult, AddTorrentResult>(new AddTorrentResult(0, 0)));

            await _target.InvokeAddTorrentFileDialog();

            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.Is<AddTorrentParams>(parameters => MatchesDuplicateNameAddTorrentFileParameters(parameters))),
                Times.Once);
            streamOne.DisposeAsyncCalled.Should().BeTrue();
            streamTwo.DisposeAsyncCalled.Should().BeTrue();
            streamThree.DisposeAsyncCalled.Should().BeTrue();
            VerifySnackbar("No torrents processed.", Severity.Success);
            fileOne.VerifyAll();
            fileTwo.VerifyAll();
            fileThree.VerifyAll();
        }

        [Fact]
        public async Task GIVEN_CookieProvided_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldSendCookie()
        {
            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 0, 0, null));

            await _target.InvokeAddTorrentLinkDialog();

            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.Is<AddTorrentParams>(parameters => parameters.Cookie == "Cookie")), Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldNotUpload()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeAddTorrentFileDialog();

            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()), Times.Never);
            VerifyNoSnackbar();
        }

        [Fact]
        public async Task GIVEN_NoFiles_WHEN_InvokeAddTorrentFileDialog_THEN_ShouldHandleGracefully()
        {
            var options = CreateTorrentOptions(false, false);
            var fileOptions = new AddTorrentFileOptions(Array.Empty<IBrowserFile>(), options);
            var reference = CreateReference(DialogResult.Ok(fileOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentFileDialog>("Add Torrent File...", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(0, 0));

            await _target.InvokeAddTorrentFileDialog();

            VerifySnackbar("No torrents processed.", Severity.Success);
        }

        [Fact]
        public async Task GIVEN_AddFailuresWithPendingRequests_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldReportPendingOutcome()
        {
            var linkOptions = new AddTorrentLinkOptions("http://one", CreateTorrentOptions(true, true));
            Mock.Get(_dialogService)
                .Setup(service => service.ShowAsync<AddTorrentLinkDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(CreateReference(DialogResult.Ok(linkOptions)));
            Mock.Get(_apiClient).Setup(client => client.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(0, 1, 1, null));

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Pending);
            VerifySnackbar("Failed to add 1 torrent and Pending 1 torrent.", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_PendingLinkAndStructuredAddFailure_WHEN_Retried_THEN_ShouldRetainLinkUntilSuccessful()
        {
            var cancellationToken = Xunit.TestContext.Current.CancellationToken;
            const string pendingKey = "LoggedInLayout.PendingDownload";
            const string processedKey = "LoggedInLayout.LastProcessedDownload";
            const string link = "magnet:?xt=urn:btih:ABC";
            var sessionStorage = new TestSessionStorageService();
            var magnetLinks = new Mock<IMagnetLinkService>();
            magnetLinks.Setup(service => service.ExtractDownloadLink("DownloadUri")).Returns(link);
            var pendingWorkflow = new PendingDownloadWorkflow(sessionStorage, magnetLinks.Object, _target, _navigationManager);
            var options = new AddTorrentLinkOptions(link, CreateTorrentOptions(true, true));
            Mock.Get(_dialogService)
                .Setup(service => service.ShowAsync<AddTorrentLinkDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(CreateReference(DialogResult.Ok(options)));
            Mock.Get(_apiClient).SetupSequence(client => client.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsAsync(ApiResult.CreateFailure<AddTorrentResult, AddTorrentResult>(new ApiFailure { Kind = ApiFailureKind.ServerError, Operation = "AddTorrent", UserMessage = "Failure" }))
                .ReturnsAsync(ApiResult.CreateSuccess<AddTorrentResult, AddTorrentResult>(new AddTorrentResult(1, 0)));

            await pendingWorkflow.CaptureFromUriAsync("DownloadUri", cancellationToken);
            await pendingWorkflow.ProcessAsync(cancellationToken);

            (await sessionStorage.GetItemAsync<string>(pendingKey, cancellationToken)).Should().Be(link);
            (await sessionStorage.GetItemAsync<string>(processedKey, cancellationToken)).Should().BeNull();
            VerifySnackbar("Unable to add torrent. Please try again.", Severity.Error);

            await pendingWorkflow.ProcessAsync(cancellationToken);

            (await sessionStorage.GetItemAsync<string>(pendingKey, cancellationToken)).Should().BeNull();
            (await sessionStorage.GetItemAsync<string>(processedKey, cancellationToken)).Should().Be(link);
            Mock.Get(_apiClient).Verify(client => client.AddTorrentAsync(It.Is<AddTorrentParams>(parameters => parameters.Urls != null && parameters.Urls.SequenceEqual(new[] { link }))), Times.Exactly(2));
            await pendingWorkflow.CaptureFromUriAsync("DownloadUri", cancellationToken);
            await pendingWorkflow.ProcessAsync(cancellationToken);
            Mock.Get(_dialogService).Verify(service => service.ShowAsync<AddTorrentLinkDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions), Times.Exactly(2));
        }

        [Theory]
        [InlineData(AddTorrentLinkDialogOutcome.Added)]
        [InlineData(AddTorrentLinkDialogOutcome.Pending)]
        [InlineData(AddTorrentLinkDialogOutcome.Cancelled)]
        [InlineData(AddTorrentLinkDialogOutcome.Failed)]
        public async Task GIVEN_PendingLink_WHEN_DialogCompletes_THEN_ShouldConsumeOnlyHandledRequests(AddTorrentLinkDialogOutcome outcome)
        {
            var cancellationToken = Xunit.TestContext.Current.CancellationToken;
            const string pendingKey = "LoggedInLayout.PendingDownload";
            const string processedKey = "LoggedInLayout.LastProcessedDownload";
            const string link = "magnet:?xt=urn:btih:ABC";
            var sessionStorage = new TestSessionStorageService();
            var magnetLinks = new Mock<IMagnetLinkService>();
            magnetLinks.Setup(service => service.ExtractDownloadLink("DownloadUri")).Returns(link);
            var pendingWorkflow = new PendingDownloadWorkflow(sessionStorage, magnetLinks.Object, _target, _navigationManager);
            var options = new AddTorrentLinkOptions(link, CreateTorrentOptions(true, true));
            var dialogResult = outcome == AddTorrentLinkDialogOutcome.Cancelled ? DialogResult.Cancel() : DialogResult.Ok(options);
            Mock.Get(_dialogService)
                .Setup(service => service.ShowAsync<AddTorrentLinkDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(CreateReference(dialogResult));
            var add = Mock.Get(_apiClient).Setup(client => client.AddTorrentAsync(It.IsAny<AddTorrentParams>()));
            if (outcome == AddTorrentLinkDialogOutcome.Pending)
            {
                add.ReturnsPending(new AddTorrentResult(0, 0, 1, null));
            }
            else
            {
                add.ReturnsSuccessAsync(outcome == AddTorrentLinkDialogOutcome.Failed ? new AddTorrentResult(0, 1) : new AddTorrentResult(1, 0));
            }

            await pendingWorkflow.CaptureFromUriAsync("DownloadUri", cancellationToken);
            await pendingWorkflow.ProcessAsync(cancellationToken);

            if (outcome == AddTorrentLinkDialogOutcome.Failed)
            {
                (await sessionStorage.GetItemAsync<string>(pendingKey, cancellationToken)).Should().Be(link);
                (await sessionStorage.GetItemAsync<string>(processedKey, cancellationToken)).Should().BeNull();
            }
            else
            {
                (await sessionStorage.GetItemAsync<string>(pendingKey, cancellationToken)).Should().BeNull();
                (await sessionStorage.GetItemAsync<string>(processedKey, cancellationToken)).Should().Be(link);
            }

            Mock.Get(_apiClient).Verify(client => client.AddTorrentAsync(It.IsAny<AddTorrentParams>()), outcome == AddTorrentLinkDialogOutcome.Cancelled ? Times.Never() : Times.Once());
        }

        [Fact]
        public async Task GIVEN_LinkOptions_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldAddTorrent()
        {
            var options = CreateTorrentOptions(true, true);
            options.ShareLimitAction = ShareLimitAction.Remove;
            var linkOptions = new AddTorrentLinkOptions("http://one\nhttp://two", options)
            {
                DownloadPath = "DownloadPath",
                InactiveSeedingTimeLimit = 4,
                RatioLimit = 5F,
                SeedingTimeLimit = 6,
                ShareLimitAction = ShareLimitAction.Remove,
                UseDownloadPath = true,
                Tags = new[] { "Tags" }
            };

            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 0, 0, new[] { "Hash" }));

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Added);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<AddTorrentLinkDialog>(
                    "Download from URLs",
                    It.Is<DialogParameters>(parameters => HasAddTorrentLinkDialogUrlUnsetParameter(parameters)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.Is<AddTorrentParams>(parameters => MatchesAddTorrentLinkParameters(parameters))),
                Times.Once);

            VerifySnackbar("Added torrent(s).", Severity.Success);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldNotAddTorrent()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Cancelled);
            Mock.Get(_apiClient).Verify(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()), Times.Never);
            VerifyNoSnackbar();
        }

        [Fact]
        public async Task GIVEN_AddTorrentFails_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldReportFailure()
        {
            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(0, 1, 0, new[] { "Hash" }));

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Failed);
            VerifySnackbar("Failed to add torrent(s).", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_AddTorrentLinkThrows_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldShowError()
        {
            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Failed);
            VerifySnackbar("Unable to add torrent. Please try again.", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_MixedAddResults_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldShowAggregatedWarning()
        {
            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(2, 2, 1, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Added 2 torrents and failed to add 2 torrents and Pending 1 torrent.", Severity.Warning);
        }

        [Fact]
        public async Task GIVEN_PendingAddRequests_WHEN_InvokeAddTorrentLinkDialog_THEN_ShouldShowPendingInfo()
        {
            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(0, 0, 2, null));

            var outcome = await _target.InvokeAddTorrentLinkDialogWithOutcome();

            outcome.Should().Be(AddTorrentLinkDialogOutcome.Pending);
            VerifySnackbar("Pending 2 torrents.", Severity.Info);
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledAndSnackbarToggleOff_WHEN_AddSucceeds_THEN_ShouldNotShowAddSnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = true,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 0, 0, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifyNoSnackbar();
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledAndSnackbarToggleOff_WHEN_AddHasFailures_THEN_ShouldShowFailureOnlySnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = true,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(2, 2, 1, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Failed to add 2 torrents.", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledAndSnackbarToggleOff_WHEN_AddHasSingleFailure_THEN_ShouldShowSingularFailureOnlySnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = true,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(0, 1, 1, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Failed to add 1 torrent.", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledAndSnackbarToggleOffWithLegacyAddResponse_WHEN_AddHasFailures_THEN_ShouldShowLegacyFailureOnlySnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = true,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(0, 2));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Failed to add torrent(s).", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_AppSettingsLookupThrows_WHEN_AddSucceeds_THEN_ShouldFallbackToDefaultSettingsAndShowDefaultSnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Failure"));

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 0, 0, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Added torrent(s).", Severity.Success);
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledButTorrentAddedTypeDisabled_WHEN_AddSucceeds_THEN_ShouldShowDefaultSnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = false,
                    TorrentAddedSnackbarsEnabledWithNotifications = false
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsSuccessAsync(new AddTorrentResult(1, 0, 0, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Added torrent(s).", Severity.Success);
        }

        [Fact]
        public async Task GIVEN_BrowserNotificationsEnabledAndSnackbarToggleOn_WHEN_AddHasMixedResults_THEN_ShouldShowDefaultAggregatedSnackbar()
        {
            Mock.Get(_appSettingsService)
                .Setup(service => service.GetSettingsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppSettings
                {
                    NotificationsEnabled = true,
                    TorrentAddedNotificationsEnabled = true,
                    TorrentAddedSnackbarsEnabledWithNotifications = true
                });

            var options = CreateTorrentOptions(true, true);
            var linkOptions = new AddTorrentLinkOptions("http://one", options);
            var reference = CreateReference(DialogResult.Ok(linkOptions));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTorrentLinkDialog>("Download from URLs", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.AddTorrentAsync(It.IsAny<AddTorrentParams>()))
                .ReturnsPending(new AddTorrentResult(2, 2, 1, null));

            await _target.InvokeAddTorrentLinkDialog();

            VerifySnackbar("Added 2 torrents and failed to add 2 torrents and Pending 1 torrent.", Severity.Warning);
        }

        [Fact]
        public async Task GIVEN_DeleteWithoutConfirmation_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldDelete()
        {
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(false, "Hash");

            result.Should().BeTrue();
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DeleteWithoutConfirmationAndDeleteFilesPreferenceTrue_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldDeleteFiles()
        {
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), true, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(false, true, "Hash");

            result.Should().BeTrue();
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_NoHashes_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldReturnFalse()
        {
            var result = await _target.InvokeDeleteTorrentDialog(true);

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_ConfirmationDeclined_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldNotDelete()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess<IReadOnlyList<QbtTorrent>>(new List<QbtTorrent> { new(name: "Name") }));

            var result = await _target.InvokeDeleteTorrentDialog(true, "Hash");

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_ConfirmationAccepted_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldDeleteWithFilesOption()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess<IReadOnlyList<QbtTorrent>>(new List<QbtTorrent> { new(name: "Name") }));
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), true, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(true, true, "Hash");

            result.Should().BeTrue();
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<DeleteDialog>(
                    "Remove torrent(s)",
                    It.Is<DialogParameters>(parameters => HasDeleteDialogParameters(parameters, 1, "Name", true)),
                    DialogWorkflow.ConfirmDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DeleteDialogSavePreferenceCallback_WHEN_Invoked_THEN_ShouldPersistDeleteFilesPreference()
        {
            DialogParameters? capturedParameters = null;
            var preferences = PreferencesFactory.CreatePreferences(spec =>
            {
                spec.DeleteTorrentContentFiles = true;
            });
            var qBittorrentPreferences = PreferencesFactory.CreateQBittorrentPreferences(spec =>
            {
                spec.DeleteTorrentContentFiles = true;
            });
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .Callback<string, DialogParameters, DialogOptions?>((_, parameters, _) =>
                {
                    capturedParameters = parameters;
                })
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess<IReadOnlyList<QbtTorrent>>(new List<QbtTorrent> { new(name: "Name") }));
            Mock.Get(_apiClient)
                .Setup(a => a.SetApplicationPreferencesAsync(It.Is<UpdatePreferences>(preferences => preferences.DeleteTorrentContentFiles ?? false)))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();
            Mock.Get(_apiClient)
                .Setup(a => a.GetApplicationPreferencesAsync())
                .ReturnsSuccessAsync(preferences);
            Mock.Get(_preferencesDataManager)
                .Setup(manager => manager.CreateQBittorrentPreferences(preferences))
                .Returns(qBittorrentPreferences);
            Mock.Get(_qBittorrentPreferencesStateService)
                .Setup(service => service.SetPreferences(qBittorrentPreferences))
                .Returns(true)
                .Verifiable();

            await _target.InvokeDeleteTorrentDialog(true, false, "Hash");

            capturedParameters.Should().NotBeNull();
            var callback = capturedParameters![nameof(DeleteDialog.SaveDeleteFilesPreference)] as Func<bool, Task>;
            callback.Should().NotBeNull();
            await callback!(true);

            Mock.Get(_apiClient).Verify();
            Mock.Get(_qBittorrentPreferencesStateService).Verify();
        }

        [Fact]
        public async Task GIVEN_DeleteDialogSavePreferenceRefreshFails_WHEN_CallbackInvoked_THEN_ShouldShowApiFailure()
        {
            DialogParameters? capturedParameters = null;
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .Callback<string, DialogParameters, DialogOptions?>((_, parameters, _) =>
                {
                    capturedParameters = parameters;
                })
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess<IReadOnlyList<QbtTorrent>>(new List<QbtTorrent> { new(name: "Name") }));
            Mock.Get(_apiClient)
                .Setup(a => a.SetApplicationPreferencesAsync(It.Is<UpdatePreferences>(preferences => preferences.DeleteTorrentContentFiles ?? false)))
                .ReturnsAsync(ApiResult.CreateSuccess());
            Mock.Get(_apiClient)
                .Setup(a => a.GetApplicationPreferencesAsync())
                .ReturnsFailure(ApiFailureKind.ServerError, "Refresh failed", HttpStatusCode.InternalServerError);

            await _target.InvokeDeleteTorrentDialog(true, false, "Hash");

            capturedParameters.Should().NotBeNull();
            var callback = capturedParameters![nameof(DeleteDialog.SaveDeleteFilesPreference)] as Func<bool, Task>;
            callback.Should().NotBeNull();
            await callback!(true);

            VerifySnackbar("Refresh failed", Severity.Error);
            Mock.Get(_qBittorrentPreferencesStateService).Verify(service => service.SetPreferences(It.IsAny<QBittorrentPreferences>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_SingleHashAndTorrentLookupFails_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldFallbackToHashAsName()
        {
            var reference = CreateReference(DialogResult.Ok(false));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsFailure(ApiFailureKind.ServerError, "Message", HttpStatusCode.InternalServerError);
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(true, "Hash");

            result.Should().BeTrue();
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<DeleteDialog>(
                    "Remove torrent(s)",
                    It.Is<DialogParameters>(parameters => HasDeleteDialogParameters(parameters, 1, "Hash", false)),
                    DialogWorkflow.ConfirmDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_SingleHashAndTorrentLookupReturnsEmpty_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldFallbackToHashAsName()
        {
            var reference = CreateReference(DialogResult.Ok(false));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsSuccessAsync(Array.Empty<QbtTorrent>());
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(true, "Hash");

            result.Should().BeTrue();
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<DeleteDialog>(
                    "Remove torrent(s)",
                    It.Is<DialogParameters>(parameters => HasDeleteDialogParameters(parameters, 1, "Hash", false)),
                    DialogWorkflow.ConfirmDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_MultipleHashes_WHEN_InvokeDeleteTorrentDialog_THEN_ShouldUsePluralTitle()
        {
            var reference = CreateReference(DialogResult.Ok(false));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHashes("Hash", "Other"), false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess())
                .Verifiable();

            var result = await _target.InvokeDeleteTorrentDialog(true, "Hash", "Other");

            result.Should().BeTrue();
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<DeleteDialog>(
                    "Remove torrent(s)",
                    It.Is<DialogParameters>(parameters => HasDeleteDialogParameters(parameters, 2, null, false)),
                    DialogWorkflow.ConfirmDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DeleteWithoutConfirmation_WHEN_DeleteFails_THEN_ShouldReturnFalseAndShowError()
        {
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), false, It.IsAny<CancellationToken>()))
                .ReturnsFailure(ApiFailureKind.ServerError, "Delete failed", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeDeleteTorrentDialog(false, "Hash");

            result.Should().BeFalse();
            VerifySnackbar("Delete failed", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_ConfirmationAccepted_WHEN_DeleteFails_THEN_ShouldReturnFalseAndShowError()
        {
            var reference = CreateReference(DialogResult.Ok(false));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<DeleteDialog>("Remove torrent(s)", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.GetTorrentListAsync(null, null, null, null, null, null, null, null, null, null, TorrentSelector.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ApiResult.CreateSuccess<IReadOnlyList<QbtTorrent>>(new List<QbtTorrent> { new(name: "Name") }));
            Mock.Get(_apiClient)
                .Setup(a => a.DeleteTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), false, It.IsAny<CancellationToken>()))
                .ReturnsFailure(ApiFailureKind.ServerError, "Delete failed", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeDeleteTorrentDialog(true, "Hash");

            result.Should().BeFalse();
            VerifySnackbar("Delete failed", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_NoHashes_WHEN_ForceRecheckAsync_THEN_ShouldNotInvokeApi()
        {
            await _target.ForceRecheckAsync(Array.Empty<string>(), false);

            Mock.Get(_apiClient).Verify(a => a.RecheckTorrentsAsync(It.IsAny<TorrentSelector>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_NullHashes_WHEN_ForceRecheckAsync_THEN_ShouldNotInvokeApi()
        {
            await _target.ForceRecheckAsync(null!, false);

            Mock.Get(_apiClient).Verify(a => a.RecheckTorrentsAsync(It.IsAny<TorrentSelector>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_RecheckWithoutConfirmation_WHEN_ForceRecheckAsync_THEN_ShouldCallApi()
        {
            Mock.Get(_apiClient)
                .Setup(a => a.RecheckTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.ForceRecheckAsync(new[] { "Hash" }, false);

            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_RecheckConfirmationDeclined_WHEN_ForceRecheckAsync_THEN_ShouldNotCallApi()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Recheck confirmation", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);

            await _target.ForceRecheckAsync(new[] { "Hash" }, true);

            Mock.Get(_apiClient).Verify(a => a.RecheckTorrentsAsync(It.IsAny<TorrentSelector>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_RecheckConfirmationAccepted_WHEN_ForceRecheckAsync_THEN_ShouldCallApi()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Recheck confirmation", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.RecheckTorrentsAsync(TorrentSelectorTestHelper.FromHash("Hash"), It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.ForceRecheckAsync(new[] { "Hash" }, true);

            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_MultipleHashes_WHEN_ForceRecheckAsync_THEN_ShouldPluralizeConfirmation()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Recheck confirmation", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.RecheckTorrentsAsync(TorrentSelectorTestHelper.FromHashes("Hash", "Other"), It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.ForceRecheckAsync(new[] { "Hash", "Other" }, true);

            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_InvokeDownloadRateDialog_THEN_ShouldUpdateRate()
        {
            var reference = CreateReference(DialogResult.Ok(3L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Download Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetTorrentDownloadLimitAsync(TorrentSelectorTestHelper.FromHash("Hash"), 3072, It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.InvokeDownloadRateDialog(2048, new[] { "Hash" });

            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeDownloadRateDialog_THEN_ShouldNotUpdateRate()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Download Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeDownloadRateDialog(2048, new[] { "Hash" });

            Mock.Get(_apiClient).Verify(a => a.SetTorrentDownloadLimitAsync(It.IsAny<TorrentSelector>(), It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_DownloadRateDialog_WHEN_BuildingParameters_THEN_ValueFuncsCoverBranches()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Download Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeDownloadRateDialog(1024, new[] { "Hash" });

            Mock.Get(_dialogService)
                .Verify(s => s.ShowAsync<SliderFieldDialog<long>>(
                    "Torrent Download Speed Limiting",
                    It.Is<DialogParameters>(parameters => HasDownloadRateDialogValueFunctions(parameters)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_InvokeUploadRateDialog_THEN_ShouldUpdateRate()
        {
            var reference = CreateReference(DialogResult.Ok(4L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Upload Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetTorrentUploadLimitAsync(TorrentSelectorTestHelper.FromHash("Hash"), 4096, It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.InvokeUploadRateDialog(1024, new[] { "Hash" });

            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeUploadRateDialog_THEN_ShouldNotUpdateRate()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Upload Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeUploadRateDialog(1024, new[] { "Hash" });

            Mock.Get(_apiClient).Verify(a => a.SetTorrentUploadLimitAsync(It.IsAny<TorrentSelector>(), It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_UploadRateDialog_WHEN_BuildingParameters_THEN_ValueFuncsCoverBranches()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Torrent Upload Speed Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeUploadRateDialog(1024, new[] { "Hash" });

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SliderFieldDialog<long>>(
                    "Torrent Upload Speed Limiting",
                    It.Is<DialogParameters>(parameters => HasUploadRateDialogValueFunctions(parameters)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_InvokeGlobalDownloadRateDialog_THEN_ShouldUpdateRateAndReturnAppliedValue()
        {
            var reference = CreateReference(DialogResult.Ok(5L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Download Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetGlobalDownloadLimitAsync(5120))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            var result = await _target.InvokeGlobalDownloadRateDialog(2048);

            result.Should().Be(5120);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeGlobalDownloadRateDialog_THEN_ShouldNotUpdateRate()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Download Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.InvokeGlobalDownloadRateDialog(2048);

            result.Should().BeNull();
            Mock.Get(_apiClient).Verify(a => a.SetGlobalDownloadLimitAsync(It.IsAny<long>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_SetGlobalDownloadLimitFails_WHEN_InvokeGlobalDownloadRateDialog_THEN_ShouldReturnNullAndShowError()
        {
            var reference = CreateReference(DialogResult.Ok(5L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Download Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetGlobalDownloadLimitAsync(5120))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeGlobalDownloadRateDialog(2048);

            result.Should().BeNull();
            VerifySnackbar("Failure", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_GlobalDownloadRateDialog_WHEN_BuildingParameters_THEN_UsesGlobalRangeAndValueFuncs()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Download Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeGlobalDownloadRateDialog(1024);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SliderFieldDialog<long>>(
                    "Global Download Speed Limit",
                    It.Is<DialogParameters>(parameters => HasGlobalRateDialogParameters(parameters, "Download limit:", 10000L)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_InvokeGlobalUploadRateDialog_THEN_ShouldUpdateRateAndReturnAppliedValue()
        {
            var reference = CreateReference(DialogResult.Ok(6L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Upload Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetGlobalUploadLimitAsync(6144))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            var result = await _target.InvokeGlobalUploadRateDialog(1024);

            result.Should().Be(6144);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeGlobalUploadRateDialog_THEN_ShouldNotUpdateRate()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Upload Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.InvokeGlobalUploadRateDialog(1024);

            result.Should().BeNull();
            Mock.Get(_apiClient).Verify(a => a.SetGlobalUploadLimitAsync(It.IsAny<long>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_SetGlobalUploadLimitFails_WHEN_InvokeGlobalUploadRateDialog_THEN_ShouldReturnNullAndShowError()
        {
            var reference = CreateReference(DialogResult.Ok(6L));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Upload Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetGlobalUploadLimitAsync(6144))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeGlobalUploadRateDialog(1024);

            result.Should().BeNull();
            VerifySnackbar("Failure", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_GlobalUploadRateDialog_WHEN_BuildingParameters_THEN_UsesGlobalRangeAndValueFuncs()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SliderFieldDialog<long>>("Global Upload Speed Limit", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeGlobalUploadRateDialog(1024);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SliderFieldDialog<long>>(
                    "Global Upload Speed Limit",
                    It.Is<DialogParameters>(parameters => HasGlobalRateDialogParameters(parameters, "Upload limit:", 10000L)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_CategoryFound_WHEN_InvokeEditCategoryDialog_THEN_ShouldCallApi()
        {
            var categories = new Dictionary<string, QbtCategory>
            {
                { "Category", new QbtCategory("Category", "SavePath", new DownloadPathOption(true, "DownloadPath")) }
            };
            Mock.Get(_apiClient)
                .Setup(a => a.GetAllCategoriesAsync())
                .ReturnsSuccessAsync(categories);
            var reference = CreateReference(DialogResult.Ok(new MudCategory("Name", "SavePath")));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("Edit Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.EditCategoryAsync("Name", "SavePath"))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            var result = await _target.InvokeEditCategoryDialog("Category");

            result.Should().Be("Name");
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<CategoryPropertiesDialog>(
                    "Edit Category",
                    It.Is<DialogParameters>(parameters => HasCategoryPropertiesDialogParameters(parameters, "Category", "SavePath")),
                    DialogWorkflow.NonBlurFormDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeEditCategoryDialog_THEN_ShouldReturnNull()
        {
            var categories = new Dictionary<string, QbtCategory>();
            Mock.Get(_apiClient)
                .Setup(a => a.GetAllCategoriesAsync())
                .ReturnsSuccessAsync(categories);
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("Edit Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.InvokeEditCategoryDialog("Category");

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_GetAllCategoriesFails_WHEN_InvokeEditCategoryDialog_THEN_ShouldReturnNullAndShowError()
        {
            Mock.Get(_apiClient)
                .Setup(a => a.GetAllCategoriesAsync())
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeEditCategoryDialog("Category");

            result.Should().BeNull();
            VerifySnackbar("Failure", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_EditCategoryFails_WHEN_InvokeEditCategoryDialog_THEN_ShouldReturnNullAndShowError()
        {
            var categories = new Dictionary<string, QbtCategory>
            {
                { "Category", new QbtCategory("Category", "SavePath", new DownloadPathOption(true, "DownloadPath")) }
            };
            Mock.Get(_apiClient)
                .Setup(a => a.GetAllCategoriesAsync())
                .ReturnsSuccessAsync(categories);
            var reference = CreateReference(DialogResult.Ok(new MudCategory("Name", "SavePath")));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CategoryPropertiesDialog>("Edit Category", It.IsAny<DialogParameters>(), DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.EditCategoryAsync("Name", "SavePath"))
                .ReturnsFailure(ApiFailureKind.ServerError, "Failure", HttpStatusCode.InternalServerError);

            var result = await _target.InvokeEditCategoryDialog("Category");

            result.Should().BeNull();
            VerifySnackbar("Failure", Severity.Error);
        }

        [Fact]
        public async Task GIVEN_Hash_WHEN_InvokeRenameFilesDialog_THEN_ShouldForwardParameters()
        {
            var reference = new Mock<IDialogReference>();
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<RenameFilesDialog>("Renaming", It.IsAny<DialogParameters>(), DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference.Object);

            await _target.InvokeRenameFilesDialog("Hash");

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<RenameFilesDialog>(
                    "Renaming",
                    It.Is<DialogParameters>(parameters => HasStringParameter(parameters, nameof(RenameFilesDialog.Hash), "Hash")),
                    DialogWorkflow.FullScreenDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_InvokeRssRulesDialog_WHEN_Executed_THEN_ShouldOpenDialog()
        {
            var reference = new Mock<IDialogReference>();
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<RssRulesDialog>("Rss Downloader", DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference.Object)
                .Verifiable();

            await _target.InvokeRssRulesDialog();

            Mock.Get(_dialogService).Verify();
        }

        [Fact]
        public async Task GIVEN_NoHashes_WHEN_InvokeSetLocationDialog_THEN_ShouldReturnImmediately()
        {
            await _target.InvokeSetLocationDialog("SavePath", Array.Empty<string>());

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SetLocationDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), It.IsAny<DialogOptions>()), Times.Never);
            Mock.Get(_apiClient).Verify(a => a.SetTorrentLocationAsync(It.IsAny<TorrentSelector>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_NullHashes_WHEN_InvokeSetLocationDialog_THEN_ShouldReturnImmediately()
        {
            await _target.InvokeSetLocationDialog("SavePath", null!);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SetLocationDialog>(It.IsAny<string>(), It.IsAny<DialogParameters>(), It.IsAny<DialogOptions>()), Times.Never);
            Mock.Get(_apiClient).Verify(a => a.SetTorrentLocationAsync(It.IsAny<TorrentSelector>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_InvokeSetLocationDialog_THEN_ShouldUpdateLocation()
        {
            var reference = CreateReference(DialogResult.Ok("UpdatedPath"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SetLocationDialog>("Set location", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetTorrentLocationAsync(TorrentSelectorTestHelper.FromHashes("Hash", "Other"), "UpdatedPath", It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.InvokeSetLocationDialog("SavePath", new[] { "Hash", "Other" });

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SetLocationDialog>(
                    "Set location",
                    It.Is<DialogParameters>(parameters => HasSetLocationDialogParameters(parameters, "SavePath")),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeSetLocationDialog_THEN_ShouldNotUpdateLocation()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SetLocationDialog>("Set location", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeSetLocationDialog("SavePath", new[] { "Hash" });

            Mock.Get(_apiClient).Verify(a => a.SetTorrentLocationAsync(It.IsAny<TorrentSelector>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_NullDialogResult_WHEN_InvokeSetLocationDialog_THEN_ShouldNotUpdateLocation()
        {
            var reference = new Mock<IDialogReference>();
            reference.Setup(r => r.Result).ReturnsAsync((DialogResult?)null);
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SetLocationDialog>("Set location", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference.Object);

            await _target.InvokeSetLocationDialog("SavePath", new[] { "Hash" });

            Mock.Get(_apiClient).Verify(a => a.SetTorrentLocationAsync(It.IsAny<TorrentSelector>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_NullDialogData_WHEN_InvokeSetLocationDialog_THEN_ShouldNotUpdateLocation()
        {
            var reference = CreateReference(DialogResult.Ok((string?)null));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SetLocationDialog>("Set location", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeSetLocationDialog("SavePath", new[] { "Hash" });

            Mock.Get(_apiClient).Verify(a => a.SetTorrentLocationAsync(It.IsAny<TorrentSelector>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_NoTorrents_WHEN_InvokeShareRatioDialog_THEN_ShouldReturnImmediately()
        {
            await _target.InvokeShareRatioDialog(Enumerable.Empty<MudTorrent>());

            Mock.Get(_dialogService).Invocations.Should().BeEmpty();
            Mock.Get(_apiClient).Invocations.Should().BeEmpty();
        }

        [Fact]
        public async Task GIVEN_TorrentsWithDistinctShareRatios_WHEN_InvokeShareRatioDialogConfirmed_THEN_ShouldUpdateShareLimits()
        {
            var torrents = new[]
            {
                CreateTorrent("Hash", 2F, 3, 4, ShareLimitAction.Stop),
                CreateTorrent("SecondHash", 3F, 3, 4, ShareLimitAction.Remove)
            };

            var reference = CreateReference(DialogResult.Ok(new ShareLimit
            {
                RatioLimit = 5F,
                SeedingTimeLimit = 6,
                InactiveSeedingTimeLimit = 7,
                ShareLimitAction = ShareLimitAction.Remove
            }));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ShareRatioDialog>("Torrent Upload/Download Ratio Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetTorrentShareLimitAsync(TorrentSelectorTestHelper.FromHashes("Hash", "SecondHash"), 5F, 6, 7, ShareLimitAction.Remove, It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.InvokeShareRatioDialog(torrents);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<ShareRatioDialog>(
                    "Torrent Upload/Download Ratio Limiting",
                    It.Is<DialogParameters>(parameters => HasDistinctShareRatioDialogParameters(parameters)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
            Mock.Get(_apiClient).Verify();
        }

        [Fact]
        public async Task GIVEN_TorrentsWithMatchingShareRatios_WHEN_InvokeShareRatioDialogConfirmed_THEN_ShouldProvideExistingValue()
        {
            var torrents = new[]
            {
                CreateTorrent("Hash", 2F, 3, 4, ShareLimitAction.Stop),
                CreateTorrent("SecondHash", 2F, 3, 4, ShareLimitAction.Stop)
            };

            var reference = CreateReference(DialogResult.Ok(new ShareLimit
            {
                RatioLimit = 5F,
                SeedingTimeLimit = 6,
                InactiveSeedingTimeLimit = 7,
                ShareLimitAction = ShareLimitAction.Remove
            }));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ShareRatioDialog>("Torrent Upload/Download Ratio Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            Mock.Get(_apiClient)
                .Setup(a => a.SetTorrentShareLimitAsync(TorrentSelectorTestHelper.FromHashes("Hash", "SecondHash"), 5F, 6, 7, ShareLimitAction.Remove, It.IsAny<CancellationToken>()))
                .ReturnsSuccess(Task.CompletedTask)
                .Verifiable();

            await _target.InvokeShareRatioDialog(torrents);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<ShareRatioDialog>(
                    "Torrent Upload/Download Ratio Limiting",
                    It.Is<DialogParameters>(parameters => HasMatchingShareRatioDialogParameters(parameters)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_InvokeShareRatioDialog_THEN_ShouldNotUpdateLimits()
        {
            var torrents = new[] { CreateTorrent("Hash", 2F, 3, 4, ShareLimitAction.Stop) };
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ShareRatioDialog>("Torrent Upload/Download Ratio Limiting", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            await _target.InvokeShareRatioDialog(torrents);

            Mock.Get(_apiClient).Verify(a => a.SetTorrentShareLimitAsync(It.IsAny<TorrentSelector>(), It.IsAny<float>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<ShareLimitAction?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GIVEN_ValueReturned_WHEN_InvokeStringFieldDialog_THEN_ShouldInvokeSuccess()
        {
            var reference = CreateReference(DialogResult.Ok("Value"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<StringFieldDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            var invoked = false;

            await _target.InvokeStringFieldDialog("Title", "Label", "Value", value =>
            {
                invoked = value == "Value";
                return Task.CompletedTask;
            });

            invoked.Should().BeTrue();
        }

        [Fact]
        public async Task GIVEN_ValueMissing_WHEN_InvokeStringFieldDialog_THEN_ShouldNotInvokeSuccess()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<StringFieldDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);
            var invoked = false;

            await _target.InvokeStringFieldDialog("Title", "Label", "Value", _ =>
            {
                invoked = true;
                return Task.CompletedTask;
            });

            invoked.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_PeersAdded_WHEN_ShowAddPeersDialog_THEN_ShouldReturnPeers()
        {
            var peers = new HashSet<PeerId> { new PeerId("Host", 1) };
            var reference = CreateReference(DialogResult.Ok(peers));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddPeerDialog>("Add Peers", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddPeersDialog();

            result.Should().BeEquivalentTo(peers);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowAddPeersDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddPeerDialog>("Add Peers", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddPeersDialog();

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_TagsAdded_WHEN_ShowAddTagsDialog_THEN_ShouldReturnTags()
        {
            var tags = new HashSet<string> { "Tag" };
            var reference = CreateReference(DialogResult.Ok(tags));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTagDialog>("Add tags", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddTagsDialog();

            result.Should().BeEquivalentTo(tags);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowAddTagsDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTagDialog>("Add tags", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddTagsDialog();

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_TrackersAdded_WHEN_ShowAddTrackersDialog_THEN_ShouldReturnTrackers()
        {
            var trackers = new HashSet<string> { "Tracker" };
            var reference = CreateReference(DialogResult.Ok(trackers));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTrackerDialog>("Add trackers", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddTrackersDialog();

            result.Should().BeEquivalentTo(trackers);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowAddTrackersDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<AddTrackerDialog>("Add trackers", DialogWorkflow.NonBlurFormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowAddTrackersDialog();

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_ColumnOptionsReturned_WHEN_ShowColumnsOptionsDialog_THEN_ShouldReturnValues()
        {
            var columns = new[] { new ColumnDefinition<string>("Header", value => value) };
            var selected = new HashSet<string> { "Header" };
            var widths = new Dictionary<string, int?> { { "Header", 10 } };
            var order = new Dictionary<string, int> { { "Header", 0 } };
            var reference = CreateReference(DialogResult.Ok((selected, widths, order)));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ColumnOptionsDialog<string>>("Choose Columns", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowColumnsOptionsDialog(columns.ToList(), selected, widths, order);

            result.SelectedColumns.Should().BeEquivalentTo(selected);
            result.ColumnWidths.Should().BeEquivalentTo(widths);
            result.ColumnOrder.Should().BeEquivalentTo(order);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowColumnsOptionsDialog_THEN_ShouldReturnDefault()
        {
            var columns = new[] { new ColumnDefinition<string>("Header", value => value) };
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ColumnOptionsDialog<string>>("Choose Columns", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowColumnsOptionsDialog(columns.ToList(), new HashSet<string>(), new Dictionary<string, int?>(), new Dictionary<string, int>());

            result.SelectedColumns.Should().BeNull();
            result.ColumnWidths.Should().BeNull();
            result.ColumnOrder.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_DialogConfirmed_WHEN_ShowConfirmDialog_THEN_ShouldReturnTrue()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowConfirmDialog("Title", "Content");

            result.Should().BeTrue();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowConfirmDialog_THEN_ShouldReturnFalse()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowConfirmDialog("Title", "Content");

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_NullResult_WHEN_ShowConfirmDialog_THEN_ShouldReturnFalse()
        {
            var reference = new Mock<IDialogReference>();
            reference.Setup(r => r.Result).Returns(Task.FromResult<DialogResult?>(null));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference.Object);

            var result = await _target.ShowConfirmDialog("Title", "Content");

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_ConfirmationAccepted_WHEN_ShowConfirmDialogWithTask_THEN_ShouldInvokeCallback()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            var invoked = false;

            await _target.ShowConfirmDialog("Title", "Content", () =>
            {
                invoked = true;
                return Task.CompletedTask;
            });

            invoked.Should().BeTrue();
        }

        [Fact]
        public async Task GIVEN_ConfirmationRejected_WHEN_ShowConfirmDialogWithTask_THEN_ShouldNotInvokeCallback()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            var invoked = false;

            await _target.ShowConfirmDialog("Title", "Content", () =>
            {
                invoked = true;
                return Task.CompletedTask;
            });

            invoked.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_ConfirmationAccepted_WHEN_ShowConfirmDialogWithAction_THEN_ShouldInvokeCallback()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ConfirmDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.ConfirmDialogOptions))
                .ReturnsAsync(reference);
            var invoked = false;

            await _target.ShowConfirmDialog("Title", "Content", () => invoked = true);

            invoked.Should().BeTrue();
        }

        [Fact]
        public async Task GIVEN_FiltersReturned_WHEN_ShowFilterOptionsDialog_THEN_ShouldReturnFilters()
        {
            var filters = new List<PropertyFilterDefinition<FilterSample>>
            {
                new PropertyFilterDefinition<FilterSample>(nameof(FilterSample.Value), "Equals", "Value")
            };
            var reference = CreateReference(DialogResult.Ok(filters));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<FilterOptionsDialog<FilterSample>>("Filters", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowFilterOptionsDialog(filters);

            result.Should().BeEquivalentTo(filters);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowFilterOptionsDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<FilterOptionsDialog<FilterSample>>("Filters", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowFilterOptionsDialog<FilterSample>(null);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_ValueReturned_WHEN_ShowStringFieldDialog_THEN_ShouldReturnValue()
        {
            var reference = CreateReference(DialogResult.Ok("Value"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<StringFieldDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowStringFieldDialog("Title", "Label", "Value");

            result.Should().Be("Value");
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<StringFieldDialog>(
                    "Title",
                    It.Is<DialogParameters>(parameters => HasStringFieldDialogParameters(parameters, "Label", "Value")),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowStringFieldDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<StringFieldDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowStringFieldDialog("Title", "Label", "Value");

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_CookieReturned_WHEN_ShowCookiePropertiesDialog_THEN_ShouldReturnCookieAndForwardParameters()
        {
            var cookie = new ApplicationCookie("Name", "Domain", "/Path", "Value", 1);
            var reference = CreateReference(DialogResult.Ok(cookie));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CookiePropertiesDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowCookiePropertiesDialog("Title", cookie);

            result.Should().Be(cookie);
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<CookiePropertiesDialog>(
                    "Title",
                    It.Is<DialogParameters>(parameters => HasCookieDialogParameters(parameters, cookie)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowCookiePropertiesDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CookiePropertiesDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowCookiePropertiesDialog("Title", null);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_NonCookieResult_WHEN_ShowCookiePropertiesDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Ok("Value"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<CookiePropertiesDialog>("Title", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowCookiePropertiesDialog("Title", null);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_Data_WHEN_ShowSubMenu_THEN_ShouldForwardParameters()
        {
            var reference = new Mock<IDialogReference>();
            var parent = new UIAction("Name", "Parent", null, Color.Primary, "Href");
            var hashes = new[] { "Hash" };
            var torrents = new Dictionary<string, MudTorrent> { { "Hash", CreateTorrent("Hash", 0F, 0, 0, ShareLimitAction.Default) } };
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SubMenuDialog>("Parent", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference.Object);

            await _target.ShowSubMenu(hashes, parent, torrents, null, [], []);

            Mock.Get(_dialogService).Verify(s => s.ShowAsync<SubMenuDialog>(
                    "Parent",
                    It.Is<DialogParameters>(parameters => HasSubMenuDialogParameters(parameters, parent, hashes, torrents)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_PluginChanges_WHEN_ShowSearchPluginsDialog_THEN_ShouldReturnTrue()
        {
            var reference = CreateReference(DialogResult.Ok(true));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SearchPluginsDialog>("Search plugins", DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowSearchPluginsDialog();

            result.Should().BeTrue();
        }

        [Fact]
        public async Task GIVEN_NoPluginChanges_WHEN_ShowSearchPluginsDialog_THEN_ShouldReturnFalse()
        {
            var reference = CreateReference(DialogResult.Ok(false));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SearchPluginsDialog>("Search plugins", DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowSearchPluginsDialog();

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_NonBooleanResult_WHEN_ShowSearchPluginsDialog_THEN_ShouldReturnFalse()
        {
            var reference = CreateReference(DialogResult.Ok("ignore"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SearchPluginsDialog>("Search plugins", DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowSearchPluginsDialog();

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowSearchPluginsDialog_THEN_ShouldReturnFalse()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<SearchPluginsDialog>("Search plugins", DialogWorkflow.FullScreenDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowSearchPluginsDialog();

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GIVEN_NullItems_WHEN_ShowThemePreviewDialog_THEN_Throws()
        {
            Func<Task> act = async () => await _target.ShowThemePreviewDialog(null!, "ThemeId", ThemePreviewDialogMode.Catalogue, true);

            await act.Should().ThrowAsync<ArgumentNullException>();
        }

        [Fact]
        public async Task GIVEN_EmptyItems_WHEN_ShowThemePreviewDialog_THEN_Throws()
        {
            Func<Task> act = async () => await _target.ShowThemePreviewDialog([], "ThemeId", ThemePreviewDialogMode.Catalogue, true);

            await act.Should().ThrowAsync<ArgumentException>();
        }

        [Fact]
        public async Task GIVEN_Parameters_WHEN_ShowThemePreviewDialog_THEN_ShowsDialogAndReturnsSelectedTheme()
        {
            var reference = CreateReference(DialogResult.Ok("ThemeId"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ThemePreviewDialog>("Theme Preview", It.IsAny<DialogParameters>(), It.IsAny<DialogOptions>()))
                .ReturnsAsync(reference);

            var items =
                new List<ThemePreviewDialogItem>
                {
                    new("ThemeId", "Name", "Bundled", new MudTheme())
                };

            var result = await _target.ShowThemePreviewDialog(
                items,
                "ThemeId",
                ThemePreviewDialogMode.Catalogue,
                true,
                "CurrentThemeId",
                "CurrentSelectionThemeId",
                true);

            result.Should().Be("ThemeId");
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<ThemePreviewDialog>(
                    "Theme Preview",
                    It.Is<DialogParameters>(parameters => HasThemePreviewDialogParameters(
                        parameters,
                        items,
                        "ThemeId",
                        ThemePreviewDialogMode.Catalogue,
                        true,
                        "CurrentThemeId",
                        "CurrentSelectionThemeId",
                        true)),
                    It.Is<DialogOptions>(options => HasThemePreviewDialogOptions(options))),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowThemePreviewDialog_THEN_ReturnsNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<ThemePreviewDialog>("Theme Preview", It.IsAny<DialogParameters>(), It.IsAny<DialogOptions>()))
                .ReturnsAsync(reference);

            var result = await _target.ShowThemePreviewDialog(
                [new ThemePreviewDialogItem("ThemeId", "Name", "Bundled", new MudTheme())],
                "ThemeId",
                ThemePreviewDialogMode.Catalogue,
                true);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_PathBrowserSelection_WHEN_ShowPathBrowserDialog_THEN_ShouldReturnSelectedPath()
        {
            var reference = CreateReference(DialogResult.Ok("C:/Folder"));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<PathBrowserDialog>("Pick", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowPathBrowserDialog("Pick", "C:/", DirectoryContentMode.Files, false);

            result.Should().Be("C:/Folder");
            Mock.Get(_dialogService).Verify(s => s.ShowAsync<PathBrowserDialog>(
                    "Pick",
                    It.Is<DialogParameters>(parameters => HasPathBrowserDialogParameters(parameters, "C:/", DirectoryContentMode.Files, false)),
                    DialogWorkflow.FormDialogOptions),
                Times.Once);
        }

        [Fact]
        public async Task GIVEN_DialogCanceled_WHEN_ShowPathBrowserDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Cancel());
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<PathBrowserDialog>("Pick", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowPathBrowserDialog("Pick", null, DirectoryContentMode.Directories, true);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_NullDialogResult_WHEN_ShowPathBrowserDialog_THEN_ShouldReturnNull()
        {
            var reference = new Mock<IDialogReference>();
            reference.Setup(r => r.Result).ReturnsAsync((DialogResult?)null);
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<PathBrowserDialog>("Pick", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference.Object);

            var result = await _target.ShowPathBrowserDialog("Pick", null, DirectoryContentMode.Directories, true);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_NonStringResult_WHEN_ShowPathBrowserDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Ok(12));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<PathBrowserDialog>("Pick", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowPathBrowserDialog("Pick", null, DirectoryContentMode.Directories, true);

            result.Should().BeNull();
        }

        [Fact]
        public async Task GIVEN_WhitespaceResult_WHEN_ShowPathBrowserDialog_THEN_ShouldReturnNull()
        {
            var reference = CreateReference(DialogResult.Ok(" "));
            Mock.Get(_dialogService)
                .Setup(s => s.ShowAsync<PathBrowserDialog>("Pick", It.IsAny<DialogParameters>(), DialogWorkflow.FormDialogOptions))
                .ReturnsAsync(reference);

            var result = await _target.ShowPathBrowserDialog("Pick", null, DirectoryContentMode.Directories, true);

            result.Should().BeNull();
        }

        private void VerifySnackbar(string message, Severity severity)
        {
            Mock.Get(_snackbarWorkflow).Verify(
                workflow => workflow.ShowMessage(message, severity, It.IsAny<Action<SnackbarOptions>>(), It.IsAny<string?>()),
                Times.Once);
        }

        private void VerifyNoSnackbar()
        {
            Mock.Get(_snackbarWorkflow).Verify(
                workflow => workflow.ShowMessage(It.IsAny<string>(), It.IsAny<Severity>(), It.IsAny<Action<SnackbarOptions>>(), It.IsAny<string?>()),
                Times.Never);
        }

        private static bool HasCategoryPropertiesDialogParameters(DialogParameters parameters, string category, string savePath)
        {
            return HasStringParameter(parameters, nameof(CategoryPropertiesDialog.Category), category)
                   && HasStringParameter(parameters, nameof(CategoryPropertiesDialog.SavePath), savePath);
        }

        private static bool MatchesAddTorrentFileParameters(AddTorrentParams parameters, Stream firstStream, Stream secondStream)
        {
            if (parameters.Torrents == null)
            {
                return false;
            }

            if (parameters.Torrents.Count != 2)
            {
                return false;
            }

            if (!parameters.Torrents.TryGetValue("Name", out var firstTorrentStream) || !ReferenceEquals(firstTorrentStream, firstStream))
            {
                return false;
            }

            if (!parameters.Torrents.TryGetValue("SecondName", out var secondTorrentStream) || !ReferenceEquals(secondTorrentStream, secondStream))
            {
                return false;
            }

            return parameters.AutoTorrentManagement == false
                   && parameters.Category == "Category"
                   && parameters.DownloadLimit == 2
                   && parameters.UploadLimit == 3
                   && parameters.DownloadPath == "DownloadPath"
                   && parameters.UseDownloadPath == true
                   && parameters.SavePath == "SavePath"
                   && parameters.Tags != null
                   && parameters.Tags.SequenceEqual(new[] { "Tags" })
                   && parameters.RatioLimit == 5F
                   && parameters.SeedingTimeLimit == 6
                   && parameters.InactiveSeedingTimeLimit == 4
                   && parameters.ShareLimitAction == ShareLimitAction.Remove
                   && parameters.ContentLayout == TorrentContentLayout.Original
                   && parameters.StopCondition == StopCondition.MetadataReceived
                   && parameters.Stopped == true
                   && parameters.AddToTopOfQueue == true;
        }

        private static bool MatchesDuplicateNameAddTorrentFileParameters(AddTorrentParams parameters)
        {
            return parameters.Torrents != null
                   && parameters.Torrents.Count == 3
                   && parameters.Torrents.ContainsKey("Same.torrent")
                   && parameters.Torrents.ContainsKey("Same (1).torrent")
                   && parameters.Torrents.ContainsKey("Same (2).torrent");
        }

        private static bool HasAddTorrentLinkDialogUrlUnsetParameter(DialogParameters parameters)
        {
            return HasParameter(parameters, nameof(AddTorrentLinkDialog.Url))
                   && parameters[nameof(AddTorrentLinkDialog.Url)] == null;
        }

        private static bool MatchesAddTorrentLinkParameters(AddTorrentParams parameters)
        {
            return parameters.Urls != null
                   && parameters.Urls.SequenceEqual(new[] { "http://one", "http://two" })
                   && parameters.Torrents == null
                   && parameters.AutoTorrentManagement == true
                   && parameters.SavePath == null
                   && parameters.DownloadPath == "DownloadPath"
                   && parameters.UseDownloadPath == true
                   && parameters.Tags != null
                   && parameters.Tags.SequenceEqual(new[] { "Tags" })
                   && parameters.RatioLimit == 5F
                   && parameters.SeedingTimeLimit == 6
                   && parameters.InactiveSeedingTimeLimit == 4
                   && parameters.ShareLimitAction == ShareLimitAction.Remove
                   && parameters.StopCondition == StopCondition.MetadataReceived
                   && parameters.Stopped == false;
        }

        private static bool HasDeleteDialogParameters(DialogParameters parameters, int count, string? torrentName, bool defaultDeleteFiles)
        {
            if (!HasParameter(parameters, nameof(DeleteDialog.Count)))
            {
                return false;
            }

            if (!Equals(parameters[nameof(DeleteDialog.Count)], count))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(DeleteDialog.DefaultDeleteFiles)))
            {
                return false;
            }

            if (!Equals(parameters[nameof(DeleteDialog.DefaultDeleteFiles)], defaultDeleteFiles))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(DeleteDialog.SaveDeleteFilesPreference)))
            {
                return false;
            }

            if (parameters[nameof(DeleteDialog.SaveDeleteFilesPreference)] is not Func<bool, Task>)
            {
                return false;
            }

            var hasTorrentName = HasParameter(parameters, nameof(DeleteDialog.TorrentName));
            if (torrentName == null)
            {
                return hasTorrentName == false;
            }

            return hasTorrentName
                   && string.Equals(parameters[nameof(DeleteDialog.TorrentName)]?.ToString(), torrentName, StringComparison.Ordinal);
        }

        private static bool HasDownloadRateDialogValueFunctions(DialogParameters parameters)
        {
            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.Min))
                || !HasParameter(parameters, nameof(SliderFieldDialog<>.ValueDisplayFunc)))
            {
                return false;
            }

            if (parameters[nameof(SliderFieldDialog<>.Min)] is not 0L)
            {
                return false;
            }

            var display = parameters[nameof(SliderFieldDialog<>.ValueDisplayFunc)] as Func<long, string>;
            if (display == null || display(Limits.NoTransferRateLimit) != "∞" || display(2048) != "2048")
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.ValueTryGetFunc)))
            {
                return false;
            }

            var getter = parameters[nameof(SliderFieldDialog<>.ValueTryGetFunc)] as Func<string, long?>;
            return getter != null
                   && getter("∞") == Limits.NoTransferRateLimit
                   && getter("5") == 5;
        }

        private static bool HasUploadRateDialogValueFunctions(DialogParameters parameters)
        {
            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.Min))
                || !HasParameter(parameters, nameof(SliderFieldDialog<>.ValueDisplayFunc)))
            {
                return false;
            }

            if (parameters[nameof(SliderFieldDialog<>.Min)] is not 0L)
            {
                return false;
            }

            var display = parameters[nameof(SliderFieldDialog<>.ValueDisplayFunc)] as Func<long, string>;
            if (display == null || display(Limits.NoTransferRateLimit) != "∞" || display(1024) != "1024")
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.ValueTryGetFunc)))
            {
                return false;
            }

            var getter = parameters[nameof(SliderFieldDialog<>.ValueTryGetFunc)] as Func<string, long?>;
            return getter != null
                   && getter("∞") == Limits.NoTransferRateLimit
                   && getter("7") == 7;
        }

        private static bool HasGlobalRateDialogParameters(DialogParameters parameters, string label, long max)
        {
            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.Min))
                || !HasParameter(parameters, nameof(SliderFieldDialog<>.Max))
                || !HasParameter(parameters, nameof(SliderFieldDialog<>.Label)))
            {
                return false;
            }

            return parameters[nameof(SliderFieldDialog<>.Min)] is 0L
                   && parameters[nameof(SliderFieldDialog<>.Max)] is long actualMax
                   && actualMax == max
                   && string.Equals(parameters[nameof(SliderFieldDialog<>.Label)]?.ToString(), label, StringComparison.Ordinal)
                   && HasGlobalRateDialogValueFunctions(parameters);
        }

        private static bool HasGlobalRateDialogValueFunctions(DialogParameters parameters)
        {
            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.ValueDisplayFunc)))
            {
                return false;
            }

            var display = parameters[nameof(SliderFieldDialog<>.ValueDisplayFunc)] as Func<long, string>;
            if (display == null || display(0) != "∞" || display(2048) != "2048")
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(SliderFieldDialog<>.ValueTryGetFunc)))
            {
                return false;
            }

            var getter = parameters[nameof(SliderFieldDialog<>.ValueTryGetFunc)] as Func<string, long?>;
            return getter != null
                   && getter("∞") == 0
                   && getter("5") == 5;
        }

        private static bool HasDistinctShareRatioDialogParameters(DialogParameters parameters)
        {
            if (!HasParameter(parameters, nameof(ShareRatioDialog.Value)))
            {
                return false;
            }

            if (parameters[nameof(ShareRatioDialog.Value)] != null)
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ShareRatioDialog.CurrentValue)))
            {
                return false;
            }

            var currentValue = parameters[nameof(ShareRatioDialog.CurrentValue)] as ShareLimitMax;
            return currentValue != null
                   && currentValue.RatioLimit == 2F
                   && currentValue.SeedingTimeLimit == 3
                   && currentValue.InactiveSeedingTimeLimit == 4
                   && currentValue.ShareLimitAction == ShareLimitAction.Stop;
        }

        private static bool HasMatchingShareRatioDialogParameters(DialogParameters parameters)
        {
            return HasParameter(parameters, nameof(ShareRatioDialog.Value))
                   && parameters[nameof(ShareRatioDialog.Value)] is ShareLimitMax;
        }

        private static bool HasStringFieldDialogParameters(DialogParameters parameters, string label, string value)
        {
            return HasStringParameter(parameters, nameof(StringFieldDialog.Label), label)
                   && HasStringParameter(parameters, nameof(StringFieldDialog.Value), value);
        }

        private static bool HasCookieDialogParameters(DialogParameters parameters, ApplicationCookie cookie)
        {
            return HasParameter(parameters, nameof(CookiePropertiesDialog.Cookie))
                   && ReferenceEquals(parameters[nameof(CookiePropertiesDialog.Cookie)], cookie);
        }

        private static bool HasReferenceParameter<T>(DialogParameters parameters, string key, T value)
            where T : class
        {
            return HasParameter(parameters, key)
                   && ReferenceEquals(parameters[key], value);
        }

        private static bool HasSubMenuDialogParameters(DialogParameters parameters, UIAction parent, IEnumerable<string> hashes, IReadOnlyDictionary<string, MudTorrent> torrents)
        {
            if (!HasParameter(parameters, nameof(SubMenuDialog.ParentAction))
                || !ReferenceEquals(parameters[nameof(SubMenuDialog.ParentAction)], parent))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(SubMenuDialog.Hashes)))
            {
                return false;
            }

            var forwardedHashes = parameters[nameof(SubMenuDialog.Hashes)] as IEnumerable<string>;
            if (forwardedHashes == null || !forwardedHashes.SequenceEqual(hashes))
            {
                return false;
            }

            return HasParameter(parameters, nameof(SubMenuDialog.Torrents))
                   && ReferenceEquals(parameters[nameof(SubMenuDialog.Torrents)], torrents);
        }

        private static bool HasThemePreviewDialogParameters(
            DialogParameters parameters,
            IReadOnlyList<ThemePreviewDialogItem> items,
            string selectedThemeId,
            ThemePreviewDialogMode mode,
            bool isDarkMode,
            string? currentThemeId,
            string? currentSelectionThemeId,
            bool canSaveAndApply)
        {
            if (!HasParameter(parameters, nameof(ThemePreviewDialog.Items))
                || !ReferenceEquals(parameters[nameof(ThemePreviewDialog.Items)], items))
            {
                return false;
            }

            if (!HasStringParameter(parameters, nameof(ThemePreviewDialog.SelectedThemeId), selectedThemeId))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ThemePreviewDialog.Mode))
                || !Equals(parameters[nameof(ThemePreviewDialog.Mode)], mode))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ThemePreviewDialog.IsDarkMode))
                || !Equals(parameters[nameof(ThemePreviewDialog.IsDarkMode)], isDarkMode))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ThemePreviewDialog.CurrentThemeId))
                || !Equals(parameters[nameof(ThemePreviewDialog.CurrentThemeId)], currentThemeId))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ThemePreviewDialog.CurrentSelectionThemeId))
                || !Equals(parameters[nameof(ThemePreviewDialog.CurrentSelectionThemeId)], currentSelectionThemeId))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(ThemePreviewDialog.CanSaveAndApply))
                || !Equals(parameters[nameof(ThemePreviewDialog.CanSaveAndApply)], canSaveAndApply))
            {
                return false;
            }

            return true;
        }

        private static bool HasThemePreviewDialogOptions(DialogOptions options)
        {
            return options.FullScreen == false && options.NoHeader == true && options.FullWidth == false;
        }

        private static bool HasPathBrowserDialogParameters(DialogParameters parameters, string initialPath, DirectoryContentMode mode, bool allowFolderSelection)
        {
            if (!HasStringParameter(parameters, nameof(PathBrowserDialog.InitialPath), initialPath))
            {
                return false;
            }

            if (!HasParameter(parameters, nameof(PathBrowserDialog.Mode))
                || !Equals(parameters[nameof(PathBrowserDialog.Mode)], mode))
            {
                return false;
            }

            return HasParameter(parameters, nameof(PathBrowserDialog.AllowFolderSelection))
                   && Equals(parameters[nameof(PathBrowserDialog.AllowFolderSelection)], allowFolderSelection);
        }

        private static bool HasSetLocationDialogParameters(DialogParameters parameters, string? location)
        {
            if (!HasParameter(parameters, nameof(SetLocationDialog.Location)))
            {
                return false;
            }

            var value = parameters[nameof(SetLocationDialog.Location)] as string;
            if (location is null)
            {
                return value is null;
            }

            return string.Equals(value, location, StringComparison.Ordinal);
        }

        private static bool HasStringParameter(DialogParameters parameters, string key, string value)
        {
            return HasParameter(parameters, key)
                   && string.Equals(parameters[key]?.ToString(), value, StringComparison.Ordinal);
        }

        private static bool HasParameter(DialogParameters parameters, string key)
        {
            return parameters.Any(parameter => parameter.Key == key);
        }

        private static IDialogReference CreateReference(DialogResult result)
        {
            var reference = new Mock<IDialogReference>();
            reference.Setup(r => r.Result).ReturnsAsync(result);
            return reference.Object;
        }

        private static TorrentOptions CreateTorrentOptions(bool torrentManagementMode, bool startTorrent)
        {
            var options = new TorrentOptions(
                torrentManagementMode,
                "SavePath",
                "Cookie",
                "RenameTorrent",
                "Category",
                startTorrent,
                true,
                StopCondition.MetadataReceived,
                false,
                TorrentContentLayout.Original,
                true,
                true,
                2,
                3);
            options.DownloadPath = "DownloadPath";
            options.InactiveSeedingTimeLimit = 4;
            options.RatioLimit = 5F;
            options.SeedingTimeLimit = 6;
            options.ShareLimitAction = ShareLimitAction.Remove;
            options.UseDownloadPath = true;
            options.Tags = new[] { "Tags" };
            return options;
        }

        private static MudTorrent CreateTorrent(string hash, float ratioLimit, int seedingTimeLimit, int inactiveSeedingTimeLimit, ShareLimitAction shareLimitAction)
        {
            return new MudTorrent(
                hash,
                addedOn: 0,
                amountLeft: 0,
                automaticTorrentManagement: false,
                availability: 1,
                category: string.Empty,
                completed: 0,
                completionOn: 0,
                contentPath: string.Empty,
                downloadLimit: 0,
                downloadSpeed: 0,
                downloaded: 0,
                downloadedSession: 0,
                estimatedTimeOfArrival: 0,
                firstLastPiecePriority: false,
                forceStart: false,
                infoHashV1: string.Empty,
                infoHashV2: string.Empty,
                lastActivity: 0,
                magnetUri: string.Empty,
                maxRatio: ratioLimit + 1,
                maxSeedingTime: seedingTimeLimit + 1,
                name: hash,
                numberComplete: 0,
                numberIncomplete: 0,
                numberLeeches: 0,
                numberSeeds: 0,
                priority: 0,
                progress: 0,
                ratio: 0,
                ratioLimit,
                savePath: string.Empty,
                seedingTime: 0,
                seedingTimeLimit,
                seenComplete: 0,
                sequentialDownload: false,
                size: 0,
                state: null,
                superSeeding: false,
                tags: Array.Empty<string>(),
                timeActive: 0,
                totalSize: 0,
                tracker: string.Empty,
                trackersCount: 0,
                hasTrackerError: false,
                hasTrackerWarning: false,
                hasOtherAnnounceError: false,
                uploadLimit: 0,
                uploaded: 0,
                uploadedSession: 0,
                uploadSpeed: 0,
                reannounce: 0,
                inactiveSeedingTimeLimit,
                maxInactiveSeedingTime: inactiveSeedingTimeLimit + 1,
                popularity: 0,
                downloadPath: string.Empty,
                rootPath: string.Empty,
                isPrivate: false,
                shareLimitAction,
                comment: string.Empty);
        }

        private static string FormatLocalizerString(string source, object[] arguments)
        {
            if (arguments is null || arguments.Length == 0)
            {
                return source;
            }

            var result = source;
            for (var i = 0; i < arguments.Length; i++)
            {
                var token = $"%{i + 1}";
                var value = arguments[i]?.ToString() ?? string.Empty;
                result = result.Replace(token, value);
            }

            return result;
        }

        private sealed class TrackingStream : MemoryStream
        {
            public bool DisposeAsyncCalled { get; private set; }

            public override ValueTask DisposeAsync()
            {
                DisposeAsyncCalled = true;
                return base.DisposeAsync();
            }
        }

        private sealed class TestNavigationManager : NavigationManager
        {
            public TestNavigationManager()
            {
                Initialize("http://localhost/", "http://localhost/");
            }

            protected override void NavigateToCore(string uri, bool forceLoad)
            {
                Uri = ToAbsoluteUri(uri).ToString();
                NotifyLocationChanged(false);
            }
        }

        private sealed class FilterSample
        {
            public string Value { get; set; } = "Value";
        }
    }
}
