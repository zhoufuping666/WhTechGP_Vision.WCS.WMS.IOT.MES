#!/usr/bin/env bash
# 全量复验：用正确的插件目录（bin/Plugins）逐个跑演示方案，汇总每个模块的真实结果。
# 关键点：pluginsDir 必须是 bin/<配置>/Plugins，否则 Plugin.GrabImage 等视觉模块解析不到，
# 方案连反序列化都过不去（表现为 Unable to load type）。
set -u
ROOT=/d/WorkBuddy/WhTechGP
RUN="$ROOT/tools/FlowCompare/NewRunner/bin/Debug/net8.0-windows/FlowCompare.New.exe"
RT="D:/WorkBuddy/WhTechGP/src/WhTechGP.Presentation/bin/Debug/net8.0-windows"
PL="$RT/Plugins"
OUT="$ROOT/demo-assets/_verify"
mkdir -p "$OUT"
export FLOWCOMPARE_SHOW_WINDOW=1

pass=0; fail=0
: > "$OUT/summary.txt"

for vm in "$ROOT"/demo-assets/demo-schemes/*.vm; do
  base=$(basename "$vm" .vm)
  img=$(python - "$ROOT/demo-assets/roi-config.json" "$base" <<'PY'
import json,sys
cfg=json.load(open(sys.argv[1],encoding='utf-8'))
base=sys.argv[2]
for cat,items in cfg.items():
    for it in items:
        if base in (f"{cat}_{it['name']}", f"{cat}_{it['name']}_crop"):
            print(it['simPath'].replace('\\','/')); sys.exit()
print("")
PY
)
  if [ -z "$img" ] || [ ! -f "$img" ]; then
    echo "MISS  $base  (找不到对应仿真图)" >> "$OUT/summary.txt"
    fail=$((fail+1)); continue
  fi
  log="$OUT/$base.log"
  "$RUN" "$vm" "$img" "$OUT/$base.json" "$RT" "$PL" "$base" >/dev/null 2>&1
  rc=$?
  # 只取“输出摘要”之后的模块结果行，避免把诊断行混进来
  key=$(awk '/---- 输出摘要 ----/{f=1;next} /结果已写出/{f=0} f' "$log" 2>/dev/null | tr -d '\r' | tr '\n' '|')
  if [ $rc -eq 0 ]; then
    echo "OK|$base|$key" >> "$OUT/summary.txt"; pass=$((pass+1))
  else
    echo "FAIL|$base|rc=$rc|$key" >> "$OUT/summary.txt"; fail=$((fail+1))
  fi
done

echo "----- pass=$pass fail=$fail -----" >> "$OUT/summary.txt"
echo "pass=$pass fail=$fail"
