using OpenCvDotNet;
using Newtonsoft.Json;
using ScottPlot.Drawing.Colormaps;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using VM.OpenCv.Config;
using VM.Start.Common;
using VM.Start.Common.Enums;
using VM.Start.Common.Extension;
using VM.Start.Common.Helper;
using VM.Start.Communacation;
using VM.Start.Core;
using VM.Start.Events;
using VM.Start.Models;
using VM.Start.ViewModels;
using VM.Start.Views;
using VM.Start.Views.Dock;

namespace VM.Start.Services
{
    /// <summary>
    /// 流程周期运行钩子（WhTechGP 平台 VisionBridge 订阅）。
    /// <para>
    /// 每个流程完整执行一轮（Execute 的 while 循环结束）后回调一次：
    /// (ProjectID, ProcessName, 耗时ms, 执行模块数, 失败模块数)。
    /// 仅静态事件，不参与方案序列化；订阅方必须自行兜异常。
    /// </para>
    /// </summary>
    public static class ProjectCycleHook
    {
        public static Action<int, string, long, int, int>? CycleCompleted;
    }

    [Serializable]
    public class Project
    {
        #region Prop
        /// <summary>
        /// 模块列表
        /// </summary>
        public ObservableCollection<ModuleBase> ModuleList = new ObservableCollection<ModuleBase>();

        /// <summary>
        /// 线程控制
        /// </summary>
        [NonSerialized]
        private Thread m_Thread;

        /// <summary>
        /// 控制流程
        /// </summary>
        [NonSerialized]
        private AutoResetEvent _m_AutoResetEvent = new AutoResetEvent(false);

        public AutoResetEvent m_AutoResetEvent
        {
            get
            {
                if (_m_AutoResetEvent == null)
                {
                    _m_AutoResetEvent = new AutoResetEvent(false);
                }
                return _m_AutoResetEvent;
            }
            set { _m_AutoResetEvent = value; }
        }

        [NonSerialized]
        public AutoResetEvent Breakpoint = new AutoResetEvent(false);

        [NonSerialized]
        public bool ContinueRunFlag = false;

        [NonSerialized]
        public bool BreakpointFlag = false;

        /// <summary>
        /// 线程状态 true执行中 false阻塞中
        /// </summary>
        private bool _ThreadStatus = false;

        public bool ThreadStatus
        {
            get { return _ThreadStatus; }
            set
            {
                _ThreadStatus = value;
                Solution.Ins.SetIsEnable();
            }
        }

        /// <summary>
        /// 正在执行的模块名称
        /// </summary>
        public string ExeModuleName;

        /// <summary>
        /// module树节点容器 不需要序列化
        /// </summary>
        [NonSerialized]
        private Dictionary<string, ModuleNameTreeNode> _ModuleTreeNodeMap;

        public Dictionary<string, ModuleNameTreeNode> ModuleTreeNodeMap
        {
            get
            {
                if (_ModuleTreeNodeMap == null)
                {
                    _ModuleTreeNodeMap = new Dictionary<string, ModuleNameTreeNode>();
                }
                return _ModuleTreeNodeMap;
            }
            set { _ModuleTreeNodeMap = value; }
        }

        [NonSerialized]
        private Dictionary<string, ModuleBase> _ModuleDic;

        /// <summary>
        /// module容器
        /// </summary>

        public Dictionary<string, ModuleBase> ModuleDic
        {
            get
            {
                if (_ModuleDic == null)
                {
                    _ModuleDic = new Dictionary<string, ModuleBase>();
                }
                return _ModuleDic;
            }
            set { _ModuleDic = value; }
        }

        /// <summary>
        /// module 树形容器 临时组装 不需要序列化 每次增加和删除后 都要重新组装
        /// </summary>
        [NonSerialized]
        private ModuleNameTreeNode _BaseTreeNode = new ModuleNameTreeNode("");
        public ModuleNameTreeNode BaseTreeNode
        {
            get
            {
                if (_BaseTreeNode == null)
                {
                    _BaseTreeNode = new ModuleNameTreeNode("");
                }
                return _BaseTreeNode;
            }
            set { _BaseTreeNode = value; }
        }

