using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using VM.Start.Vision;

namespace VM.Start.Views.Dashboard
{
    /// <summary>
    /// 视觉统计看板 ViewModel：读取 GP 数据库 vision_run_records，
    /// 汇总总周期 / OK / NG / 良率 / 平均节拍。数据由 VisionBridge 每个流程周期写入。
    /// 文案经 VisionBridge → GP ILanguageService（8 语种），语言切换跟随平台。
    /// </summary>
    public class VisionDashboardViewModel : INotifyPropertyChanged
    {
        /// <summary>
        /// 工作台顶部统计条用的共享实例。
        /// 看板页仍用 DI 注入的独立实例（页面逻辑不变），两者绑定同一组属性、同一套刷新逻辑。
        /// </summary>
        public static VisionDashboardViewModel Shared { get; } = new VisionDashboardViewModel();

        public event PropertyChangedEventHandler? PropertyChanged;

        private string _Title = "视觉统计看板";
        public string Title { get => _Title; set { _Title = value; Raise(); } }

        private string _RefreshText = "刷新";
        public string RefreshText { get => _RefreshText; set { _RefreshText = value; Raise(); } }

        private string _TotalText = "总周期";
        public string TotalText { get => _TotalText; set { _TotalText = value; Raise(); } }

        private string _OkText = "OK";
        public string OkText { get => _OkText; set { _OkText = value; Raise(); } }

        private string _NgText = "NG";
        public string NgText { get => _NgText; set { _NgText = value; Raise(); } }

        private string _YieldText = "良率";
        public string YieldText { get => _YieldText; set { _YieldText = value; Raise(); } }

        private string _AvgTimeText = "平均节拍";
        public string AvgTimeText { get => _AvgTimeText; set { _AvgTimeText = value; Raise(); } }

        private string _EmptyText = "暂无运行记录，运行视觉方案后此处将显示每个流程周期的 OK/NG 统计。";
        public string EmptyText { get => _EmptyText; set { _EmptyText = value; Raise(); } }

        private string _TotalCount = "0";
        public string TotalCount { get => _TotalCount; set { _TotalCount = value; Raise(); } }

        private string _OkCount = "0";
        public string OkCount { get => _OkCount; set { _OkCount = value; Raise(); } }

        private string _NgCount = "0";
        public string NgCount { get => _NgCount; set { _NgCount = value; Raise(); } }

        private string _YieldPercent = "0%";
        public string YieldPercent { get => _YieldPercent; set { _YieldPercent = value; Raise(); } }

        private string _AvgElapsed = "0 ms";
        public string AvgElapsed { get => _AvgElapsed; set { _AvgElapsed = value; Raise(); } }

        private string _HeaderTime = "时间";
        public string HeaderTime { get => _HeaderTime; set { _HeaderTime = value; Raise(); } }

        private string _HeaderProject = "流程";
        public string HeaderProject { get => _HeaderProject; set { _HeaderProject = value; Raise(); } }

        private string _HeaderResult = "结果";
        public string HeaderResult { get => _HeaderResult; set { _HeaderResult = value; Raise(); } }

        private string _HeaderElapsed = "节拍(ms)";
        public string HeaderElapsed { get => _HeaderElapsed; set { _HeaderElapsed = value; Raise(); } }

        private string _HeaderModules = "模块数";
        public string HeaderModules { get => _HeaderModules; set { _HeaderModules = value; Raise(); } }

        private string _HeaderFailed = "失败模块";
        public string HeaderFailed { get => _HeaderFailed; set { _HeaderFailed = value; Raise(); } }

        private Visibility _EmptyVisibility = Visibility.Visible;
        public Visibility EmptyVisibility { get => _EmptyVisibility; set { _EmptyVisibility = value; Raise(); } }

        public ObservableCollection<VisionRunRecord> Records { get; } = new();

        private System.Windows.Input.ICommand? _RefreshCommand;
        public System.Windows.Input.ICommand RefreshCommand
            => _RefreshCommand ??= new VM.Start.Common.Helper.CommandBase(_ => _ = RefreshAsync());

        public VisionDashboardViewModel()
        {
            _ = RefreshAsync();
            ApplyLanguage();

            EnsureSubscribed();
        }

