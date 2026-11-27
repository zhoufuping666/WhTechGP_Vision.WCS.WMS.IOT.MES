using EventMgrLib;
using Plugin.StartLaser.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VM.Start.Attributes;
using VM.Start.Common;
using VM.Start.Common.Enums;
using VM.Start.Common.Helper;
using VM.Start.Common.Provide;
using VM.Start.Communacation;
using VM.Start.Core;
using VM.Start.Events;
using VM.Start.Models;
using VM.Start.ViewModels;
using WhTechGP.Core.Simulation;

namespace Plugin.StartLaser.ViewModels
{
    #region enum
    public enum eLinkCommand
    {
        offSetX,
        offSetY,
        offSetR
    }
    #endregion

    [Category("激光工具")]
    [DisplayName("触发激光")]
    [ModuleImageName("Delay")]
    [Serializable]
    public class StartLaserViewModel : ModuleBase
    {
        public override bool ExeModule()
        {
            Stopwatch.Restart();
            try
            {
                if (SelectedLaserModel == null)
                {
                    ChangeModuleRunStatus(eRunStatus.NG);
                    return false;
                }

                // 仿真状态与设备类型必须匹配。激光是接口不是基类，没有相机 CameraBase / 轴卡 MotionBase
                // 那样的基类兜底，所以在这个「唯一出光出口」再校验一次：
                // 仿真开着却驱动真实激光器 = 真机会真的出光；仿真关着却用虚拟激光器 = 假装打过了。
                // 两种情况都必须拦住并返回 false —— 否则流程会继续走「等待激光结束」，白等一个超时。
                if (!CheckSimulationMatch(SelectedLaserModel))
                {
                    ChangeModuleRunStatus(eRunStatus.NG);
                    return false;
                }

                double x = double.Parse(OffsetX.Value.ToString());
                double y = double.Parse(OffsetY.Value.ToString());
                double r = double.Parse(OffsetR.Value.ToString());
                bool ret = false;
                if (OffsetX.Text.StartsWith("&"))
                {
                    x = double.Parse(Prj.GetParamByName(OffsetX.Text).Value.ToString());
                }
                if (OffsetY.Text.StartsWith("&"))
                {
                    y = double.Parse(Prj.GetParamByName(OffsetY.Text).Value.ToString());
                }
                if (OffsetR.Text.StartsWith("&"))
                {
                    r = double.Parse(Prj.GetParamByName(OffsetR.Text).Value.ToString());
                }

                ret = SelectedLaserModel.StartMarkExt(x, y, r);

                if (ret)
                {
                    Logger.AddLog($"开始激光,激光补偿：{x}，{y}，{r}");
                }
                else
                {
                    Logger.AddLog(
                        $"开始激光失败（激光器未出光）,激光补偿：{x}，{y}，{r}。请检查设备连接与仿真开关。",
                        eMsgType.Warn);
                }
                ChangeModuleRunStatus(ret ? eRunStatus.OK : eRunStatus.NG);

                // 原来是无条件 return true：打标没起来，流程照样往下走，
                // 下一个「等待激光结束」必然等不到 MarkEnd —— 这是激光链路卡死的源头。
                return ret;
            }
            catch (Exception ex)
            {
                ChangeModuleRunStatus(eRunStatus.NG);
                Logger.GetExceptionMsg(ex);
                return false;
            }
        }

        /// <summary>
        /// 校验「仿真开关」与「设备类型」是否匹配，任一不匹配返回 false（调用方据此中止流程）。
        /// </summary>
        private static bool CheckSimulationMatch(ILaserDevice laser)
        {
            if (laser == null)
                return false;

            if (SimulationRuntime.IsEnabled && !laser.IsSimulationDevice)
            {
                Logger.AddLog(
                    $"全局仿真已开启，已阻止驱动真实激光器「{laser.LaserName}」。请关闭仿真，或改用虚拟激光器。",
                    eMsgType.Warn);
                return false;
            }

            if (!SimulationRuntime.IsEnabled && laser.IsSimulationDevice)
            {
                Logger.AddLog(
                    $"「{laser.LaserName}」是虚拟激光器，需要先开启全局仿真才能出光，否则只是假装打过。",
                    eMsgType.Warn);
                return false;
            }

            return true;
        }

