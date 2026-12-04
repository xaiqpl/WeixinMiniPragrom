using Autofac;
using Commons.Shared.Helper;
using Data.Models;
using Data.Repository;
using Data.Repository.Interfaces;
using Data.Repository.Repositorys;
using EnergyVisionUI.Models;
using EnergyVisionUI.UIBase;
using Services.Service.CInterfaces;
using Services.Service.Commons;
using Services.Service.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static OfficeOpenXml.ExcelErrorValue;

namespace EnergyVisionUI.Forms
{
    public partial class TotalDataForm : FrmBase
    {
        public List<ReportInfo> _sensorInfoListAll = new List<ReportInfo>();
        private List<ReportInfo> _sensorInfoList = new List<ReportInfo>();  // 用于显示的数据
        List<TCollectInfo> _tCollectInfoList = new List<TCollectInfo>(); //
        List<int> _sensorIdList = new List<int>();
        ISensorDataService _sensorDataService;
        ITCollectInfoRpt _tCollectInfoRpt;
        int _fullScale = Unity.ResetMaxMeterNum;   // 满量程上限，到该阈值后归零
        float _resetThreshold;
        int _dataType = 0;//0 秒 分钟、2小数， 
        string _dataTypeStr = "秒"; // 用于显示的数据
        string _currentGroupName= "Electric"; // 用于显示的数据
        public TotalDataForm(MainWindows owerForm)
        {
            InitializeComponent();
            Title = "总数据";
            _resetThreshold = 0.7f * _fullScale; // 归零判定阈值：跌幅超过该值判定为量程归零
            OwerForm = owerForm;
            Name = nameof(TotalDataForm);
            dgvOrg.FixMyStyle();
            dgvOrg.ReadOnly = true;
            DgvIni(dgvOrg);
            dtFrom.MaxDate = DateTime.Now;
            dtTo.MaxDate = DateTime.Now;
            dtTo.Value = DateTime.Now.Date;
            dtFrom.Value = DateTime.Now.Date;
        }
        public override void FrmOnLoad()
        {
            rbHour.Checked = true;//优化界面加载速度，查询小时的数据
            _sensorDataService = Unity.Ioc.Resolve<ISensorDataService>();
            _tCollectInfoRpt = Unity.Ioc.Resolve<ITCollectInfoRpt>();
            base.FrmOnLoad();
            if (Unity.HasStart)//数据已经完全加载了
            {
                ShowLoading(true);
                _ = InitSensroList();
            }                  
        }
        private async Task InitSensroList()
        {           
            _sensorInfoListAll.Clear();
            _sensorInfoList.Clear();
            _tCollectInfoList = (await _tCollectInfoRpt.GetAsync(null)).ToList();
            _sensorInfoListAll = DataCenters.ReportInfoDic.Values.Where(r => !r.IsShowOnly).ToList();
            List<string> groupNameList = new List<string>();
            int index = 0;
            if (_sensorInfoListAll.Count < 1)
            {
                ShowLoading(false);
                return;
            }                
            BeginInvokeM(() =>
            {
                try
                {
                    foreach (var item in _sensorInfoListAll.GroupBy(r => r.GroupName))
                    {
                        groupNameList.Add(item.Key);
                        Button btn = new Button();
                        btn.Name = item.Key;
                        btn.Text = item.Key;
                        btn.Location = new System.Drawing.Point(15, 15 + index * 67);
                        btn.Size = new System.Drawing.Size(130, 52);
                        this.pnlBtnList.Controls.Add(btn);
                        btn.Click += ChangeGroupMetuClick;
                        index++;
                    }
                    _sensorInfoList = _sensorInfoListAll.Where(r => r.GroupName == groupNameList[0]).ToList();
                    _currentGroupName = groupNameList[0];
                }
                catch (Exception ex)
                {
                    CLogger.LogError(LogFile.LogException, "", ex);
                }
                _ = StartLoadData(_sensorInfoListAll,$"界面 {_dataTypeStr}");
            });
            //ShowLoading(false);
        }
        private async Task StartLoadData(List<ReportInfo> sensorInfoList,string msg = "")
        {
           await Task.Run(async() =>
            {
                try
                {
                    CLogger.LogInfo(LogFile.LogUI, $"StartLoadData, Type:{_dataType},From:{dtFrom.Value},To:{dtTo.Value.AddDays(1)}"); 
                    Dictionary<string, float> dic = new Dictionary<string, float>();
                    foreach (var item in sensorInfoList)
                    {
                        dic.Clear();
                        foreach (var keyV in item.ParamAlias)
                        {
                            float tempV = 0;
                            if (keyV.Value > 0)
                            {
                                tempV = await GetTotalUseData(keyV.Value, dtFrom.Value.Date, dtTo.Value.AddDays(1).Date);
                            }
                            dic[keyV.Key] = tempV;
                            await Task.Delay(1);
                        }
                        item.SumValue = dic["x"];
                        item.SumValueEnergy = item.GetHistoryEnergyPower(dic);                       
                    }
                }
                catch (Exception ex)
                {
                    CLogger.LogError(LogFile.LogException, ex.Message, ex);
                }
                finally
                {
                    BeginInvokeM(() =>
                    {
                        DisPlayParams();
                        ShowLoading(false);
                        ShowInnerInfo($"{msg} 数据加载完成！");
                    });
                }
            });
           
        }
        private void ChangeGroupMetuClick(object sender, EventArgs e)
        {
            if (sender is Button)
            {
                Button btn = sender as Button;
                if (btn.Name == _currentGroupName) { return; }               
                _currentGroupName = btn.Name;
                dgvOrg.DataSource = null;
                _sensorInfoList = _sensorInfoListAll.Where(r => r.GroupName == btn.Name).ToList();
                DisPlayParams();
            }
        }
        private async Task<float> GetTotalUseData(int svid, DateTime dtFrom, DateTime dtTo)
        {
            var collectInfo = _tCollectInfoList.FirstOrDefault(r => r.Id == svid);
            int type = collectInfo.DataType;
            float valueTotal = 0;
            if (type == 1)
                dtTo = dtTo.AddSeconds(1);
            List<ITSensorData> li=new List<ITSensorData>();
            if (collectInfo.ForeignId == -1)
            {
                var senInfo = DataCenters.AllSensorInfo.Values.FirstOrDefault(r => r.SVID == collectInfo.Id);
                if (dtTo > DateTime.Now)
                {
                    dtTo = DateTime.Now;
                }
                float value = senInfo.GetLastValue();
                int count = 0;
                switch (_dataType)
                {
                    case 0:
                        count = (int)(dtTo - dtFrom).TotalSeconds;
                        break;
                    case 1:
                        count = (int)(dtTo - dtFrom).TotalMinutes;
                        break;
                    default:
                        count = (int)(dtTo - dtFrom).TotalHours;
                        break;
                }
                for (int i = 0; i < count; i++)
                {
                    li.Add(new TSensorData() { SVID = senInfo.SVID, Value = value });
                }
            }
            else
            {
                li = (await _sensorDataService.GetTSensorDatasByTime(svid, _dataType, dtFrom, dtTo)).ToList();
            }           
            if (type == 0)//瞬时值
            {
                if (li.Count > 0)
                {
                    valueTotal = CovertorValue(li.Sum(r => r.Value));
                }
                else
                {
                    valueTotal = 0;
                }
            }
            else//累积量
            {
                if (li.Count > 0)
                {
                    var list= li.OrderBy(r => r.DataTime).ToList();
                    valueTotal = CalcDiffValue(list.Select(r => r.Value).ToList());
                }
                else
                {
                    valueTotal = 0;
                }
            }
            return valueTotal;
        }
        private float CovertorValue(float value)
        {
            switch (_dataType)
            {
                case 0:
                    value = value / 3600;
                    break;
                case 1:
                    value = value / 60;
                    break;
                default:
                    break;
            }
            return value;
        }
        private float CalcDiffValue(List<float> list)
        {          
            if (list.Count < 2)
            {
                return 0f;
            }   
            float totalDiff = 0f;
            // 逐相邻段遍历计算
            for (int i = 1; i < list.Count; i++)
            {
                float prev = list[i - 1];
                float curr = list[i];
                float sectionDiff;
                // 量程归零
                if (prev - curr > _resetThreshold)
                {
                    sectionDiff = curr + _fullScale - prev;//丢失一点
                }
                else
                {                   
                    sectionDiff = curr - prev;                 
                    if (sectionDiff < 0)
                    {
                        sectionDiff = 0f;
                    }
                }
                totalDiff += sectionDiff;
            }
            return totalDiff;
        }
        private void DgvIni(DataGridView dgvItemParams)
        {
            CLogger.LogInfo(LogFile.LogUI, $"DgvIni in");
            dgvItemParams.ColumnCount = 5;
            dgvItemParams.Columns[0].DefaultCellStyle.SelectionBackColor = Color.White;
            dgvItemParams.Columns[0].DefaultCellStyle.SelectionForeColor = Color.Black;
            dgvItemParams.Columns[0].DefaultCellStyle.BackColor = System.Drawing.SystemColors.Control;
            dgvItemParams.Columns[0].DefaultCellStyle.SelectionBackColor = System.Drawing.SystemColors.Control;

            dgvItemParams.Columns[1].DefaultCellStyle.SelectionBackColor = Color.White;
            dgvItemParams.Columns[1].DefaultCellStyle.SelectionForeColor = Color.Black;
            dgvItemParams.Columns[1].DefaultCellStyle.BackColor = System.Drawing.SystemColors.Control;
            dgvItemParams.Columns[1].DefaultCellStyle.SelectionBackColor = System.Drawing.SystemColors.Control;

            dgvItemParams.Columns[0].Name = "SensorName";
            dgvItemParams.Columns[0].HeaderText = "Name";

            dgvItemParams.Columns[1].Name = "Description";
            dgvItemParams.Columns[1].HeaderText = "Description";


            dgvItemParams.Columns[2].Name = "Unit";
            dgvItemParams.Columns[2].HeaderText = "Unit";

            dgvItemParams.Columns[3].Name = "ActualUse";
            dgvItemParams.Columns[3].HeaderText = "ActualUse";

            dgvItemParams.Columns[4].Name = "ElectricEnergy";
            dgvItemParams.Columns[4].HeaderText = "Energy [kWh]";

            int i;
            for (i = 0; i < dgvItemParams.ColumnCount; i++)
            {
                dgvItemParams.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            }    
            DataGridViewColAutoSize(dgvOrg, 2, 10);
        }

