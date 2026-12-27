"""R03: real st composition, failure cases and local Player ZIP round trip."""
import argparse
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import time
import uuid
import zipfile

from classic_assets import ROOT, bundle, check_zip, tools, validate


def expect_failure(label, action, reason):
    try:
        action()
    except (ValueError, subprocess.CalledProcessError) as error:
        if reason and reason not in str(error):
            raise
        print("REJECT", label, flush=True)
        return
    raise AssertionError("Unexpected acceptance: " + label)


def prepare(out, work):
    package, = (out / "templates/ked-template-classic").glob("*/template")
    archive, = package.parent.glob("*.zip")
    check_zip(archive)
    manifest = package / "ked-template.json"
    policy = bundle.read(manifest)
    work.mkdir(parents=True)
    bundle.write(work / "original.json", {"manifest": bundle.digest(manifest), "zip": bundle.digest(archive)})
    project = work / "한글 작품"
    bundle.materialize(package / "Starter", project, policy, bundle.digest(manifest))
    fixture = bundle.read(ROOT.parent / "ked-launcher/docs/R03/fixtures/keys.json")
    sources = ["backgrounds/booth_listen.png", "backgrounds/evening.png", "audio/tune.wav", "audio/shore.wav",
               "portraits/maru/a/02.png", "backgrounds/booth.png", "emojis/love.png", "cutin-panels/panel_rain.png"]
    for (_, path, _), source in zip(fixture["valid"], sources, strict=True):
        target = project / path
        target.parent.mkdir(parents=True, exist_ok=True)
        original = project / "assets" / source
        if not original.exists():
            original = ROOT / "sample-project/assets" / source
        shutil.copyfile(original, target)

    stage = project / "story/staging"
    yarn, = stage.glob("*.yarn")
    text = yarn.read_text(encoding="utf8").replace("bg_main booth_listen", "bg_main school/room")
    text = text.replace("bgm shore 0.8s", "bgm summer 0.5s>>\n<<at in slot s1>>\n<<at in cast s1 mina a 1>>\n<<at in place s1 3u 0.5u 0fr")
    text = text.replace("<<at start shot_zoom 2 ", "<<at start bg_sprite bg_main night/room>>\n<<at start shot_zoom 2 ")
    yarn.write_text(text.replace("sfx tune", "sfx se/bell"), encoding="utf8", newline="\n")
    # Packages omit hidden authoring receipts. Preserve the packaged Yarn outside the output folder.
    (project / "game/script" / yarn.name).rename(work / "packaged.yarn")
    (work / "compose.json").write_bytes(tools("compose", stage))
    usage = work / "usage.json"
    usage.write_bytes(tools("assets", project))
    validate(project, usage)
    found = {(u["resolved"]["kind"], u["resolved"]["key"]) for u in bundle.read(usage)["uses"] if u["resolved"]}
    for kind, _, key in fixture["valid"][:5]:
        bundle.check((kind, key) in found, key)
    target = project / "game/script" / yarn.name
    before = target.read_bytes()
    target.write_bytes(before + b"\n")
    expect_failure("stale", lambda: validate(project, usage), None)
    target.write_bytes(before.replace(b"bgm summer ", b"bgm audio/summer "))
    expect_failure("legacy audio", lambda: tools("assets", project), "audio/summer")
    target.write_bytes(before)
    night = project / "assets/backgrounds/night/Room.png"
    school = project / "assets/backgrounds/School/Room.PNG"
    bundle.check(bundle.digest(school) != bundle.digest(night), "identical images")
    night.rename(work / "removed.png")
    expect_failure("missing night/room", lambda: validate(project, usage), None)
    (work / "removed.png").rename(night)
    face = project / "assets/portraits/Mina/a/1.png"
    other = face.with_name("01.png")
    shutil.copyfile(face, other)
    expect_failure("1 and 01", lambda: validate(project, usage), None)
    other.unlink()
    spec = project / "game/template-assets.json"
    data = bundle.read(spec)
    spec.rename(work / "spec.json")
    expect_failure("no declaration", lambda: validate(project, usage), None)
    data["assets"].append(data["assets"][0])
    bundle.write(spec, data)
    expect_failure("duplicate declaration", lambda: validate(project, usage), None)
    (work / "spec.json").replace(spec)
    emoji = project / "game/emojis.json"
    missing = project / "assets/emojis/한글/Heart.PNG"
    frame = {"channel": "sprite", "keys": [{"f": 0, "s": "한글/heart"}]}
    bundle.write(emoji, {"schema": "emojis/2", "emojis": [{"name": "test", "rigs": [{"sprite": "red/heart"}],
                 "clips": [{"name": "main", "tracks": [frame]}]}]})
    expect_failure("sprite frame", lambda: validate(project, usage), None)
    missing.parent.mkdir()
    shutil.copyfile(project / "assets/emojis/red/heart.png", missing)
    validate(project, usage)
    shutil.copyfile(package / "Starter/game/emojis.json", emoji)
    validate(project, usage)
    # Local distribution test only. No Launcher signing, install or release.
    info = bundle.read(project / "ked-project.json")
    info["distribution"] = True
    with zipfile.ZipFile(work / "player.zip", "x", zipfile.ZIP_DEFLATED) as z:
        z.writestr("Content/test/ked-project.json", json.dumps(info, ensure_ascii=False).encode())
        for source, prefix in [(package / "Player", "Player"), (project / "assets", "Content/test/assets"),
                               (project / "game", "Content/test/game")]:
            for name in bundle.files(source):
                z.write(source / name, prefix + "/" + name)
    with zipfile.ZipFile(work / "player.zip") as z:
        z.extractall(work / "unpacked")
    copy = work / "unpacked/Content/test"
    for _, path, _ in fixture["valid"]:
        bundle.check(bundle.digest(project / path) == bundle.digest(copy / path), path)
    print("PASS ZIP", bundle.digest(work / "player.zip"))


