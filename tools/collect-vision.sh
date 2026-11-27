#!/usr/bin/env bash
# collect-vision.sh —— 把视觉域（VM.Start + 65 个 Plugin.*）部署产物收集进 GP 运行目录
#
# 用法：bash tools/collect-vision.sh [Debug|Release]
# 作用：
#   1. WhTechGP.VisionHost(VM.Start) 输出 → <GP输出>/Plugins/（剔除 GP 平台自身程序集）
#   2. 全部 65 个 Plugin.* 输出 → <GP输出>/Plugins/
#   3. OpenCV 原生库 + ZMotion 原生库 → <GP输出>/（exe 根目录，P/Invoke 探测路径）
#
# 构建顺序要求：先整体构建 WhTechGP.sln（确保 65 个插件全部编译完成），再运行本脚本。

set -euo pipefail

CONFIG="${1:-Debug}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VISION="$ROOT/src/WhTechGP.Vision"
DEST="$ROOT/src/WhTechGP.Presentation/bin/$CONFIG/net8.0-windows"
PLUGDIR="$DEST/Plugins"

TF="net8.0-windows"

echo "== 目标目录: $DEST"
mkdir -p "$PLUGDIR"

# 排除清单：GP 平台自身程序集不能进 Plugins（与宿主 exe 根的副本重复且可能版本漂移）
EXCLUDE=(WhTechGP.Application WhTechGP.Core WhTechGP.Domain WhTechGP.Infrastructure WhTechGP.Docking WhTechGP.Presentation)

