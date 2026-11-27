using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using VM.Start.Models;

namespace VM.Start.Services
{
    /// <summary>
    /// 流程控制语义解析：优先读取模块上显式记录的 <see cref="FlowControlRole"/>；
    /// 老方案没有该字段时才退回到名称前缀，保证历史 .vm 文件照常运行。
    /// <para>
    /// 所有「循环开始/否则如果/结束…」字符串集中在这里，业务侧不再散落 StartsWith。
    /// 新模块改名或本地化后只要设置 ControlRole 就能继续工作。
    /// </para>
    /// </summary>
    public static class FlowControlSemantics
    {
        private static readonly (string Prefix, FlowControlRole Role)[] LegacyPrefixes =
        {
            ("循环开始", FlowControlRole.LoopStart),
            ("循环结束", FlowControlRole.LoopEnd),
            ("停止循环", FlowControlRole.StopLoop),
            ("否则如果", FlowControlRole.ElseIf),
            ("否则", FlowControlRole.Else),
            ("如果", FlowControlRole.If),
            ("坐标补正结束", FlowControlRole.CoordinateCorrectionEnd),
            ("点云补正结束", FlowControlRole.PointCloudCorrectionEnd),
            ("文件夹结束", FlowControlRole.FolderEnd),
            ("文件夹", FlowControlRole.FolderStart),
            ("执行片段结束", FlowControlRole.FragmentEnd),
            ("执行片段", FlowControlRole.FragmentStart),
            ("结束", FlowControlRole.EndIf),
        };

        private static readonly Regex CoordinateStartRegex = new Regex(@"^坐标补正\d*$", RegexOptions.Compiled);
        private static readonly Regex PointCloudStartRegex = new Regex(@"^点云补正\d*$", RegexOptions.Compiled);
        private static readonly Regex FolderStartRegex = new Regex(@"^文件夹\d*$", RegexOptions.Compiled);
        private static readonly Regex FragmentStartRegex = new Regex(@"^执行片段\d*$", RegexOptions.Compiled);
        private static readonly Regex LoopStartRegex = new Regex(@"^循环开始\d*$", RegexOptions.Compiled);

        public static FlowControlRole GetRole(ModuleParam param)
        {
            if (param is null) return FlowControlRole.None;
            if (param.ControlRole != FlowControlRole.Unspecified) return param.ControlRole;

            if (param.PluginName == "停止循环") return FlowControlRole.StopLoop;
            return GetRoleFromLegacyName(param.ModuleName);
        }

        public static FlowControlRole GetRoleFromLegacyName(string moduleName)
        {
            if (string.IsNullOrEmpty(moduleName)) return FlowControlRole.None;

            foreach (var (prefix, role) in LegacyPrefixes)
                if (moduleName.StartsWith(prefix, StringComparison.Ordinal)) return role;

            if (CoordinateStartRegex.IsMatch(moduleName)) return FlowControlRole.CoordinateCorrectionStart;
            if (PointCloudStartRegex.IsMatch(moduleName)) return FlowControlRole.PointCloudCorrectionStart;
            if (FolderStartRegex.IsMatch(moduleName)) return FlowControlRole.FolderStart;
            if (FragmentStartRegex.IsMatch(moduleName)) return FlowControlRole.FragmentStart;
            if (LoopStartRegex.IsMatch(moduleName)) return FlowControlRole.LoopStart;

            return FlowControlRole.None;
        }

        /// <summary>按模块名查角色：优先使用流程里已解析好的 ModuleParam，查不到再退回名称。</summary>
        public static FlowControlRole GetRoleByName(IReadOnlyDictionary<string, ModuleParam> parameters, string moduleName)
            => parameters is not null && parameters.TryGetValue(moduleName ?? string.Empty, out var param)
                ? GetRole(param)
                : GetRoleFromLegacyName(moduleName);

        public static bool Is(IReadOnlyDictionary<string, ModuleParam> parameters, string moduleName, FlowControlRole role)
            => GetRoleByName(parameters, moduleName) == role;

        public static bool IsCondition(FlowControlRole role)
            => role == FlowControlRole.If || role == FlowControlRole.ElseIf
               || role == FlowControlRole.Else || role == FlowControlRole.EndIf;

        public static bool IsBranchStart(FlowControlRole role)
            => role == FlowControlRole.If || role == FlowControlRole.ElseIf || role == FlowControlRole.Else;

        public static bool IsLoop(FlowControlRole role)
            => role == FlowControlRole.LoopStart || role == FlowControlRole.LoopEnd;

        /// <summary>Convert2ModuleNameTreeNode 中需要弹出父节点的角色（不含文件夹/片段独立处理）。</summary>
        public static bool IsParentClosing(FlowControlRole role)
            => role == FlowControlRole.EndIf || role == FlowControlRole.ElseIf || role == FlowControlRole.Else
               || role == FlowControlRole.LoopEnd || role == FlowControlRole.CoordinateCorrectionEnd
               || role == FlowControlRole.PointCloudCorrectionEnd;

        /// <summary>Convert2ModuleNameTreeNode 中需要压入堆栈成为新父节点的角色。</summary>
        public static bool IsParentOpening(FlowControlRole role)
            => role == FlowControlRole.If || role == FlowControlRole.ElseIf || role == FlowControlRole.Else
               || role == FlowControlRole.LoopStart || role == FlowControlRole.CoordinateCorrectionStart
               || role == FlowControlRole.PointCloudCorrectionStart || role == FlowControlRole.FolderStart
               || role == FlowControlRole.FragmentStart;

        /// <summary>
        /// 解析下一跳：显式 JumpTarget 优先，其次旧的 "&amp;模块名" 前缀跳转。
        /// 返回 null 表示没有显式跳转，继续按流程顺序执行。
        /// </summary>
        public static string? ResolveExplicitJump(ModuleParam param)
        {
            if (param is null) return null;
            if (!string.IsNullOrWhiteSpace(param.JumpTarget)) return param.JumpTarget.Trim();
            if (!string.IsNullOrEmpty(param.ModuleName) && param.ModuleName.StartsWith("&", StringComparison.Ordinal))
                return param.ModuleName.Substring(1);
            return null;
        }
    }
}
