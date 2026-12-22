"""Classic 빌드. --ge07은 Launcher의 검수 프로그램을 소스에서 준비한다."""
from pathlib import Path
import subprocess
import sys

project = Path(__file__).resolve().parents[1]
script = project.parent / "ked-presentation-runtime/scripts/template_bundle.py"
command = [sys.executable, "-X", "utf8", str(script), "--template", project.name]

if "--ge07" in sys.argv[1:]:
    from ge07 import run
    run(project, command, sys.argv[1:])
else:
    subprocess.run([*command, *sys.argv[1:]], check=True)
