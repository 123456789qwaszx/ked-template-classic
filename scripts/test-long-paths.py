"""Exercise the real Windows Mono Player with a 273-character dialogue image and a deep distribution."""
import argparse
from pathlib import Path
import shutil
import sys

from classic_assets import ROOT, bundle


def main(output, work):
    if sys.platform != "win32":
        raise SystemExit("Requires the Windows Classic package")
    package, = (output / "templates/ked-template-classic").glob("*/template")
    manifest = package / "ked-template.json"
    policy = bundle.read(manifest)
    fingerprint = bundle.digest(manifest)
    work.mkdir(parents=True)

    # Only the image exceeds MAX_PATH in the original failing layout.
    fixture = ROOT / "tests/PlayerRuntime/GE03/all/game/ui"
    image = bundle.read(fixture / "overrides.json")["dialogue"]["image"]
    studio = work / "한글 작품"
    padding = 273 - len(str(studio / image)) - 1
    bundle.check(padding > 0, "Choose a shorter work directory")
    studio /= "s" * padding
    studio.parent.mkdir()
    bundle.materialize(package / "Starter", studio, policy, fingerprint)
    log = work / "studio.log"
    # The common live preview probe checks displayed, rejected, repaired and reset states.
    bundle.launch(package / "Player", studio, policy, log, studio=True)
    print("PASS Studio", len(str(studio / image)), flush=True)

    # Exercise the initial manifest/script read as well as the subsequent asset reads.
    deep = work / "배포 작품"
    while len(str(deep)) < 252:
        deep /= "긴 경로 0123456789"
    deep_studio = deep.with_name("Studio " + deep.name)
    deep.parent.mkdir(parents=True)
    bundle.materialize(package / "Starter", deep_studio, policy, fingerprint)
    bundle.launch(package / "Player", deep_studio, policy, work / "deep-studio.log", studio=True)
    print("PASS deep Studio", len(str(deep_studio / "ked-project.json")), flush=True)

    bundle.materialize(package / "Starter", deep, policy, fingerprint, distribution=True)
    shutil.copytree(fixture, deep / "game/ui")
    log = work / "distribution.log"
    bundle.launch(package / "Player", deep, policy, log)
    trace = log.read_text(encoding="utf8", errors="replace")
    for warning in ("[Dialogue]", "[감상]", "읽지 못했다", "KED_START_REJECTED"):
        bundle.check(warning not in trace, str(log))
    print("PASS distribution", len(str(deep / image)), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path, help="Classic build output")
    parser.add_argument("work", type=Path, help="New directory for temporary projects and logs")
    args = parser.parse_args()
    main(args.output.resolve(), args.work.resolve())
