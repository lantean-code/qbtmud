using AwesomeAssertions;
using Bunit;
using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Components.UI;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;
using Moq;
using MudBlazor;
using AppSettingsModel = Lantean.QBTMud.Core.Models.AppSettings;

namespace Lantean.QBTMud.Presentation.Test.Components.UI
{
    public sealed class TorrentFileDropTests : RazorComponentTestBase<TorrentFileDrop>
    {
        private readonly IDialogWorkflow _dialogWorkflow = Mock.Of<IDialogWorkflow>();
        private readonly ISnackbarWorkflow _snackbarWorkflow = Mock.Of<ISnackbarWorkflow>();

        public TorrentFileDropTests()
        {
            TestContext.Services.AddSingleton(_dialogWorkflow);
            TestContext.Services.AddSingleton(_snackbarWorkflow);
        }

        [Fact]
        public void GIVEN_UnsupportedFile_WHEN_Dropped_THEN_WarnsWithoutAddingIt()
        {
            var target = TestContext.Render<TorrentFileDrop>();

            target.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("Content", "Name.txt"));

            VerifyUnsupportedFileWarning();
            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GIVEN_UnsupportedAndTorrentFiles_WHEN_Dropped_THEN_WarnsAndAddsOnlyTheTorrent(bool quickAdd)
        {
            TestContext.Services.GetRequiredService<IAppSettingsStateService>().SetSettings(new AppSettingsModel { QuickAddDroppedTorrents = quickAdd });
            var target = TestContext.Render<TorrentFileDrop>();

            target.FindComponent<InputFile>().UploadFiles(
                InputFileContent.CreateFromText("Content", "Name.txt"),
                InputFileContent.CreateFromText("Content", "Name.TORRENT"));

            VerifyUnsupportedFileWarning();
            if (quickAdd)
            {
                Mock.Get(_dialogWorkflow).Verify(workflow => workflow.AddTorrentFilesWithDefaults(
                    It.Is<IReadOnlyList<IBrowserFile>>(files => ContainsOnlyTorrent(files))), Times.Once);
            }
            else
            {
                Mock.Get(_dialogWorkflow).Verify(workflow => workflow.InvokeAddTorrentFileDialog(
                    It.Is<IReadOnlyList<IBrowserFile>>(files => ContainsOnlyTorrent(files))), Times.Once);
            }

            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GIVEN_EmptyFileSelection_WHEN_Dropped_THEN_DoesNotWarnOrAddFiles()
        {
            var target = TestContext.Render<TorrentFileDrop>();
            var input = target.FindComponent<InputFile>();

            await input.InvokeAsync(() => input.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));

            Mock.Get(_snackbarWorkflow).VerifyNoOtherCalls();
            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GIVEN_TooManyTorrentFiles_WHEN_Dropped_THEN_WarnsWithoutAddingFiles(bool quickAdd)
        {
            var version = Uri.EscapeDataString(TestContext.Services.GetRequiredService<IAppBuildInfoService>().GetCurrentBuildInfo().Version);
            var module = TestContext.JSInterop.SetupModule($"./_content/Lantean.QBTMud.Presentation/torrent-file-drop.module.js?v={version}");
            var binding = module.SetupModule("initialize", _ => true);
            var reset = binding.SetupVoid("reset").SetVoidResult();
            TestContext.Services.GetRequiredService<IAppSettingsStateService>().SetSettings(new AppSettingsModel { QuickAddDroppedTorrents = quickAdd });
            var target = TestContext.Render<TorrentFileDrop>();
            var files = Enumerable.Range(1, AddTorrentFileDialog.MaximumFileCount + 1)
                .Select(number => InputFileContent.CreateFromText("Content", $"Name{number}.torrent"))
                .ToArray();

            target.FindComponent<InputFile>().UploadFiles(files);

            Mock.Get(_snackbarWorkflow).Verify(workflow => workflow.ShowMessage(
                $"Drop up to {AddTorrentFileDialog.MaximumFileCount} torrent files at a time.", Severity.Warning, null, null), Times.Once);
            reset.Invocations.Should().ContainSingle();
            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GIVEN_ModuleImportInProgress_WHEN_Disposed_THEN_ReleasesTheModuleAndIgnoresALateDrop()
        {
            var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            var runtime = new Mock<IJSRuntime>();
            runtime.Setup(service => service.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>()))
                .Returns(new ValueTask<IJSObjectReference>(import.Task));
            var module = new Mock<IJSObjectReference>();
            TestContext.Services.RemoveAll<IJSRuntime>();
            TestContext.Services.AddSingleton(runtime.Object);
            var target = TestContext.Render<TorrentFileDrop>();
            var input = target.FindComponent<InputFile>();
            runtime.Verify(service => service.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>()), Times.Once);

            ValueTask disposal = default;
            await target.InvokeAsync(() =>
            {
                disposal = target.Instance.DisposeAsync();
            });
            import.SetResult(module.Object);
            await disposal.AsTask().WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
            await input.InvokeAsync(() => input.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([Mock.Of<IBrowserFile>()])));

