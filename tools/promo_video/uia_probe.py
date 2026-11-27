"""枚举平台窗口的 UIA 控件树，找顶栏模块 tab。"""
import uiautomation as auto

w = auto.WindowControl(searchDepth=1, Name="WhTech 通用插件式软件开发平台 - 系统管理员")
print("exists", w.Exists(3, 3), "rect", w.BoundingRectangle)

seen = {}


def walk(ctrl, depth=0, maxdepth=5):
    if depth > maxdepth:
        return
    try:
        name = ctrl.Name
        ctype = ctrl.ControlType
        rect = ctrl.BoundingRectangle
    except Exception:
        return
    key = (name, str(ctype))
    if name and key not in seen:
        seen[key] = True
        indent = "  " * depth
        print(f"{indent}[{ctype}] {name[:55]!r} {rect}")
    for child in ctrl.GetChildren():
        walk(child, depth + 1, maxdepth)


walk(w, 0, 4)
print("--- 唯一控件数", len(seen))
