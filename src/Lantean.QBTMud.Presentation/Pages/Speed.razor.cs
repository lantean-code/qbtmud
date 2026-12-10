using Lantean.QBTMud.Application.Services;
using Lantean.QBTMud.Application.Services.Localization;
using Lantean.QBTMud.Core;
using Lantean.QBTMud.Core.Models;
using Lantean.QBTMud.Services;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Charts;

namespace Lantean.QBTMud.Pages
{
    public partial class Speed
    {
        private static readonly IReadOnlyList<(SpeedPeriod Period, string Label)> _periodOptions = new List<(SpeedPeriod Period, string Label)>
        {
            (SpeedPeriod.Min1, "1m"),
            (SpeedPeriod.Min5, "5m"),
            (SpeedPeriod.Min30, "30m"),
            (SpeedPeriod.Hour3, "3h"),
            (SpeedPeriod.Hour6, "6h"),
            (SpeedPeriod.Hour12, "12h"),
            (SpeedPeriod.Hour24, "24h")
        };

        private static readonly string[] _palette = ["#86c43f", "#3299ff"];

        private static readonly Dictionary<SpeedPeriod, TimeSpan> _bucketSizes = new()
        {
            { SpeedPeriod.Min1, TimeSpan.FromSeconds(2) },
            { SpeedPeriod.Min5, TimeSpan.FromSeconds(5) },
            { SpeedPeriod.Min30, TimeSpan.FromSeconds(15) },
            { SpeedPeriod.Hour3, TimeSpan.FromMinutes(1) },
            { SpeedPeriod.Hour6, TimeSpan.FromMinutes(2) },
            { SpeedPeriod.Hour12, TimeSpan.FromMinutes(4) },
            { SpeedPeriod.Hour24, TimeSpan.FromMinutes(8) }
        };

        private static readonly SpeedSeriesBuilder _seriesBuilder = new();

        private static readonly Dictionary<SpeedPeriod, TimeSpan> _labelSpacings = new()
        {
            { SpeedPeriod.Min1, TimeSpan.FromSeconds(10) },
            { SpeedPeriod.Min5, TimeSpan.FromSeconds(30) },
            { SpeedPeriod.Min30, TimeSpan.FromMinutes(5) },
            { SpeedPeriod.Hour3, TimeSpan.FromMinutes(15) },
            { SpeedPeriod.Hour6, TimeSpan.FromMinutes(30) },
            { SpeedPeriod.Hour12, TimeSpan.FromHours(1) },
            { SpeedPeriod.Hour24, TimeSpan.FromHours(2) }
        };

        private static readonly UnitScale _bytesPerSecond = new(1, "B/s");
        private static readonly UnitScale _kibiBytesPerSecond = new(1024, "KiB/s");
        private static readonly UnitScale _mebiBytesPerSecond = new(1024 * 1024, "MiB/s");
        private static readonly UnitScale _gibiBytesPerSecond = new(1024 * 1024 * 1024, "GiB/s");

        private SpeedPeriod _selectedPeriod = SpeedPeriod.Min5;
        private bool _includeDownload = true;
        private bool _includeUpload = true;
        private List<ChartSeries<double>> _series = [];
        private TimeSeriesChartOptions _chartOptions = new();
        private TimeSpan _timeLabelSpacing = TimeSpan.FromMinutes(5);
        private string _lastUpdatedText = string.Empty;
        private UnitScale _currentUnit = _mebiBytesPerSecond;
        private bool _hasRedirectedForDisabledHistory;
        private bool? _isSpeedHistoryEnabled;

        [Inject]
        protected ISpeedHistoryService SpeedHistoryService { get; set; } = default!;

        [Inject]
        protected IAppSettingsService AppSettingsService { get; set; } = default!;

        [Inject]
        protected NavigationManager NavigationManager { get; set; } = default!;

        [Inject]
        protected ILanguageLocalizer LanguageLocalizer { get; set; } = default!;

        [Inject]
        protected ISnackbarWorkflow SnackbarWorkflow { get; set; } = default!;

        [Inject]
        protected IAppSettingsStateService AppSettingsStateService { get; set; } = default!;

