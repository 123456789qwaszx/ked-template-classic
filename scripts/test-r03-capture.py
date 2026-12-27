"""Run Classic's QA player on fresh copies of both packaged materials."""
from pathlib import Path
import argparse
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(root.parent / "ked-presentation-runtime/scripts"))
import template_bundle as bundle


def main(out, unity):
    package, = (out / "templates/ked-template-classic").glob("*/template")
    manifest = package / "ked-template.json"
    fingerprint = bundle.digest(manifest)
    info = bundle.read(manifest)
    qa = out / "qa-player"
    if unity:
        bundle.build(root, unity, qa, out, True)
    with tempfile.TemporaryDirectory(prefix="Classic 검수 ") as tmp:
        for name in ("Starter", "sample-project"):
            project = Path(tmp) / name
            bundle.materialize(package / name, project, info, fingerprint)
            shots = out / (name + "-screens")
            shots.mkdir()
            bundle.launch(qa, project, info, out / (name + "-capture.log"), shots)
            for key in ("first", "save", "load", "resumed", "ending-a", "ending-b", "album"):
                bundle.check((shots / (key + ".png")).is_file(), name + " " + key)
            print("PASS", name, (shots / "passed.txt").read_text(encoding="utf8"), flush=True)
    bundle.check(bundle.digest(manifest) == fingerprint, "template modified")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("--unity", type=Path, help="Build a fresh qa-player before capture")
    args = parser.parse_args()
    main(args.output.resolve(), args.unity)
