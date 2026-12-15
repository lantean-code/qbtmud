using Bunit;
using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Components.UI;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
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
