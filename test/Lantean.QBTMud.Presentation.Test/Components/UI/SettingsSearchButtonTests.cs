using AwesomeAssertions;
using Bunit;
using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Components.Dialogs;
using Lantean.QBTMud.Components.UI;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;

namespace Lantean.QBTMud.Presentation.Test.Components.UI
{
    public sealed class SettingsSearchButtonTests : RazorComponentTestBase<SettingsSearchButton>
    {
        [Fact]
        public async Task GIVEN_PreparationInProgress_WHEN_ClickedTwiceAndCanceled_THEN_OnlyOpensOnceAndCanReopen()
        {
            var buildInfo = TestContext.Services.GetRequiredService<IAppBuildInfoService>().GetCurrentBuildInfo();
            var version = Uri.EscapeDataString(buildInfo.Version);
            var module = TestContext.JSInterop.SetupModule($"./_content/Lantean.QBTMud.Presentation/settings-search.module.js?v={version}");
            var initialize = module.SetupVoid("initializeSearchNavigation", _ => true).SetVoidResult();
            var focus = module.Setup<bool>("focusSetting", _ => true).SetResult(true);
            var preparation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var provider = TestContext.Render<MudDialogProvider>();
            var target = TestContext.Render<SettingsSearchButton>(parameters => parameters
                .Add(button => button.Catalog, new SettingsSearchCatalog())
                .Add(button => button.PrepareSearch, () => preparation.Task));
            var button = FindComponentByTestId<MudIconButton>(target, "SettingsSearchButton");

            var first = button.InvokeAsync(() => button.Instance.OnClick.InvokeAsync());
            await button.InvokeAsync(() => button.Instance.OnClick.InvokeAsync());
            provider.FindComponents<SettingsSearchDialog>().Should().BeEmpty();
            preparation.SetResult(true);

            provider.WaitForComponent<SettingsSearchDialog>();
            initialize.Invocations.Should().ContainSingle();
            await CloseDialog(provider);
            await first.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

            var reopened = button.InvokeAsync(() => button.Instance.OnClick.InvokeAsync());
            provider.WaitForComponent<SettingsSearchDialog>();
            await CloseDialog(provider);
            await reopened.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

            initialize.Invocations.Should().HaveCount(2);
            focus.Invocations.Should().BeEmpty();
        }

        [Fact]
        public async Task GIVEN_DisabledSearch_WHEN_Clicked_THEN_DoesNotPrepareOrOpen()
        {
            var prepare = new Mock<Func<Task>>();
            var provider = TestContext.Render<MudDialogProvider>();
            var target = TestContext.Render<SettingsSearchButton>(parameters => parameters
                .Add(button => button.Disabled, true)
                .Add(button => button.Catalog, new SettingsSearchCatalog())
                .Add(button => button.PrepareSearch, prepare.Object));
            var button = FindComponentByTestId<MudIconButton>(target, "SettingsSearchButton");

            await button.InvokeAsync(() => button.Instance.OnClick.InvokeAsync());

            button.Instance.Disabled.Should().BeTrue();
            provider.FindComponents<SettingsSearchDialog>().Should().BeEmpty();
            prepare.Verify(callback => callback(), Times.Never);
        }

        [Fact]
        public async Task GIVEN_SearchWaitingForPreparation_WHEN_ButtonIsDisposed_THEN_DoesNotOpenAfterPreparationCompletes()
        {
            var preparation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var provider = TestContext.Render<MudDialogProvider>();
            var target = TestContext.Render<SettingsSearchButton>(parameters => parameters
                .Add(button => button.Catalog, new SettingsSearchCatalog())
                .Add(button => button.PrepareSearch, () => preparation.Task));
            var button = FindComponentByTestId<MudIconButton>(target, "SettingsSearchButton");

            var open = button.InvokeAsync(() => button.Instance.OnClick.InvokeAsync());
            await target.InvokeAsync(target.Instance.Dispose);
            preparation.SetResult(true);
            await open.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

            provider.FindComponents<SettingsSearchDialog>().Should().BeEmpty();
        }

        private static Task CloseDialog(IRenderedComponent<MudDialogProvider> provider)
        {
            var close = provider.FindComponent<MudDialogContainer>().FindComponent<MudIconButton>();
            return close.InvokeAsync(() => close.Instance.OnClick.InvokeAsync());
        }
    }
}
