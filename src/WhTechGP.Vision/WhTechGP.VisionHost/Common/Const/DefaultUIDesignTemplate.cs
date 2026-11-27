using System;
using System.IO;

namespace VM.Start.Common.Const
{
    /// <summary>
    /// HMI 设计器的默认设计模板。
    /// <para>
    /// 原版安装目录里 <c>ConfigFile\UIDesignTemplate.xaml</c> 是一份 650 字节的 Window + Canvas 模板。
    /// 集成到插件平台后这个文件没被一起带过来，而 <see cref="Helper.FilePaths.UIDesignTemplateFilePath"/>
    /// 的旧逻辑是「文件不存在就 File.Create 一个空文件」——于是设计器每次都拿到空文档：
    /// 空文本无法载入 WpfDesign 设计面，<c>Document.DesignSurface</c> 一直是 null，
    /// 点工具箱里的任意工具就会在 <c>UIToolboxView.PrepareTool</c> 里空引用（每点一次弹一次框，
    /// 焦点一回到工具箱就再抛，界面因此关不掉）。
    /// </para>
    /// <para>
    /// 这里内置一份同样的模板作为兜底：文件缺失或被清空时自动写回，保证设计器永远有可用的根元素。
    /// 现场仍可直接改 <c>ConfigFile\UIDesignTemplate.xaml</c> 定制自己的起始界面。
    /// 注意根元素必须是 Window——「启用 HMI 设计」发布时靠 <c>Replace("&lt;Window", "&lt;UserControl")</c> 转换。
    /// </para>
    /// </summary>
    public static class DefaultUIDesignTemplate
    {
        /// <summary>与原版 ConfigFile\UIDesignTemplate.xaml 完全一致的默认内容。</summary>
        public const string Text =
            "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"\r\n" +
            "        xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\r\n" +
            "        xmlns:mah=\"http://metro.mahapps.com/winfx/xaml/controls\"\r\n" +
            "        Width=\"1027\"\r\n" +
            "        Height=\"800\">\r\n" +
            "  <Canvas>\r\n" +
            "    <Border Width=\"813\"\r\n" +
            "            Height=\"633\"\r\n" +
            "            Background=\"AliceBlue\"\r\n" +
            "            Canvas.Left=\"54\"\r\n" +
            "            Canvas.Top=\"53\" />\r\n" +
            "    <TextBox Width=\"113\"\r\n" +
            "             Height=\"26\"\r\n" +
            "             Background=\"#FF473636\"\r\n" +
            "             Foreground=\"#FFB75050\"\r\n" +
            "             Text=\"21321\"\r\n" +
            "             Canvas.Left=\"89\"\r\n" +
            "             Canvas.Top=\"90\" />\r\n" +
            "  </Canvas>\r\n" +
            "</Window>";

        /// <summary>保证模板文件存在且非空；内容缺失时写回默认模板。</summary>
        public static void EnsureFile(string path)
        {
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                if (!File.Exists(path) || new FileInfo(path).Length == 0)
                    File.WriteAllText(path, Text);
            }
            catch
            {
                // 目录只读等异常不阻断启动：New() 里还有代码兜底
            }
        }

        /// <summary>读取模板文本；文件缺失、为空或读取失败时返回内置默认模板。</summary>
        public static string Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var text = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(text))
                        return text;
                }
            }
            catch
            {
                // 落到内置模板
            }

            EnsureFile(path);
            return Text;
        }
    }
}