        private void DisPlayParams()
        {
            BeginInvokeM(() =>
            {
                dgvOrg.RowCount = 0;
                dgvOrg.RowCount = _sensorInfoList.Count + 1;
                for (int i = 0; i < _sensorInfoList.Count; i++)
                {
                    var item = _sensorInfoList[i];
                    dgvOrg.Rows[i].Cells[0].Value = item.Name;
                    dgvOrg.Rows[i].Cells[1].Value = item.Description;
                    dgvOrg.Rows[i].Cells[2].Value = item.GroupName== "Electric" ? "kWh": "m3";
                    dgvOrg.Rows[i].Cells[3].Value = item.SumValue;
                    dgvOrg.Rows[i].Cells[4].Value = item.SumValueEnergy;
                }
                dgvOrg.Rows[_sensorInfoList.Count].Cells[0].Value = "Total";
                dgvOrg.Rows[_sensorInfoList.Count].Cells[1].Value = "总";
                dgvOrg.Rows[_sensorInfoList.Count].Cells[2].Value = "kWh";
                dgvOrg.Rows[_sensorInfoList.Count].Cells[3].Value = _sensorInfoList.Sum(r => r.SumValue);
                dgvOrg.Rows[_sensorInfoList.Count].Cells[4].Value = _sensorInfoList.Sum(r => r.SumValueEnergy);                
            });
        }

