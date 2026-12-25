"""Exercise the installed Classic against a disposable L08 fixture with the real manifest pin."""
import argparse
import os
from pathlib import Path
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import uuid

root = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(root.parent / "ked-presentation-runtime/scripts"))
from template_bundle import check, digest, materialize, read, read_frame, reply, write


def run(package, out):
    manifest = package / "ked-template.json"
    policy = read(manifest)
    player = package / policy["executable"]
    out.mkdir(parents=True, exist_ok=True)
    fixture = root.parent / "ked-launcher/docs/L08/fixtures/classic"
    with tempfile.TemporaryDirectory(prefix="야간 열차 ") as tmp, socket.socket() as listener:
        project = Path(tmp) / "목차 시험"
        materialize(package / "Starter", project, policy, digest(manifest))
        shutil.rmtree(project / "game")
        shutil.rmtree(project / "story")
        shutil.copytree(fixture / "game", project / "game")
        script = project / "game/script"
        for path in sorted(script.glob("*.progression.json")):
            data = path.read_bytes()
            path.unlink()
            path.write_bytes(data)
        listener.bind(("127.0.0.1", 0))
        listener.listen(1)
        listener.settimeout(45)
        session, request = uuid.uuid4().hex, uuid.uuid4().hex
        ticket = f"{listener.getsockname()[1]}:{session}:{request}"
        proc = subprocess.Popen([str(player), "--project", str(project), "--ked-launch", "previewStart",
                                 "-logFile", str(out / "classic.log"), "-screen-fullscreen", "0"],
                                env=dict(os.environ, KED_STUDIO_READING=ticket), cwd=player.parent)
        reports = []
        try:
            conn, _ = listener.accept()
            with conn:
                conn.settimeout(15)
                for mode, line in [("previewStart", "line:demo_001"), ("previewLine", "line:demo_002"),
                                   ("seek", "line:demo_001")]:
                    if reports:
                        request = uuid.uuid4().hex
                        packet = dict(kedLaunch=mode, studioRequest=request, previewLine=line)
                        if mode == "seek":
                            packet["atUs"] = 600000
                        temp = project / ".ked/request.tmp"
                        write(temp, packet)
                        temp.replace(project / ".ked/player-request.json")
                    deadline = time.monotonic() + 30
                    while time.monotonic() < deadline:
                        msg = read_frame(conn)
                        reply(conn)
                        check(msg["version"] == 2 and msg["session"] == session and msg["pid"] == proc.pid
                              and msg["projectId"] == read(project / "ked-project.json")["projectId"], "identity")
                        if msg["request"] == request and msg["mode"] == mode:
                            check(msg["line"] == line, "wrong line")
                            reports.append(msg)
                            write(out / "classic.json", reports)
                            print(mode, line, flush=True)
                            break
                    else:
                        raise TimeoutError(mode)
        finally:
            if proc.poll() is None:
                subprocess.run(["powershell.exe", "-NoProfile", "-Command",
                                f"(Get-Process -Id {proc.pid}).CloseMainWindow()"], timeout=10)
                proc.wait(timeout=20)
        check(proc.returncode == 0 and "600000us" in (out / "classic.log").read_text(encoding="utf8"), "seek")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("template", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    run(args.template.resolve(), args.output.resolve())
