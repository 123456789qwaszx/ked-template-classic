"""Classic package checks. Asset grammar and script interpretation belong to Ked.AssetKeys and st."""
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / "ked-presentation-runtime/scripts"))
import template_bundle as bundle

SHA = "dddf8b7461a3942eada58f76d7f54ba0ba4b3ad30d648bf899905b12ffe33d38"
CLI = Path(os.environ.get("KED_ST", ROOT.parent / "ked-story-tools/artifacts/R03/cli/st.exe")).resolve()
DLL = ROOT.parent / "ked-presentation-runtime/Assets/Ked.Presentation/Core/Ked.AssetKeys.dll"


def tools(verb, target):
    result = subprocess.run([str(CLI), verb, str(target.resolve()), "--json", "--utf8"], capture_output=True)
    if result.returncode:
        raise ValueError((result.stdout + result.stderr).decode("utf8", errors="replace"))
    return result.stdout


def validate(project, usage):
    subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "scripts/Test-ClassicAssets.ps1"),
                    "-Project", str(project), "-Usage", str(usage)], check=True)


def check_sources():
    for dll in (DLL, CLI.with_name(DLL.name)):
        bundle.check(bundle.digest(dll) == SHA, str(dll))
    bundle.check(not list((ROOT / "Assets").rglob(DLL.name)), "Duplicate Unity plugin")
    version = next(line.split()[-1] for line in (ROOT / "ProjectSettings/ProjectSettings.asset").read_text(
        encoding="utf8").splitlines() if line.startswith("  bundleVersion:"))
    policy = bundle.contract(ROOT.name, version)
    with tempfile.TemporaryDirectory(prefix="Classic 검사 ") as tmp:
        work = Path(tmp)
        for name in ("summer-project", "sample-project", "Starter"):
            source = ROOT / name
            if not source.is_dir() and name == "Starter":
                continue
            material = work / name
            bundle.copy_sample(source, material, bundle.project_files(ROOT, name))
            project = work / (name + " 작품")
            # Temporary identity only. The actual template manifest is hashed after the build.
            bundle.materialize(material, project, policy, bundle.digest(DLL))
            usage = work / (name + ".json")
            usage.write_bytes(tools("assets", project))
            validate(project, usage)


def check_zip(archive):
    with zipfile.ZipFile(archive) as z:
        plugins = [n for n in z.namelist() if Path(n).name.casefold() == DLL.name.casefold()]
        bundle.check(len(plugins) == 1 and plugins[0].startswith("Player/") and
                     hashlib.sha256(z.read(plugins[0])).hexdigest() == SHA, "Wrong or duplicated Ked.AssetKeys.dll")
        for folder in ("Starter", "sample-project"):
            source = ROOT / ("Starter" if folder == "Starter" and (ROOT / "Starter").is_dir() else "summer-project")
            path = "game/template-assets.json"
            bundle.check(z.read(folder + "/" + path) == (source / path).read_bytes(), folder + "/" + path)
    print("PASS R03 ZIP", archive, bundle.digest(archive))
