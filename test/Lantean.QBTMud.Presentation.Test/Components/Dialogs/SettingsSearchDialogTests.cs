using AwesomeAssertions;
using Bunit;
using Lantean.QBTMud.Components.Dialogs;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using MudBlazor.Extensions;

namespace Lantean.QBTMud.Presentation.Test.Components.Dialogs
{
    public sealed class SettingsSearchDialogTests : RazorComponentTestBase<SettingsSearchDialog>
    {
        [Fact]
        public async Task GIVEN_MatchingNamesOnDifferentTabs_WHEN_SearchingAndClicking_THEN_ReturnsTheSelectedField()
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.Entries, new SettingsSearchEntry[]
                    {
                        new() { Id = 4, Name = "Default Save Path", Tab = "Downloads", Section = "Saving Management" },
                        new() { Id = 8, Name = "Save path", Tab = "Behavior", Section = "Log Files" },
                        new() { Id = 9, Name = "Speed limit", Tab = "Speed" }
                    }
                }
            };
            var reference = await TestContext.Services.GetRequiredService<IDialogService>()
                .ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var input = FindComponentByTestId<MudTextField<string>>(target, "SettingsSearchInput");

            await target.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("  SAVE Path "));

            var results = target.FindAll("[role=option]").Where(option => option.TextContent.Contains("Save", StringComparison.Ordinal)).ToArray();
            results.Should().HaveCount(2);
            results[0].TextContent.Should().Contain("Behavior");
            results[1].TextContent.Should().Contain("Downloads");
            await results[1].ClickAsync(new MouseEventArgs());

            (await reference.Result)!.Data.Should().Be(4);
        }

        [Fact]
        public async Task GIVEN_SettingsAcrossTabs_WHEN_QueryChanges_THEN_FiltersAndRestoresTheCompleteList()
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.Entries, new SettingsSearchEntry[]
                    {
                        new() { Id = 4, Name = "Default Save Path", Tab = "Downloads" },
                        new() { Id = 9, Name = "Speed limit", Tab = "Speed" }
                    }
                }
            };
            await TestContext.Services.GetRequiredService<IDialogService>().ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var input = FindComponentByTestId<MudTextField<string>>(target, "SettingsSearchInput");
            GetResultNames(target).Should().Equal("Default Save Path", "Speed limit");

            await target.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("speed"));
            GetResultNames(target).Should().Equal("Speed limit");

            await target.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("Missing"));
            target.Find("[role=status]").TextContent.Should().Be("No matching settings.");

            await target.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(string.Empty));
            target.FindAll("[role=status]").Should().BeEmpty();
            GetResultNames(target).Should().Equal("Default Save Path", "Speed limit");
        }

        [Fact]
        public async Task GIVEN_Results_WHEN_ArrowKeysAndEnterArePressed_THEN_ActivatesTheHighlightedField()
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.Entries, new SettingsSearchEntry[]
                    {
                        new() { Id = 4, Name = "Default Save Path", Tab = "Downloads" },
                        new() { Id = 8, Name = "Add to top of queue", Tab = "Downloads" },
                        new() { Id = 9, Name = "Speed limit", Tab = "Speed" }
                    }
                }
            };
            var reference = await TestContext.Services.GetRequiredService<IDialogService>()
                .ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var input = FindComponentByTestId<MudTextField<string>>(target, "SettingsSearchInput");

            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowDown" }));
            target.Find("[role=option][aria-selected=true]").TextContent.Should().Contain("Default Save Path");

            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowDown" }));
            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowDown" }));
            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowUp" }));
            target.Find("[role=option][aria-selected=true]").TextContent.Should().Contain("Add to top of queue");

            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "Enter", Repeat = true }));
            await target.Find("[data-settings-search-results]").KeyDownAsync(new KeyboardEventArgs { Key = " ", Repeat = true });
            reference.Result!.IsCompleted.Should().BeFalse();

            await target.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "Enter" }));
            (await reference.Result)!.Data.Should().Be(8);
        }

        [Fact]
        public async Task GIVEN_FocusOnAResult_WHEN_UsingArrowKeys_THEN_MovesTheTabStopBetweenResults()
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.Entries, new SettingsSearchEntry[]
                    {
                        new() { Id = 4, Name = "Default Save Path", Tab = "Downloads" },
                        new() { Id = 9, Name = "Speed limit", Tab = "Speed" }
                    }
                }
            };
            await TestContext.Services.GetRequiredService<IDialogService>()
                .ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var first = target.Find("[role=option][tabindex='0']");
            first.TextContent.Should().Contain("Default Save Path");

            var results = target.Find("[data-settings-search-results]");
            await results.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });

            var second = target.Find("[role=option][tabindex='0'][aria-selected=true]");
            second.TextContent.Should().Contain("Speed limit");
            target.FindComponent<MudList<int?>>().Instance.GetState(x => x.SelectedValue).Should().Be(9);
            await results.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp" });

            target.FindAll("[role=option][tabindex='0']").Should().ContainSingle()
                .Which.TextContent.Should().Contain("Default Save Path");
            target.FindComponent<MudList<int?>>().Instance.GetState(x => x.SelectedValue).Should().Be(4);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GIVEN_TextCompositionOrNoMatches_WHEN_UsingNavigationKeys_THEN_IgnoresTheKeys(bool isComposing)
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.Entries, new SettingsSearchEntry[] { new() { Id = 4, Name = "Name" } } }
            };
            var reference = await TestContext.Services.GetRequiredService<IDialogService>()
                .ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var input = FindComponentByTestId<MudTextField<string>>(target, "SettingsSearchInput");
            if (!isComposing)
            {
                await target.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync("Missing"));
            }

            var results = target.Find("[data-settings-search-results]");
            await input.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowDown", IsComposing = isComposing }));
            await results.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown", IsComposing = isComposing });
            await input.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "Enter", IsComposing = isComposing }));
            await results.KeyDownAsync(new KeyboardEventArgs { Key = "Enter", IsComposing = isComposing });

            target.FindComponent<MudList<int?>>().Instance.GetState(x => x.SelectedValue).Should().BeNull();
            reference.Result!.IsCompleted.Should().BeFalse();
        }

        [Theory]
        [InlineData("Enter")]
        [InlineData(" ")]
        public async Task GIVEN_FocusOnAResult_WHEN_MovingAndActivating_THEN_RequestsFocusAndReturnsTheSelectedField(string key)
        {
            var provider = TestContext.Render<MudDialogProvider>();
            var module = TestContext.JSInterop.SetupModule("SettingsSearchModule");
            module.SetupVoid("initializeSearchNavigation", _ => true).SetVoidResult();
            var moduleReference = await TestContext.Services.GetRequiredService<IJSRuntime>()
                .InvokeAsync<IJSObjectReference>("import", "SettingsSearchModule");
            var parameters = new DialogParameters<SettingsSearchDialog>
            {
                { dialog => dialog.SearchModule, moduleReference },
                { dialog => dialog.Entries, new SettingsSearchEntry[]
                    {
                        new() { Id = 4, Name = "Default Save Path" },
                        new() { Id = 9, Name = "Speed limit" }
                    }
                }
            };
            var reference = await TestContext.Services.GetRequiredService<IDialogService>()
                .ShowAsync<SettingsSearchDialog>("Search settings", parameters);
            var target = provider.FindComponent<SettingsSearchDialog>();
            var input = FindComponentByTestId<MudTextField<string>>(target, "SettingsSearchInput");
            var option = target.FindComponents<MudListItem<int?>>().Single(item => item.Instance.Value == 9);
            var id = option.Instance.UserAttributes["id"];
            var scroll = module.SetupVoid("revealSearchOption", id, false).SetVoidResult();
            var focus = module.SetupVoid("revealSearchOption", id, true).SetVoidResult();
            var results = target.Find("[data-settings-search-results]");

            await results.KeyDownAsync(new KeyboardEventArgs { Key = "Tab" });
            await input.InvokeAsync(() => input.Instance.OnKeyDown.InvokeAsync(new KeyboardEventArgs { Key = "ArrowUp" }));
            await results.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
            await results.KeyDownAsync(new KeyboardEventArgs { Key = key });

            (await reference.Result)!.Data.Should().Be(9);
            scroll.Invocations.Should().ContainSingle();
            focus.Invocations.Should().ContainSingle();
        }

        private static IEnumerable<string> GetResultNames(IRenderedComponent<SettingsSearchDialog> target)
        {
            return target.FindComponents<MudListItem<int?>>().Select(result => result.Instance.Text!);
        }
    }
}
