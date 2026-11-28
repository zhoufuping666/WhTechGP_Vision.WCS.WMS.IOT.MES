#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""构建并打包 WhTechGP 15 天试用发布包。

步骤：
  1. dotnet build WhTechGP.sln -c Release
  2. 以 bin/Debug 运行时目录为底稿（含 OpenCV 原生库/第三方库），
     再用每个工程 bin/Release 的自有 DLL 覆盖，确保发布包走 Release 授权分支。
  3. 用 .NET Reactor 对所有「解决方案自有」DLL/EXE 批量加固。
  4. 复制演示图片、26 个方案、功能说明文档、截图，生成 SHA-256 清单与 zip。

用法：
  python tools/release_trial_pack.py --out release/WhTechGP_Trial15_20261128
  python tools/release_trial_pack.py --stage-only --no-protect --out <dir>
"""
from __future__ import annotations

import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
SLN = REPO / "WhTechGP.sln"
PRESENTATION = REPO / "src" / "WhTechGP.Presentation"
DEBUG_RUNTIME = PRESENTATION / "bin" / "Debug" / "net8.0-windows"
REACTOR = Path(r"D:\Program Files (x86)\Eziriz\.NET Reactor\dotNET_Reactor.Console.exe")

EXCLUDE_FROM_DEBUG = {
    "configfile", "recipe", "shots", "logs",
}
EXCLUDE_FILE_PREFIXES = (
    "selfcheck", "clicknav", "vision-diag", "paramwinprobe",
)
EXCLUDE_FILE_SUFFIXES = (
    ".pdb", ".log", ".runtimeconfig.dev.json",
)
EXCLUDE_EXACT_FILES = {
    "whtechgp.db-shm", "whtechgp.db-wal",
}

# .NET Reactor 参数：保留公共类型名和公共成员名，避免反射插件加载、XAML 绑定、
# BinaryFormatter .vm 反序列化被改名打断；其余做控制流/字符串/资源/反篡改加固。
REACTOR_ARGS = [
    "-nodialog", "-q", "-licensed",
    "-obfuscation", "1",
    "-obfuscate_public_types", "0",
    "-exclude_types", "1",
    "-exclude_methods", "1",
    "-exclude_fields", "1",
    "-exclude_enums", "1",
    "-exclude_events", "1",
    "-naming", "standard",
    "-control_flow", "1",
    "-flow_level", "5",
    "-stringencryption", "1",
    "-hide_calls", "1",
    "-antitamp", "1",
    "-suppressildasm", "1",
    "-resourceencryption", "1",
    "-resourcecompression", "normal",
    "-necrobit", "0",
    "-virtualization", "0",
    "-nativeexe", "0",
    "-internalization", "0",
    "-declarative_protection", "0",
    "-mapping_file", "0",
    "-compression", "1",
]


def run(cmd, cwd=None, check=True):
    print("+", " ".join(str(x) for x in cmd), flush=True)
    p = subprocess.run([str(x) for x in cmd], cwd=cwd, text=True,
                       stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if p.stdout:
        print(p.stdout.rstrip(), flush=True)
    if check and p.returncode != 0:
        raise SystemExit(f"命令失败（{p.returncode}）：{cmd[0]}")
    return p.returncode


def parse_sln_projects():
    text = SLN.read_text(encoding="utf-8-sig", errors="ignore")
    pattern = re.compile(
        r'Project\("\{FAE04EC0-[^}]+\}"\)\s*=\s*"([^"]+)",\s*"([^"]+\.csproj)"')
    result = []
    for name, rel in pattern.findall(text):
        result.append((name, (REPO / rel.replace("\\", "/")).resolve()))
    return result


def project_output(csproj: Path, configuration="Release"):
    text = csproj.read_text(encoding="utf-8-sig", errors="ignore")
    m = re.search(r"<AssemblyName>([^<]+)</AssemblyName>", text)
    assembly = m.group(1).strip() if m else csproj.stem

    tfms = []
    m = re.search(r"<TargetFrameworks>([^<]+)</TargetFrameworks>", text)
    if m:
        tfms = [x.strip() for x in m.group(1).split(";") if x.strip()]
    else:
        m = re.search(r"<TargetFramework>([^<]+)</TargetFramework>", text)
        if m:
            tfms = [m.group(1).strip()]

    output_type = None
    m = re.search(r"<OutputType>([^<]+)</OutputType>", text)
    if m:
        output_type = m.group(1).strip().lower()

    for tfm in tfms:
        for ext in (".dll", ".exe"):
            candidate = csproj.parent / "bin" / configuration / tfm / f"{assembly}{ext}"
            if candidate.exists():
                return assembly, candidate, output_type
    return assembly, None, output_type


def copy_debug_runtime(stage: Path):
    if not DEBUG_RUNTIME.exists():
        raise SystemExit(f"缺少 Debug 运行时目录：{DEBUG_RUNTIME}")
    for src in DEBUG_RUNTIME.rglob("*"):
        rel = src.relative_to(DEBUG_RUNTIME)
        top = rel.parts[0].lower() if len(rel.parts) > 1 else ""
        name = src.name.lower()
        if src.is_dir():
            if top in EXCLUDE_FROM_DEBUG:
                continue
            (stage / rel).mkdir(parents=True, exist_ok=True)
            continue
        if top in EXCLUDE_FROM_DEBUG:
            continue
        if name in EXCLUDE_EXACT_FILES:
            continue
        if name.startswith(EXCLUDE_FILE_PREFIXES) or name.endswith(EXCLUDE_FILE_SUFFIXES):
            continue
        dst = stage / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)


def collect_own_outputs():
    own = []
    for name, csproj in parse_sln_projects():
        if not csproj.exists():
            print(f"[跳过] 工程文件不存在：{csproj}")
            continue
        assembly, out, output_type = project_output(csproj)
        if out is None:
            print(f"[跳过] 无 Release 产物：{csproj}")
            continue
        # 视觉插件是独立菜单项，部署到 Plugins 子目录；其余进根目录。
        is_vision_plugin = "WhTechGP.Vision/Plugins/" in str(csproj).replace("\\", "/")
        # 签发工具含私钥调用逻辑，不进入客户发布包。
        is_signer = "LicenseSigner" in name or "SecurityCheck" in name
        if is_signer:
            continue
        own.append({
            "name": name,
            "assembly": assembly,
            "source": out,
            "is_vision_plugin": is_vision_plugin,
            "output_type": output_type,
        })
    return own


def copy_release_outputs(stage: Path, own):
    copied = []
    for item in own:
        dst_dir = stage / "Plugins" if item["is_vision_plugin"] else stage
        dst_dir.mkdir(parents=True, exist_ok=True)
        dst = dst_dir / item["source"].name
        shutil.copy2(item["source"], dst)
        copied.append(dst)
    return copied


def trim_runtime(stage: Path):
    """去掉重复依赖和非 win-x64 运行时，保证 Gitee Release 单附件 <100MB。"""
    def digest(path: Path):
        h = hashlib.sha256()
        with path.open("rb") as f:
            for chunk in iter(lambda: f.read(1024 * 1024), b""):
                h.update(chunk)
        return h.hexdigest()

    # Plugins 里大量 DLL 是 VisionHost CopyLocalLockFileAssemblies 带进来的重复副本。
    # 宿主根目录已有同哈希文件，App.RegisterPluginDirectoryResolver 会按程序集名解析，删副本不影响加载。
    root_hashes = {}
    for p in stage.iterdir():
        if p.is_file():
            root_hashes[p.name] = digest(p)

    plugin_dir = stage / "Plugins"
    removed = 0
    if plugin_dir.exists():
        for p in list(plugin_dir.rglob("*")):
            if p.is_file() and p.name in root_hashes:
                try:
                    if digest(p) == root_hashes[p.name]:
                        p.unlink()
                        removed += 1
                except OSError:
                    pass
        # 原生依赖按 RID 从宿主 runtimes 目录解析，插件目录下整棵 runtimes 可删。
        sub = plugin_dir / "runtimes"
        if sub.exists():
            shutil.rmtree(sub)
            removed += 1

    # 发布目标固定 win-x64；其它 RID 的 SQLite/串口原生库对客户无用。
    runtimes = stage / "runtimes"
    if runtimes.exists():
        for child in list(runtimes.iterdir()):
            if child.is_dir() and child.name not in ("win-x64", "win"):
                shutil.rmtree(child)
                removed += 1

    # x64 目录里的 SQLite.Interop.dll 与 runtimes/win-x64/native 重复。
    x64 = stage / "x64"
    if x64.exists():
        shutil.rmtree(x64)
        removed += 1

    # 老版语言目录（ja / ko / ru 等）与当前 8 语言卫星目录（ja-JP / ko-KR 等）重复。
    keep_languages = {
        "de-DE", "en-US", "ja-JP", "ko-KR", "ru-RU", "zh-CN", "zh-TW",
        "zh-Hans", "zh-Hant", "zh", "en",
    }
    for child in list(stage.iterdir()):
        if child.is_dir() and len(child.name) <= 5 and child.name not in keep_languages \
                and child.name.lower() not in ("plugins", "runtimes", "demoimages", "demoschemes", "文档"):
            # 只删看起来像卫星程序集目录的两字母/ll-DD 目录
            if re.fullmatch(r"[a-z]{2}(-[A-Za-z]{2,4})?", child.name):
                shutil.rmtree(child)
                removed += 1

    for name in ("shots-dlg", "shots-dlg-final", "shots"):
        p = stage / name
        if p.exists():
            shutil.rmtree(p)
            removed += 1

    print(f"[瘦身] 删除 {removed} 个重复/无关文件目录")


def protect(stage: Path, targets):
    if not REACTOR.exists():
        raise SystemExit(f"找不到 .NET Reactor：{REACTOR}")
    targets = [t for t in targets if t.exists()]
    log = stage / "_reactor.log"
    protected = 0
    with log.open("w", encoding="utf-8") as fh:
        for target in targets:
            tmp = target.with_suffix(target.suffix + ".protected")
            if tmp.exists():
                tmp.unlink()
            cmd = [REACTOR, "-file", target, "-targetfile", tmp,
                   "-logfile", log] + REACTOR_ARGS
            p = subprocess.run([str(x) for x in cmd], text=True,
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            if p.returncode != 0 or not tmp.exists() or tmp.stat().st_size == 0:
                fh.write(f"[失败] {target.name}: rc={p.returncode}\n{p.stdout}\n")
                raise SystemExit(f".NET Reactor 加固失败：{target}")
            tmp.replace(target)
            protected += 1
            fh.write(f"[通过] {target.relative_to(stage)}\n")
    print(f"[加固] {protected} 个自有 DLL/EXE 已处理，日志：{log}")


def copy_docs(stage: Path):
    assets = [
        (REPO / "demo-assets" / "DemoImages", stage / "DemoImages"),
        (REPO / "demo-assets" / "demo-schemes", stage / "DemoSchemes"),
        (REPO / "demo-assets" / "演示手册.md", stage / "文档" / "演示手册.md"),
        (REPO / "demo-assets" / "图片来源与授权.md", stage / "文档" / "图片来源与授权.md"),
        (REPO / "gitee-showcase" / "screenshots", stage / "文档" / "screenshots"),
        (REPO / "gitee-showcase" / "软件功能说明与推广手册.md", stage / "文档" / "软件功能说明与推广手册.md"),
        (REPO / "docs" / "ThirdPartyNotices.md", stage / "文档" / "ThirdPartyNotices.md"),
        (REPO / "TRIAL_LICENSE.md", stage / "文档" / "TRIAL_LICENSE.md"),
        (REPO / "database" / "init.sql", stage / "文档" / "init.sql"),
    ]
    for src, dst in assets:
        if not src.exists():
            print(f"[跳过] 素材不存在：{src}")
            continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        if src.is_dir():
            if dst.exists():
                shutil.rmtree(dst)
            shutil.copytree(src, dst)
        else:
            shutil.copy2(src, dst)


def sha256_file(path: Path):
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def write_manifest(stage: Path, own_count: int, protected: bool):
    lines = [
        "# WhTechGP 15 天试用发布包",
        "",
        f"- 试用期限：首次安装/启动起 15 个自然日",
        f"- 解决方案自有 DLL/EXE：{own_count} 个",
        f"- .NET Reactor 加固：{'已执行' if protected else '未执行（调试构建）'}",
        "- 默认账号：admin / admin123",
        "",
        "## 文件 SHA-256",
        "",
    ]
    for p in sorted(stage.rglob("*")):
        if p.is_file() and p.suffix.lower() not in (".zip", ".sha256"):
            lines.append(f"{sha256_file(p)}  {p.relative_to(stage).as_posix()}")
    (stage / "SHA256.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")


def make_zip(stage: Path, zip_path: Path):
    if zip_path.exists():
        zip_path.unlink()
    zip_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for p in sorted(stage.rglob("*")):
            if p.is_file():
                z.write(p, p.relative_to(stage).as_posix())
    print(f"[打包] {zip_path} ({zip_path.stat().st_size / 1024 / 1024:.1f} MB)")
    print(f"[SHA256] {sha256_file(zip_path)}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True, help="发布包输出目录")
    ap.add_argument("--stage-only", action="store_true", help="只构建暂存目录，不生成 zip")
    ap.add_argument("--no-build", action="store_true", help="跳过 dotnet build")
    ap.add_argument("--no-protect", action="store_true", help="跳过 .NET Reactor（仅调试）")
    args = ap.parse_args()

    stage = Path(args.out).resolve()
    if stage.exists():
        shutil.rmtree(stage)
    stage.mkdir(parents=True)

    if not args.no_build:
        run(["dotnet", "build", str(SLN), "-c", "Release", "-v", "minimal"], cwd=REPO)

    copy_debug_runtime(stage)
    own = collect_own_outputs()
    targets = copy_release_outputs(stage, own)
    print(f"[自有程序集] {len(targets)} 个")

    trim_runtime(stage)
    copy_docs(stage)

    protected = False
    if not args.no_protect:
        protect(stage, targets)
        protected = True

    write_manifest(stage, len(targets), protected)
    if not args.stage_only:
        make_zip(stage, stage.with_suffix(".zip"))


if __name__ == "__main__":
    main()
