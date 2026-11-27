#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把视觉设置页 XAML 硬编码中文改为 {lex:Loc Key=...}，并写入 VM.Start 多语言资源。
- Resource.resx / Resource.zh.resx：中文
- Resource.en.resx：英文
- 其余 culture 由 WPFLocalizeExtension 回退到 en
"""
import re
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path('src/WhTechGP.Vision/WhTechGP.VisionHost')
LOC = ROOT / 'Localization'
VIEWS = ['CameraSetView','GlobalVarView','HardwareConfigView','CommunicationSetView',
         'LaserSetView','CanvasSetView','SolutionListView','UIDesignView']

EN = {
 '相机列表':'Camera List','相机参数':'Camera Parameters','相机操作':'Camera Operations',
 '相机类型':'Camera Type','相机序号':'Camera Index','当前相机':'Current Camera',
 '触发模式':'Trigger Mode','曝光':'Exposure','增益':'Gain','连接':'Connect','断开':'Disconnect',
 '单次采集':'Single Capture','连续采集':'Continuous Capture','名称':'Name','备注':'Remark',
 '连接状态':'Connection Status','添加':'Add','删除':'Delete','修改':'Edit','确认':'OK','取消':'Cancel',
 '配方管理':'Recipe Management','当前配方':'Current Recipe','新建配方':'New Recipe','保存配方':'Save Recipe',
 '删除配方':'Delete Recipe','索引':'Index','类型':'Type','值':'Value','注释':'Comment','全部':'All',
 '上移':'Move Up','下移':'Move Down','保存更新后的值':'Save Updated Values',
 '轴卡配置':'Motion Card Config','气缸配置':'Cylinder Config','曲线配置':'Curve Config',
 '轴卡列表':'Card List','轴卡品牌':'Card Brand','轴卡类型':'Card Type',
 '轴列表':'Axis List','轴ID':'Axis ID','轴名称':'Axis Name','输入列表':'Input List',
 '输出列表':'Output List','输出强制':'Output Force','属性':'Properties','状态':'Status',
 '使能':'Enable','原点':'Home','正限':'Positive Limit','负限':'Negative Limit',
 '报警':'Alarm','急停':'Emergency Stop','回零完成':'Home Completed','运动中':'Moving',
 '回零运动':'Homing Motion','绝对运动':'Absolute Motion','相对运动':'Relative Motion',
 '回零状态':'Home Status','回零偏移':'Home Offset','回零':'Home','移动':'Move','运动':'Motion',
 '速度':'Speed','运行速度':'Running Speed','目标位置':'Target Position','清除报警':'Clear Alarm',
 '停止':'Stop','卡ID':'Card ID','输入ID':'Input ID','输出ID':'Output ID',
 '通讯':'Communication','通讯列表':'Communication List','通讯名称':'Communication Name',
 '通讯类型':'Communication Type','串口通讯':'Serial Communication','参数设定':'Parameter Settings',
 '调试':'Debug','波特率':'Baud Rate','数据位':'Data Bits','停止位':'Stop Bits','校验位':'Parity',
 '串口号':'COM Port','目标IP':'Target IP','目标端口':'Target Port','本地端口':'Local Port',
 '客户端':'Client','服务器':'Server','连接/断开':'Connect/Disconnect','发送数据':'Send Data',
 '接收数据':'Receive Data','发送':'Send','清空':'Clear','进制发送':'Hex Send',
 '激光列表':'Laser List','激光参数':'Laser Parameters','激光操作':'Laser Operations',
 '激光类型':'Laser Type','激光索引':'Laser Index','当前激光':'Current Laser',
 '图档路径':'Drawing Path','开始激光':'Start Laser','初始化':'Initialize','编辑图档':'Edit Drawing',
 '画布1':'Canvas 1','画布2':'Canvas 2','画布3':'Canvas 3','画布4':'Canvas 4','画布5':'Canvas 5',
 '画布6':'Canvas 6','画布7':'Canvas 7','画布8':'Canvas 8','画布9':'Canvas 9',
 '序号':'No.','打开':'Open','添加当前方案':'Add Current Solution','自动加载路径':'Auto Load Path',
 '设置默认启动':'Set as Default Startup','路径':'Path',
 '工具箱':'Toolbox','文档大纲':'Document Outline','缩略图':'Thumbnail','预览':'Preview',
 '启用布局':'Enable Layout','导入':'Import','导出':'Export','撤销':'Undo','重做':'Redo',
}

# 只处理这些文本型属性的纯中文值
ATTRS = r'(?:Text|Content|Header|ToolTip|Watermark|Tag)'
attr_pat = re.compile(r'(?P<pre>\b' + ATTRS + r'\s*=\s*")(?P<zh>[\u4e00-\u9fff][^"{}]*)"')

# 第一遍：收集每个文件的中文，分配稳定键（按中文首字分组 + 序号）
key_map = {}   # zh -> key
for name in VIEWS:
    p = ROOT / 'Views' / (name + '.xaml')
    if not p.exists(): continue
    s = p.read_text(encoding='utf-8-sig')
    for m in attr_pat.finditer(s):
        zh = m.group('zh').strip()
        if zh in EN and zh not in key_map:
            # 键用英文清洗后的标识，保证可读且稳定
            slug = re.sub(r'[^0-9A-Za-z]+','_', EN[zh]).strip('_')
            key_map[zh] = f'Vision.{name}.{slug}'
print(f'唯一词条 {len(key_map)}')

# 写资源文件
def append_res(cur_res, cur_en, pairs):
    """pairs: [(key, zh, en)]"""
    def add(path, val_getter):
        s = path.read_text(encoding='utf-8-sig')
        existing = set(re.findall(r'<data name="([^"]+)"', s))
        add = ''
        for k, zh, en in pairs:
            if k in existing: continue
            add += f'  <data name="{k}" xml:space="preserve">\n    <value>{escape(val_getter(zh,en))}</value>\n  </data>\n'
        if add:
            idx = s.rfind('</root>')
            path.write_text(s[:idx] + add + s[idx:], encoding='utf-8')
    add(LOC/'Resource.resx', lambda zh,en: zh)
    add(LOC/'Resource.zh.resx', lambda zh,en: zh)
    add(LOC/'Resource.en.resx', lambda zh,en: en)

pairs = sorted((k, zh, EN[zh]) for zh,k in key_map.items())
append_res(None, None, pairs)
print(f'资源已写入 {len(pairs)} 键')

# 第二遍：替换 XAML
total = 0
for name in VIEWS:
    p = ROOT / 'Views' / (name + '.xaml')
    if not p.exists(): continue
    s = p.read_text(encoding='utf-8-sig')
    # 补 lex 命名空间
    if 'xmlns:lex' not in s:
        s = s.replace('xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"',
                      'xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"\n    xmlns:lex="http://wpflocalizeextension.codeplex.com"\n    lex:LocalizeDictionary.DesignCulture="zh"', 1)
    def repl(m):
        global total
        zh = m.group('zh').strip()
        if zh not in key_map: return m.group(0)
        total += 1
        return m.group('pre') + '{lex:Loc Key=' + key_map[zh] + '}"'
    s = attr_pat.sub(repl, s)
    p.write_text(s, encoding='utf-8-sig')
print(f'XAML 替换 {total} 处')
