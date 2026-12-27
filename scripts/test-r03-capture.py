"""Run Classic's QA player on fresh copies of both packaged materials."""
from pathlib import Path
import argparse
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(root.parent / "ked-presentation-runtime/scripts"))
import template_bundle as bundle


def main(out, unity, results):
    package, = (out / "templates/ked-template-classic").glob("*/template")
    manifest = package / "ked-template.json"
    fingerprint = bundle.digest(manifest)
    info = bundle.read(manifest)
    qa = out / "qa-player"
    if unity:
        bundle.build(root, unity, qa, out, True)
    if results is None:
        results = out
    else:
        results.mkdir(parents=True)
    with tempfile.TemporaryDirectory(prefix="Classic 검수 ") as tmp:
        for name in ("Starter", "sample-project"):
            project = Path(tmp) / name
            bundle.materialize(package / name, project, info, fingerprint)
            shots = results / (name + "-screens")
            shots.mkdir()
            log = results / (name + "-capture.log")
            try:
                bundle.launch(qa, project, info, log, shots)
            finally:
                trace = log.read_text(encoding="utf8", errors="replace") if log.exists() else ""
                warnings = [line for line in trace.splitlines()
                            if "[글자]" in line or "[저장] 자동 저장 보류" in line]
                print(name, "epilogue=", "KED_CLASSIC_SCREEN epilogue" in trace,
                      "passed.txt=", (shots / "passed.txt").exists(), "log=", log, flush=True)
                for line in warnings:
                    print(line, flush=True)
            bundle.check(not warnings, f"{name}: binding or autosave warnings in {log}")
            for key in ("first", "save", "load", "resumed", "ending-a", "ending-b", "album", "epilogue"):
                bundle.check((shots / (key + ".png")).is_file(), name + " " + key)
            print("PASS", name, (shots / "passed.txt").read_text(encoding="utf8"), flush=True)
    bundle.check(bundle.digest(manifest) == fingerprint, "template modified")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    parser.add_argument("--unity", type=Path, help="Build a fresh qa-player before capture")
    parser.add_argument("--results", type=Path, help="New directory for a repeat run, preserving previous evidence")
    args = parser.parse_args()
    main(args.output.resolve(), args.unity, args.results)
