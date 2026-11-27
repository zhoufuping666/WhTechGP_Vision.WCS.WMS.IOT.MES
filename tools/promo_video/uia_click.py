"""用 UIA 点击平台控件（Invoke/LegacyIAccessible/SelectionItem）。"""
import sys
import time

import uiautomation as auto

W = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")


def find_control(name, control_type=None, exact=False, depth=6):
    if not W.Exists(2, 2):
        print("窗口不存在")
        return None
    def walk(ctrl, d=0):
        if d > depth:
            return None
        try:
            children = ctrl.GetChildren()
        except Exception:
            return None
        for c in children:
            try:
                ctype_ok = control_type is None or c.ControlType == control_type
                hit = (c.Name == name) if exact else (name in c.Name)
                if ctype_ok and hit and c.Name:
                    return c
            except Exception:
                pass
            found = walk(c, d + 1)
            if found:
                return found
        return None

    return walk(W)


def click_name(name, control_type=None, exact=False):
    c = find_control(name, control_type, exact)
    if not c:
        print("未找到控件:", name)
        return False
    print("找到:", c.Name, c.ControlType, c.BoundingRectangle)
    try:
        c.GetInvokePattern().Invoke()
        print("  Invoke 成功")
    except Exception as e:
        print("  Invoke 失败:", str(e)[:80])
        try:
            p = c.GetLegacyIAccessiblePattern()
            p.DoDefaultAction()
            print("  LegacyIAccessible 成功")
        except Exception as e2:
            print("  LegacyIAccessible 失败:", str(e2)[:80])
            try:
                c.Click()
                print("  Click 成功")
            except Exception as e3:
                print("  Click 失败:", str(e3)[:80])
                return False
    return True


if __name__ == "__main__":
    for arg in sys.argv[1:]:
        click_name(arg)
        time.sleep(2)