            module.Verify(reference => reference.DisposeAsync(), Times.Once);
            module.Verify(reference => reference.InvokeAsync<IJSObjectReference>("initialize", It.IsAny<object?[]?>()), Times.Never);
            Mock.Get(_snackbarWorkflow).VerifyNoOtherCalls();
            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GIVEN_SettingsUnavailable_WHEN_DisposedWhileOpeningAddDialog_THEN_UsesTheDialogAndDoesNotResetTheDisposedBinding()
        {
            TestContext.Services.RemoveAll<IAppSettingsStateService>();
            TestContext.Services.AddSingleton(Mock.Of<IAppSettingsStateService>());
            var version = Uri.EscapeDataString(TestContext.Services.GetRequiredService<IAppBuildInfoService>().GetCurrentBuildInfo().Version);
            var module = TestContext.JSInterop.SetupModule($"./_content/Lantean.QBTMud.Presentation/torrent-file-drop.module.js?v={version}");
            var binding = module.SetupModule("initialize", _ => true);
            var reset = binding.SetupVoid("reset").SetVoidResult();
            var dispose = binding.SetupVoid("dispose").SetVoidResult();
            var confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock.Get(_dialogWorkflow).Setup(workflow => workflow.InvokeAddTorrentFileDialog(
                It.IsAny<IReadOnlyList<IBrowserFile>>())).Returns(confirmation.Task);
            var file = new Mock<IBrowserFile>();
            file.Setup(item => item.Name).Returns("Name.torrent");
            var target = TestContext.Render<TorrentFileDrop>();
            var input = target.FindComponent<InputFile>();

            var drop = input.InvokeAsync(() => input.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file.Object])));
            await target.InvokeAsync(() => target.Instance.DisposeAsync().AsTask());
            confirmation.SetResult(true);
            await drop.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

            Mock.Get(_dialogWorkflow).Verify(workflow => workflow.InvokeAddTorrentFileDialog(
                It.Is<IReadOnlyList<IBrowserFile>>(files => files.Count == 1 && files[0] == file.Object)), Times.Once);
            Mock.Get(_dialogWorkflow).VerifyNoOtherCalls();
            dispose.Invocations.Should().ContainSingle();
            reset.Invocations.Should().BeEmpty();
        }

        private void VerifyUnsupportedFileWarning()
        {
            Mock.Get(_snackbarWorkflow).Verify(workflow => workflow.ShowMessage(
                "Only .torrent files can be added.", Severity.Warning, null, null), Times.Once);
        }

        private static bool ContainsOnlyTorrent(IReadOnlyList<IBrowserFile> files)
        {
            return files.Count == 1 && files[0].Name == "Name.TORRENT";
        }
    }
}
