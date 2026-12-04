using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using EnergyVision.ViewModels;
using EnergyVision.Views;

namespace EnergyVision;

public partial class MainWindow : Window
{
    private readonly DashboardViewModel _viewModel;
    private readonly DashboardView _dashboardView;
    private readonly TotalDataView _totalDataView;
    private readonly DetailDataView _detailDataView;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new DashboardViewModel();
        DataContext = _viewModel;

        _dashboardView = new DashboardView { DataContext = _viewModel };
        _totalDataView = new TotalDataView { DataContext = _viewModel };
        _detailDataView = new DetailDataView { DataContext = _viewModel };

        Navigate("dashboard");
        NavDashboard.IsChecked = true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TryEnableDarkTitleBar();
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentHost is null || _dashboardView is null)
        {
            return;
        }

        var tag = (sender as FrameworkElement)?.Tag as string ?? "dashboard";
        Navigate(tag);
    }

    private void Navigate(string tag)
    {
        switch (tag)
        {
            case "total":
                ContentHost.Content = _totalDataView;
                PageTitle.Text = "累计数据";
                PageSubtitle.Text = "累计能耗统计 · 分项成本构成 · 月度趋势";
                break;
            case "detail":
                ContentHost.Content = _detailDataView;
                PageTitle.Text = "实时数据";
                PageSubtitle.Text = "实时能耗读数 · 分项波动 · 昨日同期对比";
                break;
            default:
                ContentHost.Content = _dashboardView;
                PageTitle.Text = "总览看板";
                PageSubtitle.Text = "实时能耗监控 · 同比分析与智能预测";
                break;
        }
    }

    private void TryEnableDarkTitleBar()
    {
        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            int enabled = 1;
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
            }
        }
        catch
        {
            // 非 Windows 10/11 环境忽略即可。
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