        int _ErrorCode = 0;
        LinkVarModel _OffsetX = new LinkVarModel() { Text = "0.0" };
        LinkVarModel _OffsetY = new LinkVarModel() { Text = "0.0" };
        LinkVarModel _OffsetR = new LinkVarModel() { Text = "0.0" };
        ILaserDevice _SelectedLaserModel;
        public ObservableCollection<ILaserDevice> LaserModels { get; set; } =
            LaserSetViewModel.Ins.LaserModels;
        public LinkVarModel OffsetX
        {
            get => _OffsetX;
            set
            {
                _OffsetX = value;
                RaisePropertyChanged();
            }
        }
        public LinkVarModel OffsetY
        {
            get => _OffsetY;
            set
            {
                _OffsetY = value;
                RaisePropertyChanged();
            }
        }
        public LinkVarModel OffsetR
        {
            get => _OffsetR;
            set
            {
                _OffsetR = value;
                RaisePropertyChanged();
            }
        }
        public ILaserDevice SelectedLaserModel
        {
            get => _SelectedLaserModel;
            set
            {
                _SelectedLaserModel = value;
                RaisePropertyChanged();
            }
        }

        [NonSerialized]
        private CommandBase _LinkCommand;
        public CommandBase LinkCommand
        {
            get
            {
                if (_LinkCommand == null)
                {
                    //以GUID+类名作为筛选器
                    EventMgr.Ins
                        .GetEvent<VarChangedEvent>()
                        .Subscribe(OnVarChanged, o => o.SendName.StartsWith($"{ModuleGuid}"));
                    _LinkCommand = new CommandBase(
                        (obj) =>
                        {
                            CommonMethods.GetModuleList(
                                ModuleParam,
                                VarLinkViewModel.Ins.Modules,
                                "double"
                            );
                            EventMgr.Ins
                                .GetEvent<OpenVarLinkViewEvent>()
                                .Publish($"{ModuleGuid},{(eLinkCommand)obj}");
                        }
                    );
                }
                return _LinkCommand;
            }
        }

        public override void AddOutputParams()
        {
            base.AddOutputParams();
            AddOutputParam("错误码", "int", _ErrorCode);
        }

        [NonSerialized]
        private CommandBase _ExecuteCommand;
        public CommandBase ExecuteCommand
        {
            get
            {
                if (_ExecuteCommand == null)
                {
                    _ExecuteCommand = new CommandBase(
                        (obj) =>
                        {
                            ExeModule();
                            var view = ModuleView as StartLaserView;
                            if (view == null)
                                return;
                        }
                    );
                }
                return _ExecuteCommand;
            }
        }

        [NonSerialized]
        private CommandBase _ConfirmCommand;
        public CommandBase ConfirmCommand
        {
            get
            {
                if (_ConfirmCommand == null)
                {
                    _ConfirmCommand = new CommandBase(
                        (obj) =>
                        {
                            var view = this.ModuleView as StartLaserView;
                            if (view != null)
                            {
                                view.Close();
                            }
                        }
                    );
                }
                return _ConfirmCommand;
            }
        }

        private void OnVarChanged(VarChangedEventParamModel obj)
        {
            switch (obj.SendName.Split(',')[1])
            {
                case "offSetX":
                    OffsetX.Text = obj.LinkName;
                    break;
                case "offSetY":
                    OffsetY.Text = obj.LinkName;
                    break;
                case "offSetZ":
                    OffsetR.Text = obj.LinkName;
                    break;
                default:
                    break;
            }
        }
    }
}