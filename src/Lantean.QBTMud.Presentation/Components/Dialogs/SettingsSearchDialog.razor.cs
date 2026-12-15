using Lantean.QBTMud.Application.Services.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;

namespace Lantean.QBTMud.Components.Dialogs
{
    public partial class SettingsSearchDialog
    {
        private IReadOnlyList<SettingsSearchEntry>? _matches;
        private int _activeIndex = -1;
        private bool _scrollActive;
        private bool _focusActive;
        private bool _resetScroll;

        private IReadOnlyList<SettingsSearchEntry> Results => _matches ?? Entries;
        private string ResultsId => GetResultsId(Dialog.Id);
        private string InputId => $"{ResultsId}-input";
        private int? SelectedResult => _activeIndex >= 0 ? Results[_activeIndex].Id : null;
        private string? ActiveResultId => _activeIndex >= 0 ? GetResultId(Results[_activeIndex]) : null;

        [CascadingParameter]
        private IMudDialogInstance Dialog { get; set; } = default!;

        [Inject]
        private ILanguageLocalizer LanguageLocalizer { get; set; } = default!;

        /// <summary>
        /// Gets or sets the available settings for the current page.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<SettingsSearchEntry> Entries { get; set; } = [];

        /// <summary>
        /// Gets or sets the browser module used for keyboard navigation.
        /// </summary>
        [Parameter]
        public IJSObjectReference? SearchModule { get; set; }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (SearchModule is not { } module)
            {
                return;
            }

            if (firstRender)
            {
                await module.InvokeVoidAsync("initializeSearchNavigation", InputId, ResultsId);
            }

            var scrollActive = _scrollActive;
            var resetScroll = _resetScroll;
            _scrollActive = false;
            _resetScroll = false;

            if (scrollActive && ActiveResultId is { } activeId)
            {
                await module.InvokeVoidAsync("revealSearchOption", activeId, _focusActive);
            }
            else if (resetScroll && Results.Count > 0)
            {
                await module.InvokeVoidAsync("revealSearchOption", GetResultId(Results[0]), false);
            }
        }

        private void Search(string? value)
        {
            _activeIndex = -1;
            _resetScroll = true;
            if (string.IsNullOrWhiteSpace(value))
            {
                _matches = null;
                return;
            }

            var query = value.Trim();
            var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            _matches = Entries
                .Where(entry => terms.All(term => entry.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase)))
                .OrderByDescending(entry => entry.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
                .ToArray();
        }

        private void Select(int id)
        {
            Dialog.Close(DialogResult.Ok(id));
        }

        private void OnSearchKeyDown(KeyboardEventArgs args)
        {
            if (args.IsComposing || Results.Count == 0)
            {
                return;
            }

            if (args.Key == "Enter")
            {
                if (!args.Repeat)
                {
                    Select(Results[Math.Max(_activeIndex, 0)].Id);
                }

                return;
            }

            MoveActiveResult(args.Key, _activeIndex, focus: false);
        }

        private void OnListKeyDown(KeyboardEventArgs args)
        {
            if (args.IsComposing || Results.Count == 0)
            {
                return;
            }

            var index = Math.Max(_activeIndex, 0);
            if (args.Key is "Enter" or " ")
            {
                if (!args.Repeat)
                {
                    Select(Results[index].Id);
                }

                return;
            }

            MoveActiveResult(args.Key, index, focus: true);
        }

        private void MoveActiveResult(string key, int index, bool focus)
        {
            switch (key)
            {
                case "ArrowDown":
                    _activeIndex = Math.Min(index + 1, Results.Count - 1);
                    break;
                case "ArrowUp":
                    _activeIndex = index < 0 ? Results.Count - 1 : Math.Max(index - 1, 0);
                    break;
                default:
                    return;
            }

            _scrollActive = true;
            _focusActive = focus;
        }

        private string GetResultId(SettingsSearchEntry entry)
        {
            return $"{ResultsId}-{entry.Id}";
        }

        internal static string GetResultsId(Guid dialogId)
        {
            return $"settings-search-{dialogId:N}";
        }

        private static string FormatLocation(SettingsSearchEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Section))
            {
                return entry.Tab;
            }

            return $"{entry.Tab} · {entry.Section}";
        }
    }
}
