"""Classic GE07. 원본 체크아웃과 이미 설치한 게임을 건드리지 않고 새 폴더에만 쓴다."""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import zipfile

def require(condition, message):
    if not condition:
        raise ValueError(message)


def publish(source, output, project, exe, trim=False):
    command = ["dotnet", "publish", project, "-c", "Release", "-r", "win-x64", "--self-contained",
               "-p:PublishSingleFile=true", "-p:EnableCompressionInSingleFile=true",
               "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=none", "-o", str(output)]
    if trim:
        command.append("-p:PublishTrimmed=true")
    subprocess.run(command, cwd=source, check=True)
    binary = output / exe
    with binary.open("rb") as f:
        require(f.read(2) == b"MZ", exe)
        f.seek(60)
        f.seek(struct.unpack("<I", f.read(4))[0])
        require(f.read(6) == b"PE\x00\x00\x64\x86", "Expected Windows x64 " + exe)
    return binary


def booth_visible(report):
    scene = report.get("scene") or {}
    camera = scene.get("camera") or {}
    return (report.get("mode") == "previewLine" and report.get("line") == "line:sf01_004"
            and "story" not in report and scene.get("background") == "booth_listen"
            and scene.get("bgm") == "shore" and all(
                type(camera.get(key)) in (float, int) and math.isfinite(camera[key])
                for key in ("x", "y", "zoom", "roll")))


def verify_capture(qa):
    for source in ("Starter", "sample-project"):
        reports = json.loads((qa / (source + "-studioHome.reports.json")).read_text(encoding="utf-8"))
        require(any(booth_visible(report) for report in reports), source + " · sf01_004 방송실 장면")
    for name, expected in (("16x9", (1600, 900)), ("21x9", (2100, 900)), ("rejected", (2100, 900)),
                           ("repaired", (2100, 900)), ("reset-size", (2100, 900)), ("reset", None)):
        file = qa / "screens" / ("dialogue-" + name + ".png")
        with file.open("rb") as stream:
            header = stream.read(24)
        require(header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR", str(file))
        if expected:
            require(struct.unpack(">II", header[16:24]) == expected, str(file))


def run(project, command, argv):
    parser = argparse.ArgumentParser()
    parser.add_argument("--ge07", action="store_true")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--launcher", type=Path, default=project.parent / "ked-launcher")
    parser.add_argument("--unity", type=Path, default=Path(
        r"C:\Program Files\Unity\Hub\Editor\6000.3.16f1\Editor\Unity.exe"))
    parser.add_argument("--output", type=Path, default=project.parent / "artifacts" / "ge07")
    args = parser.parse_args(argv)
    if not args.check and (os.name != "nt" or not args.unity.is_file()):
        parser.error("Windows 데스크톱과 Unity 6000.3.16f1이 필요합니다. 설치 경로는 --unity로 지정합니다.")
    os.environ["PYTHONUTF8"] = "1"
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=True)
    output = Path(tempfile.mkdtemp(prefix=time.strftime("%Y%m%d-%H%M%S-"), dir=root))
    print("GE07", output, flush=True)
    subprocess.run([*command, "--output", str(output), "--check"], check=True)
    launcher = args.launcher.resolve()
    def git(*args):
        return subprocess.check_output(["git", *args], cwd=launcher, encoding="utf-8").strip()
    info = {"launcher": git("rev-parse", "HEAD"), "launcherModified": bool(git("status", "--porcelain")),
            "status": "source-only"}

    def interop(source, filename):
        subprocess.run(["dotnet", "run", "--project", "tests/LauncherInterop", "-c", "Release",
                        "-p:Launcher=" + str(source), "--", str(output / filename)],
                       cwd=project, check=True)
    interop(launcher, "fixture-reports.json")
    checker = publish(launcher, output / "tools", "tests/TemplateCheck/TemplateCheck.csproj", "TemplateCheck.exe")
    start = publish(launcher, output / "tools", "src/Kl.Start/Kl.Start.csproj", "KedStart.exe", True)
    info["checkerSha256"] = hashlib.sha256(checker.read_bytes()).hexdigest()
    summary = output / "ge07.json"
    summary.write_text(json.dumps(info, indent=2), encoding="utf-8")
    if args.check:
        print("소스·송수신과 검수 도구 준비 완료. Unity 실행은 생략했습니다.")
        return

    # 추가 검수도 통과한 경우에만 templates에 설치본을 공개한다. 실패한 검수 자료는 남긴다.
    stage = output / "inspection"
    subprocess.run([*command, "--unity", str(args.unity.resolve()), "--output", str(stage),
                    "--checker", str(checker), "--ked-start", str(start), "--capture"], check=True)
    qa, = (stage / "qa" / project.name).iterdir()
    verify_capture(qa)
    package, = (stage / "templates" / project.name).iterdir()
    archive, = package.glob("*.zip")
    from classic_assets import check_zip
    check_zip(archive)
    fingerprint = (package / "ked-template.sha256").read_text(encoding="ascii").strip()
    with zipfile.ZipFile(archive) as files:
        require(hashlib.sha256(files.read("ked-template.json")).hexdigest() == fingerprint, "Manifest mismatch")
        require("Player/dialogue-qa.png" not in files.namelist(), "QA asset in release")
    info.update(status="windows-capture-passed", version=package.name, manifestSha256=fingerprint,
                archive=str(archive.relative_to(stage)), qa=str(qa.relative_to(output)))
    (stage / "templates").rename(output / "templates")
    summary.write_text(json.dumps(info, indent=2), encoding="utf-8")
    print("GE07", output / info["archive"], fingerprint)
