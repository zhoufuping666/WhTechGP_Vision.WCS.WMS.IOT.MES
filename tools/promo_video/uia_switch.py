"""尝试多种方式点击"机器视觉"tab，找到真正生效的方式。"""
import sys
import time

import uiautomation as auto
import gui_util as G

W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")


def find_tab(name):
    for c in W.GetChildren():
        if c.Name == name:
            return c
        # 递归一层
        for cc in c.GetChildren():
            if cc.Name == name:
                return cc
    return None


def check_state():
    """从 UIA 判断当前模块：左侧菜单第一组标题。"""
    texts = []
    for c in W.GetChildren():
        if c.Name in ("首页", "角色权限", "视觉工作台", "相机设置", "激光设置"):
            texts.append(c.Name)
    return texts


def main():
    if not W.Exists(3, 3):
        print("窗口不存在")
        return
    G.activate(G.find_window("WhTech 通用插件式软件开发平台")[0])
    time.sleep(1)
    print("切换前菜单:", check_state())

    tab = find_tab("机器视觉")
    if not tab:
        print("未找到 tab")
        return
    print("tab:", tab.Name, tab.ControlType, tab.BoundingRectangle)

    # 方法1: SelectionItemPattern
    for mname, fn in [
        ("SelectionItem.Select", lambda: tab.GetSelectionItemPattern().Select()),
        ("SelectionItem.SelectEx", lambda: tab.GetSelectionItemPattern(1).Select()),
        ("Legacy DoDefaultAction", lambda: tab.GetLegacyIAccessiblePattern().DoDefaultAction()),
        ("Focus + Enter", lambda: (tab.SetFocus(), auto.PressKey("{ENTER}"))),
        ("Click", lambda: tab.Click()),
    ]:
        print(f"\n--- 尝试 {mname} ---")
        try:
            fn()
            time.sleep(2)
            state = check_state()
            print("  菜单:", state)
            if "视觉工作台" in state or "相机设置" in state:
                print("  >>> 成功切换!")
                return
        except Exception as e:
            print("  失败:", str(e)[:120])


if __name__ == "__main__":
    main()