        //项目信息
        private ProjectInfo _ProjectInfo;
        public ProjectInfo ProjectInfo
        {
            get
            {
                if (_ProjectInfo == null)
                {
                    _ProjectInfo = new ProjectInfo();
                }
                return _ProjectInfo;
            }
            set { _ProjectInfo = value; }
        }

        /// <summary>
        /// 运行模式
        /// </summary>
        public eRunMode RunMode { set; get; } = eRunMode.None;

        /// <summary>
        /// 输出容器 每个模块 都把自己的输出放到该容器中 第一个KEY是模块名 第二个KEY是变量名
        /// </summary>
        [NonSerialized]
        public Dictionary<string, Dictionary<string, VarModel>> OutputMap =
            new Dictionary<string, Dictionary<string, VarModel>>();
        #endregion
        #region Ctor
        public Project()
        {
            m_Thread = new Thread(Process);
            m_Thread.IsBackground = true;
            m_Thread.Start();
            ModuleList.CollectionChanged += ModuleList_CollectionChanged;
        }

        public void ModuleList_CollectionChanged(
            object sender,
            System.Collections.Specialized.NotifyCollectionChangedEventArgs e
        )
        {
            ModuleDic.Clear();
            foreach (var item in ModuleList)
            {
                ModuleDic.Add(item.ModuleParam.ModuleName, item);
            }
        }
        #endregion
        #region Method
        [OnDeserialized()] //反序列化之后
        internal void OnDeserializedMethod(StreamingContext context)
        {
            OutputMap = new Dictionary<string, Dictionary<string, VarModel>>();
            Breakpoint = new AutoResetEvent(false);
            m_Thread = new Thread(Process);
            m_Thread.IsBackground = true;
            m_Thread.Start();
            ModuleList.CollectionChanged += ModuleList_CollectionChanged;
            ModuleList_CollectionChanged(null, null);
        }

        public void Start()
        {
            if (ThreadStatus == true)
                return;
            foreach (var item in ModuleList)
            {
                item.ModuleParam.FirstRunFlag = true;
            }
            ThreadStatus = true;
            m_AutoResetEvent.Set();
        }

        public void Stop()
        {
            ThreadStatus = false;
            foreach (var item in CameraSetViewModel.Ins.CameraModels)
            {
                item.EventWait.Set();
            }
            foreach (var item in EComManageer.GetKeyList().ToList())
            {
                try
                {
                    if (item.IsConnected)
                    {
                        EComManageer.StopRecStrSignal(item.Key);
                    }
                }
                catch { }
            }
            foreach (var item in ModuleList)
            {
                item.CancelWait = true;
            }

            EventMgrLib.EventMgr.Ins.GetEvent<ProjStopEvent>().Publish();
            BreakpointFlag = false;
            Breakpoint.Set();
        }

        public bool GetThreadStatus()
        {
            return ThreadStatus;
        }

        /// <summary>
        /// 获取所有模块名称
        /// </summary>
        /// <returns></returns>
        public List<string> GetModuleNameList()
        {
            return ModuleList.Select(c => c.ModuleParam.ModuleName).ToList();
        }

        /// <summary>
        /// 根据模块名称获取模块实例
        /// </summary>
        /// <returns></returns>
        public ModuleBase GetModuleByName(string moduelName)
        {
            return ModuleList.FirstOrDefault(c => c.ModuleParam.ModuleName == moduelName);
        }

        /// <summary>
        /// 根据模块名称获取Index
        /// </summary>
        /// <returns></returns>
        public int GetModuleIndexByName(string moduelName)
        {
            return ModuleList.FindIndex(c => c.ModuleParam.ModuleName == moduelName);
        }

