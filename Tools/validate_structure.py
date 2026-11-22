"""Read-only Unity scene validation. Requires PyYAML; run from any directory."""
from pathlib import Path
import re
import yaml
import argparse

parser=argparse.ArgumentParser()
parser.add_argument('--paths',nargs='*',help='Check only explicitly changed YAML files; GUID index still covers the complete project')
args=parser.parse_args()

root = Path(__file__).resolve().parents[1]
assets = root / "Assets"
guid_paths = {}
errors = []
embedded = [directory for directory in (root / "Packages").iterdir() if directory.is_dir()]
embedded_names = {directory.name for directory in embedded}
cache = root / "Library" / "PackageCache"
cached = [directory for directory in cache.iterdir() if directory.is_dir() and directory.name.split("@")[0] not in embedded_names] if cache.exists() else []
metadata = (meta for directory in [assets, *embedded, *cached] for meta in directory.rglob("*.meta") if not any(part.endswith("~") for part in meta.parts))
for meta in metadata:
    match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8-sig"), re.M)
    if match:
        guid = match.group(1)
        if guid in guid_paths:
            errors.append(f"Duplicate GUID: {meta} / {guid_paths[guid]}")
        guid_paths[guid] = meta

files = blocks = references = 0
targets=[root/path for path in args.paths] if args.paths else list(assets.rglob("*.unity")) + list(assets.rglob("*.prefab")) + list(assets.rglob("*.asset"))
for path in targets:
    raw = path.read_text(encoding="utf-8-sig")
    if not raw.startswith("%YAML"):
        continue
    files += 1
    identifiers = re.findall(r"^--- !u!\d+ &(-?\d+)", raw, re.M)
    if len(identifiers) != len(set(identifiers)):
        errors.append(f"Duplicate object IDs: {path}")
    normalized = re.sub(r"^%.*\n", "", raw, flags=re.M)
    normalized = re.sub(r"^--- !u!\d+ &-?\d+.*$", "---", normalized, flags=re.M)
    docs = list(yaml.load_all(normalized, Loader=getattr(yaml, "CSafeLoader", yaml.SafeLoader)))
    blocks += len(docs)
    if len(docs) != len(identifiers):
        errors.append(f"Block count mismatch: {path}")

    def visit(node):
        global references
        if isinstance(node, dict):
            if "fileID" in node:
                references += 1
                file_id = str(node["fileID"])
                guid = str(node.get("guid", ""))
                if guid and not guid.startswith("0000000000000000"):
                    if guid not in guid_paths:
                        errors.append(f"Unresolved GUID {guid}: {path}")
                elif not guid and file_id != "0" and file_id not in identifiers:
                    errors.append(f"Unresolved local object {file_id}: {path}")
            for value in node.values():
                visit(value)
        elif isinstance(node, list):
            for value in node:
                visit(value)

    for doc in docs:
        visit(doc)

summary = f"STORM_STRUCTURE_{'PASS' if not errors else 'FAIL'} files={files} blocks={blocks} guids={len(guid_paths)} references={references} errors={len(errors)}"
print(summary)
for error in errors:
    print(error)
(root / "Validation" / "structure.txt").write_text(summary + "\n" + "\n".join(errors), encoding="utf-8")
raise SystemExit(bool(errors))