def probe(player, project, log):
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        listener.listen(1)
        listener.settimeout(45)
        session, request = uuid.uuid4().hex, uuid.uuid4().hex
        ticket = f"{listener.getsockname()[1]}:{session}:{request}"
        proc = subprocess.Popen([str(player), "--project", str(project), "--ked-launch", "previewStart",
                                 "-logFile", str(log), "-screen-fullscreen", "0"], cwd=player.parent,
                                env=dict(os.environ, KED_STUDIO_READING=ticket))
        try:
            conn, _ = listener.accept()
            reports = []
            with conn:
                conn.settimeout(15)
                for n, key in enumerate(("school/room", "night/room"), 1):
                    line = f"line:sf01_{n:03d}"
                    if n == 2:
                        request = uuid.uuid4().hex
                        temp = project / ".ked/next.tmp"
                        bundle.write(temp, dict(kedLaunch="previewLine", studioRequest=request, previewLine=line))
                        temp.replace(project / ".ked/player-request.json")
                    deadline = time.monotonic() + 35
                    while time.monotonic() < deadline:
                        msg = bundle.read_frame(conn)
                        bundle.reply(conn)
                        bundle.check(msg["session"] == session and msg["pid"] == proc.pid and
                                     msg["projectId"] == bundle.read(project / "ked-project.json")["projectId"], "identity")
                        scene = msg.get("scene") or {}
                        if msg["request"] != request or msg["line"] != line:
                            continue
                        reports.append(scene)
                        bundle.write(log.with_suffix(".json"), reports)
                        if scene.get("background") == key and scene.get("bgm") == "summer":
                            print("PASS", line, key, scene["bgm"], flush=True)
                            break
                    else:
                        raise TimeoutError(key)
        finally:
            if proc.poll() is None:
                subprocess.run(["powershell.exe", "-NoProfile", "-Command",
                                f"(Get-Process -Id {proc.pid}).CloseMainWindow()"], timeout=10)
                proc.wait(timeout=20)
        bundle.check(proc.returncode == 0, "Player exit")


def play(out, work):
    package, = (out / "templates/ked-template-classic").glob("*/template")
    archive, = package.parent.glob("*.zip")
    source = work / "한글 작품"
    probe(package / "Player/KedPlayer.exe", source, work / "before.log")
    # Only a separate studio copy can return display reports. Leave distribution untouched.
    copy = work / "압축 해제 시험"
    shutil.copytree(work / "unpacked/Content/test", copy)
    shutil.copyfile(source / "ked-project.json", copy / "ked-project.json")
    probe(work / "unpacked/Player/KedPlayer.exe", copy, work / "after.log")
    bundle.check(bundle.read(work / "original.json") == {
        "manifest": bundle.digest(package / "ked-template.json"), "zip": bundle.digest(archive)}, "source changed")
    print("PASS original hashes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=("prepare", "play"))
    parser.add_argument("output", type=Path)
    parser.add_argument("work", type=Path)
    args = parser.parse_args()
    (prepare if args.mode == "prepare" else play)(args.output.resolve(), args.work.resolve())