copy_skip_gp() {
  # $1 = 源目录
  local src="$1"
  if [ ! -d "$src" ]; then return 0; fi
  local f name base
  for f in "$src"/*; do
    name="$(basename "$f")"
    base="${name%.*}"
    skip=0
    for ex in "${EXCLUDE[@]}"; do
      if [[ "$base" == "$ex" ]]; then skip=1; break; fi
    done
    if [ $skip -eq 1 ]; then continue; fi
    if [ -d "$f" ]; then
      # 语言资源目录偶尔被扫描/索引进程短暂占用，不要因为单个 DLL 失败中断整包收集
      cp -r "$f" "$PLUGDIR/" 2>/dev/null || true
    else
      cp -u "$f" "$PLUGDIR/" 2>/dev/null || true
    fi
  done
}

echo "== 1/3 视觉宿主 VM.Start 输出 → Plugins/"
copy_skip_gp "$VISION/WhTechGP.VisionHost/bin/$CONFIG/$TF"

echo "== 2/3 65 个视觉插件输出 → Plugins/"
count=0
for pdbin in "$VISION"/Plugins/*/*/bin/$CONFIG/$TF; do
  [ -d "$pdbin" ] || continue
  copy_skip_gp "$pdbin"
  count=$((count+1))
done
echo "   已收集 $count 个插件输出目录"

# 2.5 三方 SDK 依赖补齐：相机/轴卡插件对厂商 SDK（GxIAPINET、Basler.Pylon、MVSDK…）
# 是 Private=false 引用，构建不会复制；缺了就会在运行时抛 ReflectionTypeLoadException，
# 表现为「插件加载失败」整块不可用。这里把 libs 下 Plugins 目录还没有的 DLL 补进去。
sdk_count=0
if [ -d "$VISION/libs" ]; then
  for sdkdll in "$VISION"/libs/*.dll; do
    [ -f "$sdkdll" ] || continue
    sdkname="$(basename "$sdkdll")"
    if [ ! -f "$PLUGDIR/$sdkname" ]; then
      cp -u "$sdkdll" "$PLUGDIR/" && sdk_count=$((sdk_count+1))
    fi
  done
fi
echo "   补齐三方 SDK 依赖 $sdk_count 个"

echo "== 3/3 原生库 → exe 根目录"
# OpenCvSharpExtern 与 ffmpeg 运行库：P/Invoke 默认探测 exe 目录
cp -u "$VISION"/libs/x64/OpenCvSharpExtern.dll "$DEST/" 2>/dev/null || true
cp -u "$VISION"/libs/x64/opencv_videoio_ffmpeg4100_64.dll "$DEST/" 2>/dev/null || true
# OpenCvSharpExtern 的依赖库与 ZMotion 原生库：原版部署目录（OutputExe 根）里收集
OLD_OUT="/d/WorkBuddy/VS2022MachineVision/OutputExe"
for native in libiomp5md.dll hcanvas.dll zauxdll.dll zmotion.dll OpenCvSharpExtern.dll opencv_videoio_ffmpeg4100_64.dll; do
  [ -f "$OLD_OUT/$native" ] && cp -u "$OLD_OUT/$native" "$DEST/" || true
done
# SQLite 原生（net8 包通常自带，兜底）
mkdir -p "$DEST/x64"
[ -f "$OLD_OUT/x64/SQLite.Interop.dll" ] && cp -u "$OLD_OUT/x64/SQLite.Interop.dll" "$DEST/x64/" || true

# HMI 设计器 (ICSharpCode.WpfDesign) 按相对路径 themes/*.cur 加载光标，需放到 exe 根
mkdir -p "$DEST/themes"
if [ -d "$VISION/ICSharpCode.AvalonEdit/themes" ]; then
  cp -u "$VISION/ICSharpCode.AvalonEdit/themes"/* "$DEST/themes/" 2>/dev/null || true
fi
# 其他可能的 themes 目录（Plugin.* 内）
for curdir in "$VISION"/ICSharpCode.WpfDesign*/themes "$VISION"/UIDesign/themes; do
  [ -d "$curdir" ] && cp -u "$curdir"/* "$DEST/themes/" 2>/dev/null || true
done

# DockView 默认四区布局配置：原版靠它恢复工具箱/流程栏/日志/图像窗口分区。
# 放到 GP 部署的 ConfigFile 目录（FilePaths.ConfigFilePath 按 CWD 解析）。
mkdir -p "$DEST/ConfigFile"
for layout in DefaultDockLayout.config DockLayout.config; do
  if [ -f "$OLD_OUT/ConfigFile/$layout" ]; then
    cp -f "$OLD_OUT/ConfigFile/$layout" "$DEST/ConfigFile/$layout"
    echo "   [OK] ConfigFile/$layout"
  fi
done
# HMI 设计器/主界面依赖的现场资源：模板、Logo、区域配置、用户配置、模拟底图。
# 缺 UIDesignTemplate.xaml 会让设计器拿到空文档 → 点工具箱工具空引用；
# 缺 Logo.png 会在加载系统配置时抛 FileNotFoundException。
for asset in UIDesignTemplate.xaml Logo.png Regions.xml UserConfig.xml Background.bmp; do
  if [ ! -s "$DEST/ConfigFile/$asset" ] && [ -s "$OLD_OUT/ConfigFile/$asset" ]; then
    cp -f "$OLD_OUT/ConfigFile/$asset" "$DEST/ConfigFile/$asset"
    echo "   [OK] ConfigFile/$asset"
  fi
done

echo "== 完成。插件目录文件数：$(ls "$PLUGDIR" | wc -l)"
echo "== 校验关键文件："
for f in VM.Start.dll OpenCvDotNet.dll OpenCvSharp.dll EventMgrLib.dll; do
  if [ -f "$PLUGDIR/$f" ]; then echo "   [OK] Plugins/$f"; else echo "   [缺失] Plugins/$f"; fi
done
# 只数 .dll：目录里每个插件还有同名 .pdb/.json，按 "Plugin." 前缀数会得到约三倍的数字，校验等于没校验。
# 65 = 6 个相机（含 Plugin.CameraVirtual）+ 2 个轴卡（含 Plugin.MotionVirtual）
#      + 1 个激光器（Plugin.LaserVirtual）+ 模块插件等。
n=$(ls "$PLUGDIR" 2>/dev/null | grep -c "^Plugin\..*\.dll$" || true)
echo "   Plugin.*.dll 数量: $n / 65"