        [CascadingParameter]
        public MainData? MainData { get; set; }

        [CascadingParameter(Name = "DrawerOpen")]
        public bool DrawerOpen { get; set; }

        protected override async Task OnInitializedAsync()
        {
            if (!await EnsureSpeedHistoryEnabledAsync())
            {
                return;
            }

            await SpeedHistoryService.InitializeAsync();
            await LoadSeriesAsync();
        }

        protected override async Task OnParametersSetAsync()
        {
            if (!await EnsureSpeedHistoryEnabledAsync())
            {
                return;
            }

            await LoadSeriesAsync();
        }

        protected void NavigateBack()
        {
            NavigationManager.NavigateToHome();
        }

        private async Task OnPeriodChanged(SpeedPeriod period)
        {
            if (_selectedPeriod == period)
            {
                return;
            }

            _selectedPeriod = period;
            await LoadSeriesAsync();
        }

        private async Task ToggleDownload(bool enabled)
        {
            if (_includeDownload == enabled)
            {
                return;
            }

            _includeDownload = enabled;
            await LoadSeriesAsync();
        }

        private async Task ToggleUpload(bool enabled)
        {
            if (_includeUpload == enabled)
            {
                return;
            }

            _includeUpload = enabled;
            await LoadSeriesAsync();
        }

        private async Task LoadSeriesAsync()
        {
            await SpeedHistoryService.InitializeAsync();

            var downloadSamples = SpeedHistoryService.GetSeries(_selectedPeriod, SpeedDirection.Download);
            var uploadSamples = SpeedHistoryService.GetSeries(_selectedPeriod, SpeedDirection.Upload);

            var paletteInfo = BuildChartData(downloadSamples, uploadSamples);

            _chartOptions = new TimeSeriesChartOptions
            {
                ChartPalette = BuildPalette(paletteInfo.DownloadSegmentCount, paletteInfo.UploadSegmentCount, paletteInfo.HasBounds),
                ShowLegend = false,
                XAxisLines = true,
                YAxisToStringFunc = value => FormatBytesPerSecond(value, _currentUnit),
                YAxisTicks = 20,
                MaxNumYAxisTicks = 6,
                LineStrokeWidth = 2,
                TimeLabelSpacing = _timeLabelSpacing,
                TimeLabelFormat = "''",
                TooltipTimeLabelFormat = "HH:mm:ss"
            };

            _lastUpdatedText = SpeedHistoryService.LastUpdatedUtc?.ToLocalTime().ToString("G") ?? Translate("n/a");
        }

        private async Task<bool> EnsureSpeedHistoryEnabledAsync()
        {
            if (_hasRedirectedForDisabledHistory)
            {
                return false;
            }

            if (!_isSpeedHistoryEnabled.HasValue)
            {
                _isSpeedHistoryEnabled = AppSettingsStateService.Current?.SpeedHistoryEnabled;
            }

            if (!_isSpeedHistoryEnabled.HasValue)
            {
                _isSpeedHistoryEnabled = (await AppSettingsService.GetSettingsAsync()).SpeedHistoryEnabled;
            }

            if (_isSpeedHistoryEnabled.Value)
            {
                return true;
            }

            _hasRedirectedForDisabledHistory = true;
            SnackbarWorkflow.ShowTransientMessage(Translate("Speed history is disabled in App Settings."), Severity.Warning);
            NavigationManager.NavigateToHome();
            return false;
        }

