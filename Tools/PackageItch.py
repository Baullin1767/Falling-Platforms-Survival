"""Package the successful itch WebGL build, with index.html at ZIP root."""
from pathlib import Path
import hashlib
import zipfile

project = Path(__file__).resolve().parent.parent
source = project / "Builds/Itch-WebGL"
marker = project / "Builds/itch-build-success.txt"
if not marker.is_file() or not (source / "index.html").is_file():
    raise SystemExit("Run Tools > Falling Platforms > Build itch WebGL successfully first.")
required = [source / "index.html", source / "Build", source / "TemplateData"]
if not all(path.exists() for path in required):
    raise SystemExit("Incomplete WebGL build.")
archive = project / "Builds/Falling-Platforms-Survival-itch-WebGL.zip"
with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as output:
    for path in required:
        for item in sorted(path.rglob("*")) if path.is_dir() else [path]:
            if item.is_file():
                output.write(item, item.relative_to(source).as_posix())
digest = hashlib.sha256(archive.read_bytes()).hexdigest()
archive.with_suffix(archive.suffix + ".sha256").write_text(digest + "\n", encoding="utf-8")
print(f"{archive}\n{archive.stat().st_size / 1024 / 1024:.1f} MiB\nSHA256: {digest}")