        /// <summary>
        /// 还原模块数据
        /// </summary>
        /// <param name="backModuleObjBase"></param>
        public void RecoverModuleObj(ModuleBase backModuleObjBase)
        {
            int index = ModuleList.FindIndex(
                c => c.ModuleParam.ModuleName == backModuleObjBase.ModuleParam.ModuleName
            );
            ModuleList[index] = backModuleObjBase;
        }

        /// <summary>
        /// 添加输出
        /// </summary>
        /// <param name="moduleName"></param>
        /// <param name="varName"></param>
        /// <param name="obj"></param>
        public void AddOutputParam(
            ModuleParam moduleParam,
            string varName,
            string varType,
            object obj,
            string note = ""
        )
        {
            if (!this.OutputMap.ContainsKey(moduleParam.ModuleName))
            {
                this.OutputMap[moduleParam.ModuleName] = new Dictionary<string, VarModel>();
            }
            Dictionary<string, VarModel> dictionary = this.OutputMap[moduleParam.ModuleName];
            if (!dictionary.ContainsKey(varName))
            {
                dictionary.Add(
                    varName,
                    new VarModel
                    {
                        ModuleParam = moduleParam,
                        DataType = varType,
                        Name = varName,
                        Value = obj,
                        Note = note
                    }
                );
            }
            else
            {
                if (obj is RImage)
                {
                    dictionary[varName].Value = (RImage)obj;
                }
                else if (obj is CvImage)
                {
                    dictionary[varName].Value = (CvImage)obj;
                }
                else if (obj is CvRegion)
                {
                    dictionary[varName].Value = (CvRegion)obj;
                }
                else
                {
                    dictionary[varName].DataType = varType;
                    dictionary[varName].Value = obj;
                }
                dictionary[varName].Note = note;
            }
        }

        /// <summary>
        /// 根据名称获取对应的模块的输出
        /// </summary>
        /// <param name="moduleName"></param>
        /// <param name="varName"></param>
        /// <returns></returns>
        public VarModel GetParamByName(string linkName)
        {
            if (string.IsNullOrEmpty(linkName))
                return null;
            string[] arr = linkName.Split('.');
            if (arr.Length == 2)
            {
                string moduleName = arr[0].Substring(1);
                string varName = arr[1];
                if (moduleName == "全局变量")
                {
                    var data = Solution.Ins.SysVar.Where(o => o.Name == varName).FirstOrDefault();
                    return data;
                }
                else
                {
                    if (OutputMap.ContainsKey(moduleName))
                    {
                        Dictionary<string, VarModel> dic = OutputMap[moduleName];
                        if (dic.ContainsKey(varName))
                        {
                            return dic[varName];
                        }
                    }
                }
            }
            return null;
        }