        private (int DownloadSegmentCount, int UploadSegmentCount, bool HasBounds) BuildChartData(IReadOnlyList<SpeedPoint> downloadSamples, IReadOnlyList<SpeedPoint> uploadSamples)
        {
            var windowEnd = SpeedHistoryService.LastUpdatedUtc ?? DateTime.UtcNow;
            var windowStart = windowEnd - GetPeriodDuration(_selectedPeriod);
            var bucketSize = _bucketSizes.TryGetValue(_selectedPeriod, out var size) ? size : TimeSpan.FromMinutes(1);
            _timeLabelSpacing = _labelSpacings.TryGetValue(_selectedPeriod, out var spacing) ? spacing : TimeSpan.FromMinutes(1);

            var downloadSegments = _seriesBuilder.BuildSegments(downloadSamples, windowStart, windowEnd, bucketSize);
            var uploadSegments = _seriesBuilder.BuildSegments(uploadSamples, windowStart, windowEnd, bucketSize);
            _currentUnit = SelectUnit(downloadSegments.SelectMany(s => s).ToList(), uploadSegments.SelectMany(s => s).ToList());

            var seriesList = new List<ChartSeries<double>>();
            if (_includeDownload)
            {
                foreach (var segment in downloadSegments)
                {
                    seriesList.Add(new ChartSeries<double>
                    {
                        Name = Translate("Download"),
                        Data = segment
                    });
                }
            }

            if (_includeUpload)
            {
                foreach (var segment in uploadSegments)
                {
                    seriesList.Add(new ChartSeries<double>
                    {
                        Name = Translate("Upload"),
                        Data = segment
                    });
                }
            }

            var hasBounds = false;
            if (seriesList.Count > 0)
            {
                seriesList.Add(new ChartSeries<double>
                {
                    Name = string.Empty,
                    Data = BuildBounds(windowStart, windowEnd)
                });
                hasBounds = true;
            }

            _series = seriesList;
            return (_includeDownload ? downloadSegments.Count : 0, _includeUpload ? uploadSegments.Count : 0, hasBounds);
        }

        private static List<TimeValue<double>> BuildBounds(DateTime windowStart, DateTime windowEnd)
        {
            return new List<TimeValue<double>>
            {
                new(windowStart, 0),
                new(windowEnd, 0)
            };
        }

        private static string[] BuildPalette(int downloadSegmentCount, int uploadSegmentCount, bool hasBounds)
        {
            var palette = new List<string>();

            for (var i = 0; i < downloadSegmentCount; i++)
            {
                palette.Add(_palette[0]);
            }

            for (var i = 0; i < uploadSegmentCount; i++)
            {
                palette.Add(_palette[1]);
            }

            if (hasBounds)
            {
                palette.Add("transparent");
            }

            return palette.ToArray();
        }

        private static UnitScale SelectUnit(IReadOnlyList<TimeValue<double>> downloadSeries, IReadOnlyList<TimeValue<double>> uploadSeries)
        {
            var maxValue = Math.Max(
                downloadSeries.Count > 0 ? downloadSeries.Max(p => p.Value) : 0,
                uploadSeries.Count > 0 ? uploadSeries.Max(p => p.Value) : 0);

            if (maxValue >= _gibiBytesPerSecond.Factor)
            {
                return _gibiBytesPerSecond;
            }

            if (maxValue >= _mebiBytesPerSecond.Factor)
            {
                return _mebiBytesPerSecond;
            }

            if (maxValue >= _kibiBytesPerSecond.Factor)
            {
                return _kibiBytesPerSecond;
            }

            return _bytesPerSecond;
        }

        private string FormatBytesPerSecond(double value, UnitScale unit)
        {
            var scaled = value / unit.Factor;
            var format = scaled >= 100 ? "0" : "0.0";
            return $"{scaled.ToString(format)} {Translate(unit.Label)}";
        }

        private sealed record UnitScale(double Factor, string Label);

        private string Translate(string value)
        {
            return LanguageLocalizer.Translate("AppSpeed", value);
        }

        private static TimeSpan GetPeriodDuration(SpeedPeriod period)
        {
            return period switch
            {
                SpeedPeriod.Min1 => TimeSpan.FromMinutes(1),
                SpeedPeriod.Min5 => TimeSpan.FromMinutes(5),
                SpeedPeriod.Min30 => TimeSpan.FromMinutes(30),
                SpeedPeriod.Hour3 => TimeSpan.FromHours(3),
                SpeedPeriod.Hour6 => TimeSpan.FromHours(6),
                SpeedPeriod.Hour12 => TimeSpan.FromHours(12),
                SpeedPeriod.Hour24 => TimeSpan.FromHours(24),
                _ => TimeSpan.FromMinutes(5)
            };
        }
    }
}
