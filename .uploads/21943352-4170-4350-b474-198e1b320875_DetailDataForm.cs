using Autofac;
using Commons.Shared.Helper;
using Data.Models;
using Data.Repository;
using Data.Repository.Interfaces;
using Data.Repository.Repositorys;
using EnergyVisionUI.Models;
using EnergyVisionUI.UIBase;
using Services.Service.Commons;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using XToolKit.UControlsF;

namespace EnergyVisionUI.Forms
{
    public partial class DetailDataForm : FrmBase
    {
        public Dictionary<int, RealPowerItem> _realPowerItems = new Dictionary<int, RealPowerItem>(); // 保存实时功率数据
        List<int> _sensorIdList = new List<int>();
        public ITEnergyInfoRpt _tReportInfoRpt;
        //定时器，定时刷新界面值
        private System.Threading.Timer _uiTimer;
        IContainer Ioc;
        private volatile bool _isDisposed = false; // 多线程可见的释放标记
        private CancellationTokenSource _cts;      // 用于取消异步查询
        int _itemWidth = 200;
        int _itemHeight = 100;
        int _rowCount = 5;
        int dx = 15;
        public DetailDataForm()
        {
            InitializeComponent();
            Title = "详细数据";
            Name = nameof(DetailDataForm);
            pnlMain.AutoScroll = true;
        }
        public DetailDataForm(MainWindows owerForm)
        {
            InitializeComponent();
            Title = "详细数据";
            OwerForm = owerForm;
            Name = nameof(DetailDataForm);
            _tReportInfoRpt = Unity.Ioc.Resolve<ITEnergyInfoRpt>();
        }

        public override void FrmOnLoad()
        {
            CLogger.LogInfo(LogFile.LogUI, "DetailDataForm_Load");
            base.FrmOnLoad();
            int width = this.pnlMain.Width - dx * 2;
            _rowCount = width / (_itemWidth + dx);
            _rowCount = _rowCount > 0 ? _rowCount : 1;
            Ioc = Unity.Ioc;
            _isDisposed = false;
            _cts = new CancellationTokenSource();
            InitSensroList();
        }

        private void InitSensroList()
        {
            ShowLoading(true);
            Task.Run(async() =>
            {
                try
                {
                    _realPowerItems.Clear();
                    _sensorIdList.Clear();
                    var li = _tReportInfoRpt.Get();
                    int index = 0;
                    foreach (var item in li)
                    {
                        _sensorIdList.Add(item.Id);
                        InitShow(item, index);//同步加载，丝滑
                        index++;
                        await Task.Delay(1); //释放
                    }
                }
                catch (Exception ex)
                {
                    CLogger.Error(LogFile.LogException, "DetailDataForm_InitSensroList", ex);
                }
                finally
                {
                    await RunAndWaitStartOk();
                }
            });
        }
        private async Task RunAndWaitStartOk()
        {
            int count = 0;
            while (count < 2)//等10S，防止后台没加载完成
            {
                if (Unity.HasStart)
                {
                    count = 100;
                    break;
                }
                else
                {
                    count++;
                    await Task.Delay(1000);
                }              
            }
            _uiTimer = new System.Threading.Timer(UiTimer_Tick, null, 2000, 0);
            ShowLoading(false);
        }
        private void InitShow(TEnergyInfo energyInfo, int index)
        {
            InvokeM(() =>
            {
                int rowIndex = (index) / _rowCount;
                int colIndex = index % _rowCount;
                RealPowerItem realPowerItem = new RealPowerItem();
                realPowerItem.SensorID = energyInfo.Id;
                realPowerItem.SensorName = energyInfo.Description;
                realPowerItem.PowerValue = "0";
                realPowerItem.Unit = energyInfo.Unit;
                realPowerItem.Location = new System.Drawing.Point(dx + (_itemWidth + dx) * colIndex, dx + (_itemHeight + dx) * rowIndex);
                realPowerItem.Width = _itemWidth;
                realPowerItem.Height = _itemHeight;
                this.pnlMain.Controls.Add(realPowerItem);  // 添加到主窗体中
                realPowerItem.BringToFront(); // 窗体置顶
                _realPowerItems.Add(energyInfo.Id, realPowerItem);
            });
        }
        private void UiTimer_Tick(object sender)
        {
            if (_isDisposed) return;
            _ = TickQueryAsync(); // 抛火异步，不要await，单独捕获异常     
        }

        private async Task TickQueryAsync()
        {
            try
            {
                var tempLi = await DataCenters.GetLastValuePower(_sensorIdList);
                // UI更新前双重校验：页面未释放、句柄已创建
                if (!_isDisposed && this.IsHandleCreated)
                {
                    BeginInvokeM(() =>
                    {
                        // UI线程内再校验一次，规避消息队列延迟导致的释放
                        if (_isDisposed || this.IsDisposed) return;
                        foreach (var item in tempLi)
                        {
                            if (_realPowerItems.ContainsKey(item.Svid))
                            {
                                _realPowerItems[item.Svid].PowerValue = item.Value.ToString();
                            }
                        }
                    });
                }
            }
            catch (OperationCanceledException)
            {
                // 取消属于正常流程，不打错误日志
            }
            catch (Exception ex)
            {
                CLogger.Error(LogFile.LogException, "tick", ex);
            }
            finally
            {
                if (!_isDisposed && _uiTimer != null)
                {
                    _uiTimer.Change(1000, Timeout.Infinite);
                }
            }
        }

        public override void FrmOnClose()
        {
            base.FrmOnClose();
            _isDisposed = true;
            if (_uiTimer != null)
            {
                _uiTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _uiTimer.Dispose();
                _uiTimer = null;
            }
            CLogger.LogInfo(LogFile.LogUI, "FrmOnClose");
        }
    }
}
