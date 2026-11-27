using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VM.Start.Common.Enums;
using VM.Start.Common.Helper;

namespace VM.Start.Models
{
    /// <summary>
    /// 流程控制模块的语义角色。
    /// <para>
    /// 历史上靠模块名前缀（"循环开始"/"否则如果"/"结束"…）判断，改名即失效。
    /// 新方案流程在 ModuleParam 上显式记录角色；未记录时仍按旧前缀推断，兼容老方案。
    /// </para>
    /// </summary>
    public enum FlowControlRole
    {
        Unspecified = 0,
        None,
        LoopStart,
        LoopEnd,
        If,
        ElseIf,
        Else,
        EndIf,
        StopLoop,
        FolderStart,
        FolderEnd,
        FragmentStart,
        FragmentEnd,
        CoordinateCorrectionStart,
        CoordinateCorrectionEnd,
        PointCloudCorrectionStart,
        PointCloudCorrectionEnd,
    }

    /// <summary>
    /// 模块信息
    /// </summary>
    [Serializable]
    public class ModuleParam:NotifyPropertyBase
    {
        /// <summary>
        /// 模块名
        /// </summary>
        public string ModuleName { get; set; } = "";
        /// <summary>
        /// 模块编号
        /// </summary>
        public int ModuleNo { get; set; } 

        /// <summary>
        /// 当前模块所在的循环的index地址,不需要序列化
        /// </summary>
        [NonSerialized]
        public int pIndex = -1;
        /// <summary>第一次运行标志 </summary>
        [NonSerialized]
        public bool FirstRunFlag = false;
        /// <summary>
        /// 针对循环工具 用来模拟循环多少次的,实际中,当循环次数到达CyclicCount的时候
        /// </summary>
        public int CyclicCount = 0;
        private string _Remarks;
        /// <summary>
        /// 模块注释
        /// </summary>
        public string Remarks
        {
            get { return _Remarks; }
            set { Set(ref _Remarks, value); }
        }
        /// <summary>
        /// 模块编号 
        /// </summary>
        public int ModuleEncode { get; set; } = 1;
        /// <summary>
        /// 插件名称  每一个插件都是唯一	
        /// </summary>
        public string PluginName { get; set; } = "";

        /// <summary>
        /// 流程控制角色（Unspecified = 老方案，按名称前缀推断）。
        /// 新增/重命名控制模块时不再依赖名称字符串。
        /// </summary>
        public FlowControlRole ControlRole { get; set; } = FlowControlRole.Unspecified;

        /// <summary>
        /// 显式跳转目标模块名；为空时按流程顺序执行（兼容旧的 "&amp;模块名" 前缀写法）。
        /// </summary>
        public string JumpTarget { get; set; } = string.Empty;

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsUse { get; set; } = true;
        /// <summary>
        /// 使能断点
        /// </summary>
        public bool IsEnableBreakPoint { get; set; } = false;
        /// <summary>
        /// 启用超级工具
        /// </summary>
        public bool IsUseSuperTool { get; set; } = true;
        private double _ElapsedTime;
        /// <summary>
        /// 模块运行时间
        /// </summary>
        public double ElapsedTime
        {
            get { return _ElapsedTime; }
            set { Set(ref _ElapsedTime, value); }
        }
        private eRunStatus _Statue = eRunStatus.NotRun;
        /// <summary>
        /// 模块状态
        /// </summary>
        public eRunStatus Status
        {
            get { return _Statue; }
            set { Set(ref _Statue, value); }
        }
        /// <summary>
        /// 所属的项目id
        /// </summary>

        public int ProjectID { get; set; } = -1;

    }
}