        /// <summary>
        /// 表单自动调整
        /// </summary>
        /// <param name="myDatagrid"></param>
        /// <param name="firstHalf"></param>
        /// <param name="subWidth"></param>
        public void DataGridViewColAutoSize(DataGridView myDatagrid, int halfIndex, int subWidth, int maxColCount = 14)
        {
            int totolWith = myDatagrid.Width;
            int colCount = myDatagrid.ColumnCount;
            int c;
            for (c = 0; c < myDatagrid.ColumnCount; c++)
            {
                if (!myDatagrid.Columns[c].Visible)
                {
                    colCount--;
                }
            }
          
            if (colCount > maxColCount)
            {
                colCount = maxColCount;
            }
            if (colCount == 0)
            {
                return;
            }
            int i, colwigth, colwigth2;
            colwigth = (totolWith) / (colCount * 2) + subWidth;

            myDatagrid.Columns[halfIndex].Width = colwigth;
            colwigth2 = (myDatagrid.Width - colwigth) / (colCount - 1) - subWidth;
            for (i = 0; i < myDatagrid.ColumnCount; i++)
            {
                if(i != halfIndex)
                {
                    myDatagrid.Columns[i].Width = colwigth2;
                }              
            }           
        }

        public override void FrmOnClose()
        {
            base.FrmOnClose();
        }
        /// <summary>
        /// 查询数据
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void btnQuery_Click(object sender, EventArgs e)
        {
            CLogger.Info(LogFile.LogUI, "btnQuery_Click in");
            if (dtFrom.Value > dtTo.Value)
            {
                errorProvider1.SetError(btnQuery, "开始日期不能大于结束日期");
                return;
            }
            if ((dtTo.Value - dtFrom.Value).TotalDays > 31)
            {
                errorProvider1.SetError(btnQuery, "最大31天的数据");
                return;
            }
            ShowLoading(true);
            _ = StartLoadData(_sensorInfoList, _dataTypeStr);
        }

        private void dtFrom_ValueChanged(object sender, EventArgs e)
        {
            errorProvider1.Clear();
        }

        private void dtTo_ValueChanged(object sender, EventArgs e)
        {
            errorProvider1.Clear();
        }

        private void rbSec_CheckedChanged(object sender, EventArgs e)
        {
            if (sender is RadioButton)
            {
                var rb = sender as RadioButton;
                if (!rb.Checked) { return; }
                switch (rb.Name)
                {
                    case "rbSec":
                        _dataTypeStr= "秒";  // 用于显示的数据
                        _dataType = 0;
                        break;
                    case "rbMin":
                        _dataTypeStr = "分";  // 用于显示的数据
                        _dataType = 1;
                        break;
                    case "rbHour":
                        _dataTypeStr = "小时";  // 用于显示的数据
                        _dataType = 2;
                        break;
                }
            }
        }
    }
}
