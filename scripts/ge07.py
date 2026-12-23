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

LAUNCHER = "219d4a10dc4e12b6ef3b85e2433c6b2ccd22b2e4"
URL = "https://github.com/123456789qwaszx/ked-launcher.git"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def prepare_launcher(parent, work):
    # 로컬에 커밋이 있으면 추적 파일만 쓴다. 다른 브랜치·미커밋 파일은 그대로 둔다.
    repo = parent / "ked-launcher"
    if not (repo / ".git").exists() or subprocess.run(
            ["git", "cat-file", "-e", LAUNCHER + "^{commit}"], cwd=repo,
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode:
        repo = work / "fetch"
        subprocess.run(["git", "init", "--quiet", str(repo)], check=True)
        subprocess.run(["git", "fetch", "--no-tags", "--depth=1", URL, LAUNCHER], cwd=repo, check=True)
    archive = work / "launcher.zip"
    subprocess.run(["git", "archive", "--format=zip", "-o", str(archive), LAUNCHER], cwd=repo, check=True)
    source = work / "ked-launcher"
    with zipfile.ZipFile(archive) as files:
        files.extractall(source)
    return source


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


def verify_scene(reports, story):
    # 무음 시크와 일반 미리보기를 구분한다. 동일 보고의 배경·인물·스탯·조건을 대조한다.
    def finite(n):
        return type(n) in (int, float) and math.isfinite(n)

    summer = story == "summer_frequency"
    line = "line:sf01_004" if summer else "line:db01_005"
    for report in reports:
        scene = report.get("scene")
        if (not scene or report.get("story") != story or report.get("line") != line
                or report.get("mode") != "preview"):
            continue
        camera = scene.get("camera") or {}
        if not all(finite(camera.get(key)) for key in ("x", "y", "zoom", "roll")):
            continue
        if summer:
            if scene.get("background") == "booth_listen" and scene.get("bgm") == "shore":
                return
            continue
        if (report.get("design", {}).get("state") != "displayed" or
                scene.get("background") != "bazaar_street_day" or scene.get("bgm") != "bazaar_theme"):
            continue
        if not any(slot.get("slot") == "maru_a" and slot.get("character") == "maru"
                   and slot.get("place") == "stage00" and slot.get("sprite") == "a/06"
                   and slot.get("visible") is True
                   and all(finite(slot.get(k)) for k in ("depth", "x", "y", "scale", "rotation"))
                   for slot in scene.get("slots", [])):
            continue
        if (scene.get("stats", {}).get("trust") == 0 and
                scene.get("conditions", {}).get("yarn/dune_bazaar_01_camp_2_tip") is False):
            return
    raise ValueError(f"{story} · {line}의 배경·BGM·카메라와 작품별 장면 보고를 확인하세요.")


def verify_capture(qa):
    for log, story in (("studioHome", "summer_frequency"), ("bazaar", "dune_bazaar")):
        verify_scene(json.loads((qa / (log + ".reports.json")).read_text(encoding="utf-8")), story)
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
    parser.add_argument("--legacy-interop", action="store_true", help="219d4a1과의 송수신도 별도로 검사")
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
    if args.legacy_interop:
        with tempfile.TemporaryDirectory(prefix="ked-ge07-") as folder:
            interop(prepare_launcher(project.parent, Path(folder)), "legacy-fixture-reports.json")
        info["legacyInterop"] = LAUNCHER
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
    fingerprint = (package / "ked-template.sha256").read_text(encoding="ascii").strip()
    with zipfile.ZipFile(archive) as files:
        require(hashlib.sha256(files.read("ked-template.json")).hexdigest() == fingerprint, "Manifest mismatch")
        require("Player/dialogue-qa.png" not in files.namelist(), "QA asset in release")
    info.update(status="windows-capture-passed", version=package.name, manifestSha256=fingerprint,
                archive=str(archive.relative_to(stage)), qa=str(qa.relative_to(output)))
    (stage / "templates").rename(output / "templates")
    summary.write_text(json.dumps(info, indent=2), encoding="utf-8")
    print("GE07", output / info["archive"], fingerprint)