        private VisionBridge? _subscribedBridge;

        /// <summary>
        /// 确保统计条/看板已接到 VisionBridge 的通知（幂等，Bridge 重建后自动改挂）。
        /// <para>
        /// 不能只在构造函数里订阅：DockView 在 VisionHostRuntime.Initialize() 中就被构造，
        /// 那时 VisionBridge 还没实例化（Current == null），订阅会被永久跳过 ——
        /// 检测照常落库、统计却一直是 0。Bridge.Start() 之后必须再调一次。
        /// </para>
        /// </summary>
        public void EnsureSubscribed()
        {
            var bridge = VisionBridge.Current;
            if (bridge is null || ReferenceEquals(_subscribedBridge, bridge)) return;

            if (_subscribedBridge is not null)
            {
                VisionBridge.RunRecordAdded -= OnRecordAdded;
                VisionBridge.LanguageChangedForUi -= OnLanguageChanged;
            }
            VisionBridge.RunRecordAdded += OnRecordAdded;
            VisionBridge.LanguageChangedForUi += OnLanguageChanged;
            _subscribedBridge = bridge;
        }

        private DateTime _lastRefresh = DateTime.MinValue;
        private void OnRecordAdded()
        {
            if ((DateTime.Now - _lastRefresh).TotalMilliseconds < 500) return;
            _lastRefresh = DateTime.Now;
            Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = RefreshAsync()));
        }

        private void OnLanguageChanged()
        {
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                ApplyLanguage();
                _ = RefreshAsync();
            }));
        }

        /// <summary>按 GP 当前语言刷新全部文案。键在 GP 语言包（Strings.*.resx）的 Vision.* 节。</summary>
        private void ApplyLanguage()
        {
            Title = L("Vision.Dashboard.Title", "视觉统计看板");
            RefreshText = L("Vision.Dashboard.Refresh", "刷新");
            TotalText = L("Vision.Dashboard.Total", "总周期");
            OkText = L("Vision.Dashboard.Ok", "OK");
            NgText = L("Vision.Dashboard.Ng", "NG");
            YieldText = L("Vision.Dashboard.Yield", "良率");
            AvgTimeText = L("Vision.Dashboard.AvgTime", "平均节拍");
            EmptyText = L("Vision.Dashboard.NoData", "暂无运行记录，运行视觉方案后此处将显示每个流程周期的 OK/NG 统计。");
            HeaderTime = L("Vision.Dashboard.HeaderTime", "时间");
            HeaderProject = L("Vision.Dashboard.HeaderProject", "流程");
            HeaderResult = L("Vision.Dashboard.HeaderResult", "结果");
            HeaderElapsed = L("Vision.Dashboard.HeaderElapsed", "节拍(ms)");
            HeaderModules = L("Vision.Dashboard.HeaderModules", "模块数");
            HeaderFailed = L("Vision.Dashboard.HeaderFailed", "失败模块");
        }

        private static string L(string key, string fallback)
        {
            try
            {
                var value = VisionBridge.GetString(key);
                return string.IsNullOrEmpty(value) ? fallback : value;
            }
            catch
            {
                return fallback;
            }
        }

        public Task RefreshAsync()
        {
            EnsureSubscribed();
            return Task.Run(() =>
            {
                var bridge = VisionBridge.Current;
                var records = bridge?.QueryRecentRecords(500) ?? new System.Collections.Generic.List<VisionRunRecord>();
                records.Reverse(); // 时间正序展示

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    Records.Clear();
                    foreach (var r in records) Records.Add(r);

                    TotalCount = records.Count.ToString();
                    var ok = records.Count(r => r.IsOk);
                    var ng = records.Count - ok;
                    OkCount = ok.ToString();
                    NgCount = ng.ToString();
                    YieldPercent = records.Count == 0 ? "0%" : (ok * 100.0 / records.Count).ToString("0.0") + "%";
                    AvgElapsed = records.Count == 0
                        ? "0 ms"
                        : Math.Round(records.Average(r => (double)r.ElapsedMs)).ToString() + " ms";
                    EmptyVisibility = records.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                });
            });
        }

        private void Raise([System.Runtime.CompilerServices.CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
