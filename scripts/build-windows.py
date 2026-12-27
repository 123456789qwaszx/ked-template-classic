"""Classic 빌드. --ge07은 Launcher의 검수 프로그램을 소스에서 준비한다."""
from pathlib import Path
import subprocess
import sys
import argparse
from classic_assets import check_sources, check_zip

project = Path(__file__).resolve().parents[1]
script = project.parent / "ked-presentation-runtime/scripts/template_bundle.py"
command = [sys.executable, "-X", "utf8", str(script), "--template", project.name]

if "--help" not in sys.argv:
    check_sources()

if "--ge07" in sys.argv[1:]:
    from ge07 import run
    run(project, command, sys.argv[1:])
else:
    parser = argparse.ArgumentParser(add_help=False)
    parser.add_argument("--output", type=Path, default=project.parent / "artifacts")
    options, _ = parser.parse_known_args()
    subprocess.run([*command, *sys.argv[1:]], check=True)
    if not {"--check", "--help"}.intersection(sys.argv):
        version = next(line.split()[-1] for line in (project / "ProjectSettings/ProjectSettings.asset")
                       .read_text(encoding="utf8").splitlines() if line.startswith("  bundleVersion:"))
        package = options.output / "templates" / project.name / version
        check_zip(package / f"{project.name}-v{version}-win-x64.zip")