        public bool SetParamByName(string linkName, VarModel data)
        {
            if (string.IsNullOrEmpty(linkName))
                return false;
            string[] arr = linkName.Split('.');
            if (arr.Length == 2)
            {
                string moduleName = arr[0].Substring(1);
                string varName = arr[1];
                if (moduleName == "全局变量")
                {
                    for (int i = 0; i < Solution.Ins.SysVar.Count; i++)
                    {
                        if (Solution.Ins.SysVar[i].Name == varName)
                        {
                            Solution.Ins.SysVar[i].Value = data.Value;
                            return true;
                        }
                    }
                    return false;
                }
                else
                {
                    if (OutputMap.ContainsKey(moduleName))
                    {
                        Dictionary<string, VarModel> dic = OutputMap[moduleName];

                        if (dic.ContainsKey(varName))
                        {
                            //return dic[varName];
                            dic[varName].Value = data.Value;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 流程运行
        /// </summary>
        private void Process()
        {
            while (true)
            {
                if (ThreadStatus == false)
                {
                    m_AutoResetEvent.WaitOne(); //阻塞等待
                }
                else
                {
                    if (RunMode == eRunMode.RunOnce || RunMode == eRunMode.RunCycle)
                    {
                        if (!Solution.Ins.QuickMode)
                        {
                            Application.Current.Dispatcher.Invoke(
                                new Action(() =>
                                {
                                    ProcessView.Ins.ClearStatus();
                                })
                            );
                        }
                        Execute();
                    }
                    if (this.ProjectInfo.IsRefreshUi)
                    {
                        CommonMethods.UIAsync(
                            delegate
                            {
                                UIDesignView.UpdateUIDesign(false);
                            }
                        );
                    }
                    switch (RunMode)
                    {
                        case eRunMode.None:
                            ThreadStatus = false;
                            ContinueRunFlag = false;
                            BreakpointFlag = false;
                            break;
                        case eRunMode.RunOnce:
                            ThreadStatus = false;
                            RunMode = eRunMode.None;
                            ContinueRunFlag = false;
                            BreakpointFlag = false;
                            break;
                        case eRunMode.RunCycle:
                            Thread.Sleep(100); //连续运行设置延时时间,以免速度过快
                            break;
                        default:
                            break;
                    }
                }
            }
        }

        public void ExcuteOneModuleByName(string moduleName)
        {
            // 右键「执行选中模块」是唯一不走 Execute() 的入口，也必须过授权闸门，
            // 否则未授权时仍可单步驱动相机/PLC 等硬件。
            if (!LicenseGuard.IsActivated)
            {
                VM.Start.Common.Provide.Logger.AddLog("授权无效，拒绝执行选中模块。", eMsgType.Alarm);
                return;
            }
            var module = ModuleList
                .Where(o => o.ModuleParam.ModuleName == moduleName)
                .FirstOrDefault();
            if (module == null)
                return;
            module.ExeModule();
        }

        public void CloseModuleByName(string moduleName)
        {
            var module = ModuleList
                .Where(o => o.ModuleParam.ModuleName == moduleName)
                .FirstOrDefault();
            if (module == null)
                return;
            module.CloseView();
        }

        public void ExcuteMultiModuleByName(string moduleName)
        {
            ThreadStatus = true;
            Execute(moduleName);
            ThreadStatus = false;
        }

        /// <summary>
        /// 执行
        /// </summary>
        public void Execute(string moduleName = "")
        {
            Convert2ModuleNameTreeNode();
            if (ModuleList == null || ModuleList.Count == 0)
                return;
            if (moduleName == "")
            {
                ExeModuleName = ModuleList[0].ModuleParam.ModuleName; //获取第一个ModuleName
            }
            else
            {
                ExeModuleName = moduleName;
            }
            // 最后一道授权闸门：即使绕过命令层直接调用流程引擎也不能跑
            if (!LicenseGuard.IsActivated)
            {
                ThreadStatus = false;
                VM.Start.Common.Provide.Logger.AddLog("授权无效，流程引擎拒绝执行。", eMsgType.Alarm);
                return;
            }

            // 周期统计（WhTechGP VisionBridge 落库用）：耗时 + 执行模块数 + 失败模块数
            var cycleWatch = Stopwatch.StartNew();
            int cycleModuleCount = 0;
            int cycleFailedCount = 0;
            try
            {
            while (ExeModuleName != "")
            {
                if (!Solution.Ins.QuickMode)
                {
                    Thread.Sleep(6);
                }
                if (ThreadStatus == false)
                    break; //退出流程
                bool flag = false; //模块执行结果
                bool IsNextModuleUpdate = false; //下一个执行的模块是否被逻辑工具修改
                //在此处执行模块
                ModuleDic[ExeModuleName].ModuleParam.Status = eRunStatus.Running;
                ModuleDic[ExeModuleName].CancelWait = false;
                ModuleParam moduleParam = ModuleDic[ExeModuleName].ModuleParam;
                if (!Solution.Ins.QuickMode)
                {
                    Application.Current.Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            ProcessView.Ins.UpdateStatus(moduleParam);
                        })
                    );
                }
                if (moduleParam.IsEnableBreakPoint)
                {
                    Breakpoint.Reset();
                    BreakpointFlag = true;
                    ContinueRunFlag = false;
                }
                if (BreakpointFlag && !ContinueRunFlag)
                {
                    Breakpoint.WaitOne();
                }
                flag = ModuleDic[ExeModuleName].ExeModule();
                cycleModuleCount++;
                if (!flag) cycleFailedCount++;
                if (FlowControlSemantics.GetRole(moduleParam) == FlowControlRole.LoopStart)
                {
                    if (moduleParam.FirstRunFlag)
                    {
                        moduleParam.FirstRunFlag = false;
                        moduleParam.pIndex = -1; //第一次运行，这里要重置为-1
                    }
                    moduleParam.pIndex++;
                    if (moduleParam.CyclicCount > moduleParam.pIndex)
                    {
                        flag = true; //继续循环
                    }
                    else
                    {
                        moduleParam.pIndex = -1; //这里要重置为-1,嵌套后,
                        flag = false; //循环完成 停止循环
                    }
                    ModuleDic[ExeModuleName].AddOutputParams(); //此处的目的是刷新pIndex
                }
                else
                {
                    //flag = moduleParam.ExeFlag;
                }
                if (!Solution.Ins.QuickMode)
                {
                    if (this.Equals(Solution.Ins.CurrentProject))
                    {
                        EventMgrLib.EventMgr.Ins.GetEvent<ModuleOutChangedEvent>().Publish();
                    }
                    Application.Current.Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            ProcessView.Ins.UpdateStatus(moduleParam);
                        })
                    );
                }
                // 显式跳转：新方案用 ModuleParam.JumpTarget，老方案继续认 "&模块名" 前缀
                var explicitJump = FlowControlSemantics.ResolveExplicitJump(moduleParam);
                if (explicitJump is null)
                {
                    //执行逻辑工具处理
                    LogicMethod(ref moduleParam, flag, ref IsNextModuleUpdate);

                    if (IsNextModuleUpdate == false) //
                    {
                        int index = GetModuleIndexByName(ExeModuleName);
                        if (index < ModuleList.Count() - 1 && index != -1)
                        {
                            ExeModuleName = ModuleList[index + 1].ModuleParam.ModuleName;
                        }
                        else
                        {
                            ExeModuleName = "";
                        }
                    }
                }
                else
                {
                    ExeModuleName = explicitJump!;
                    Thread.Sleep(20); //连续运行设置延时时间,以免速度过快
                }
            }
            }
            catch (Exception ex)
            {
                // 单个模块异常不得穿透到 Process() 的后台线程——否则一次相机/PLC 超时
                // 就会让整个流程线程永久退出，界面上只剩「停止」可用。
                cycleFailedCount++;
                ThreadStatus = false;
                if (RunMode != eRunMode.None) RunMode = eRunMode.None;
                try
                {
                    VM.Start.Common.Provide.Logger.AddLog(
                        $"流程[{ProjectInfo?.ProcessName}]异常终止：{ex.GetType().Name} - {ex.Message}",
                        eMsgType.Error, isDispGrowl: true);
                }
                catch
                {
                    // 日志本身失败时也不能再次打断流程线程
                }
            }
            finally
            {
                // 周期完成：通知平台桥（异常自吞，不影响流程线程）
                cycleWatch.Stop();
                try
                {
                    ProjectCycleHook.CycleCompleted?.Invoke(
                        ProjectInfo.ProjectID,
                        ProjectInfo.ProcessName ?? string.Empty,
                        cycleWatch.ElapsedMilliseconds,
                        cycleModuleCount,
                        cycleFailedCount);
                }
                catch
                {
                }
            }
        }

        private FlowControlRole RoleOf(string moduleName)
            => ModuleDic.TryGetValue(moduleName ?? string.Empty, out var module)
                ? FlowControlSemantics.GetRole(module.ModuleParam)
                : FlowControlSemantics.GetRoleFromLegacyName(moduleName);

        /// <summary>
        /// 流程控制跳转。全部按 <see cref="FlowControlRole"/> 判定；
        /// 老方案未设置角色时由 FlowControlSemantics 回退到名称前缀，行为与原来一致。
        /// </summary>
        /// <param name="moduleParam"></param>
        /// <param name="flag"></param>
        /// <param name="IsNextModuleUpdate"></param>
        void LogicMethod(ref ModuleParam moduleParam, bool flag, ref bool IsNextModuleUpdate)
        {
            var role = FlowControlSemantics.GetRole(moduleParam);
            ModuleTreeNodeMap.TryGetValue(ExeModuleName, out var currentNode);
            var siblings = currentNode?.Parent?.ChildList;

            if (FlowControlSemantics.IsCondition(role))
            {
                if (siblings != null
                    && flag == false
                    && (role == FlowControlRole.If || role == FlowControlRole.ElseIf))
                {
                    // 条件不成立：跳到下一个否则如果 / 否则 / 结束
                    int curIndex = siblings.IndexOf(ExeModuleName);
                    for (int i = curIndex + 1; i < siblings.Count; i++)
                    {
                        var nextRole = RoleOf(siblings[i]);
                        if (nextRole == FlowControlRole.ElseIf
                            || nextRole == FlowControlRole.Else
                            || nextRole == FlowControlRole.EndIf)
                        {
                            ExeModuleName = siblings[i];
                            IsNextModuleUpdate = true;
                            break;
                        }
                    }
                }
                // EndIf：do nothing，继续走下面的通用跳转
            }
            else if (FlowControlSemantics.IsLoop(role))
            {
                if (siblings != null
                    && ((flag == false && role == FlowControlRole.LoopStart) || moduleParam.IsUse == false))
                {
                    // 从循环开始跳到循环结束的下一个
                    int curIndex = siblings.IndexOf(ExeModuleName);
                    for (int i = curIndex + 1; i < siblings.Count; i++)
                    {
                        if (RoleOf(siblings[i]) == FlowControlRole.LoopEnd)
                        {
                            ExeModuleName = siblings[i];
                            flag = true;
                            IsNextModuleUpdate = false; // 让后面的通用逻辑执行「循环结束」的下一句
                            break;
                        }
                    }
                }
                else if (role == FlowControlRole.LoopEnd && siblings != null)
                {
                    int curIndex = siblings.IndexOf(ExeModuleName);
                    for (int i = curIndex - 1; i >= 0; i--)
                    {
                        if (RoleOf(siblings[i]) == FlowControlRole.LoopStart)
                        {
                            ExeModuleName = siblings[i];
                            break;
                        }
                    }
                    IsNextModuleUpdate = true; // 从循环结束跳回循环开始
                }
            }
            else if (role == FlowControlRole.StopLoop && moduleParam.IsUse)
            {
                // 无父级或父类无父级 = 非法停止循环，保持原样
                if (currentNode?.Parent != null && currentNode.Parent.Parent != null)
                {
                    List<string> parentlist = GetModuleNameList();
                    int curIndex = parentlist.IndexOf(currentNode.Parent.Name);
                    if (curIndex >= 0)
                    {
                        for (int i = curIndex + 1; i < parentlist.Count; i++)
                        {
                            if (RoleOf(parentlist[i]) == FlowControlRole.LoopStart) break; // 先遇到开始：非法
                            if (RoleOf(parentlist[i]) == FlowControlRole.LoopEnd)
                            {
                                ExeModuleName = parentlist[i];
                                flag = true;
                                IsNextModuleUpdate = false;
                                break;
                            }
                        }

                        // 深度嵌套时同时停掉更外层的循环开始（原版仅置位，不改流程）
                        for (int i = curIndex - 1; i >= 0; i--)
                        {
                            if (RoleOf(parentlist[i]) == FlowControlRole.LoopStart) break;
                        }
                    }
                }
            }

            // 下一句是「否则如果 / 否则」时直接跳到对应的「结束」，避免落入未命中的分支体
            if (!FlowControlSemantics.IsCondition(role) || flag == true)
            {
                int curIndex = GetModuleIndexByName(ExeModuleName);
                if (curIndex >= 0 && curIndex < ModuleList.Count - 1)
                {
                    string nextModuleName = ModuleList[curIndex + 1].ModuleParam.ModuleName;
                    if (FlowControlSemantics.IsBranchStart(RoleOf(nextModuleName)))
                    {
                        List<string>? logicList = null;
                        if (!FlowControlSemantics.IsCondition(role) || role == FlowControlRole.EndIf)
                        {
                            logicList = currentNode?.Parent?.Parent?.ChildList;
                            if (logicList != null && currentNode?.Parent != null)
                                curIndex = logicList.IndexOf(currentNode.Parent.Name);
                        }
                        else
                        {
                            logicList = currentNode?.Parent?.ChildList;
                            curIndex = logicList?.IndexOf(ExeModuleName) ?? -1;
                        }

                        if (logicList != null && curIndex >= 0)
                        {
                            for (int i = curIndex + 1; i < logicList.Count; i++)
                            {
                                if (RoleOf(logicList[i]) == FlowControlRole.EndIf)
                                {
                                    ExeModuleName = logicList[i];
                                    IsNextModuleUpdate = true;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        //转换为树形结构
        public bool Convert2ModuleNameTreeNode()
        {
            ModuleTreeNodeMap.Clear();
            BaseTreeNode.ChildList.Clear();

            Stack<ModuleNameTreeNode> stack = new Stack<ModuleNameTreeNode>(); //流程列表
            Stack<int> eIndexStack = new Stack<int>(); //循环索引
            int index = 0;

            foreach (var item in ModuleList)
            {
                string moduleName = item.ModuleParam.ModuleName;
                ModuleNameTreeNode node = new ModuleNameTreeNode(moduleName);
                var role = FlowControlSemantics.GetRole(item.ModuleParam);

                if (FlowControlSemantics.IsParentClosing(role) && stack.Count > 0)
                {
                    stack.Pop();
                }

                if (stack.Count > 0)
                {
                    ModuleNameTreeNode parentNameNode = stack.Peek();
                    node.Parent = parentNameNode;
                    parentNameNode.ChildList.Add(moduleName);
                }
                else
                {
                    node.Parent = BaseTreeNode;
                    BaseTreeNode.ChildList.Add(moduleName); //根目录
                }

                ModuleTreeNodeMap.Add(moduleName, node); //放入到容器中 便于查找

                if (FlowControlSemantics.IsParentOpening(role))
                {
                    stack.Push(node);
                }
                else if ((role == FlowControlRole.FolderEnd || role == FlowControlRole.FragmentEnd) && stack.Count > 0)
                {
                    stack.Pop();
                }

                if (role != FlowControlRole.FragmentEnd)
                {
                    index++;
                }

                #region 循环索引专用
                if (role == FlowControlRole.LoopEnd)
                {
                    if (eIndexStack.Count > 0) eIndexStack.Pop();
                }
                else if (role == FlowControlRole.LoopStart)
                {
                    eIndexStack.Push(item.ModuleParam.pIndex);
                }
                else if (eIndexStack.Count > 0)
                {
                    item.ModuleParam.pIndex = eIndexStack.Peek();
                }
                else
                {
                    item.ModuleParam.pIndex = -1;
                }
                #endregion
            }
            return true;
        }
        #endregion
    }

    public class ModuleNameTreeNode // 用于项目执行顺序控制
    {
        public ModuleNameTreeNode Parent = null;
        public string Name;
        public List<string> ChildList = new List<string>();

        public ModuleNameTreeNode(string name)
        {
            Name = name;
        }
    };
}