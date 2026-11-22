"""Read-only dependency audit and fixed cleanup manifest; never deletes assets."""
from pathlib import Path
import hashlib
import json
import re

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'Assets'
GUID = re.compile(rb'guid:\s*([0-9a-f]{32})')
TEXT_EXTENSIONS = {'.meta', '.asset', '.prefab', '.unity', '.mat', '.controller',
                   '.overridecontroller', '.anim', '.playable', '.lighting',
                   '.rendertexture', '.shadervariants', '.json', '.cs'}


def relative(path):
    return path.relative_to(ROOT).as_posix()


def main():
    asset_files = [p for p in ASSETS.rglob('*') if p.is_file()]
    refs = {}
    identities = {}
    for path in asset_files:
        if path.suffix.lower() not in TEXT_EXTENSIONS:
            continue
        data = path.read_bytes()
        refs[path] = set(g.decode() for g in GUID.findall(data))
        if path.suffix == '.meta':
            match = re.search(rb'^guid:\s*([0-9a-f]{32})', data, re.M)
            if match:
                identities[match[1].decode()] = Path(str(path)[:-5])

    candidates = {}

    def add(path, reason):
        if not path.exists():
            return
        for entry in ([path] if path.is_file() else path.rglob('*')):
            if entry.is_file():
                candidates[entry] = reason
        meta = Path(str(path) + '.meta')
        if meta.is_file():
            candidates[meta] = reason

    old_root = ASSETS / 'ThirdParty/CC0_Vroid'
    if old_root.exists():
        for path in old_root.iterdir():
            if path.name not in {'README.md', 'README.md.meta'}:
                add(path, 'Replaced VRoid character source/import/archive')
    add(ASSETS / 'ThirdParty/GithubCharacters/Locomotion/HumanoidWalk.fbx',
        'Replaced by shared HumanoidRun locomotion')
    catalog = ASSETS / 'Resources/Stormfall/CharacterLods/Catalog.asset'
    current = refs.get(catalog, set())
    lod_root = catalog.parent
    for path in lod_root.glob('*.asset'):
        if path == catalog:
            continue
        ids = {g for g, target in identities.items() if target == path}
        if not ids & current:
            add(path, 'Obsolete LOD mesh absent from current catalog')

    for path in (ROOT / 'Validation/GithubCharacters/Downloads',
                 ROOT / 'Validation/MapCycle/Downloads'):
        add(path, 'Downloaded model cache; active sources already imported')
    for path in (ROOT / 'Validation/TitleRoster').glob('*.zip'):
        add(path, 'Duplicate official archive; original extracted source retained')

    # Retain all notices, attribution, and licenses even inside download caches.
    for path in list(candidates):
        low = path.name.lower()
        if low.startswith(('license', 'readme', 'copyright', 'notice', 'terms')):
            candidates.pop(path)
            candidates.pop(Path(str(path) + '.meta'), None)

    blocked = []
    candidate_guids = {g: target for g, target in identities.items()
                       if target in candidates}
    for source, source_refs in refs.items():
        if source in candidates:
            continue
        for guid in source_refs & candidate_guids.keys():
            # Metadata's own identity is not an incoming reference.
            if source == Path(str(candidate_guids[guid]) + '.meta'):
                continue
            blocked.append({'source': relative(source),
                            'target': relative(candidate_guids[guid]), 'guid': guid})

    roots = list((ASSETS / 'Resources/Stormfall/Characters').glob('*.prefab'))
    roots += [catalog, ASSETS / 'Resources/Stormfall/Locomotion.asset']
    protected = set(roots)
    queue = roots.copy()
    while queue:
        source = queue.pop()
        for guid in refs.get(source, set()):
            target = identities.get(guid)
            if target and target.exists() and target not in protected:
                protected.add(target)
                queue.append(target)
                queue.append(Path(str(target) + '.meta'))
    for path in list(protected):
        meta = Path(str(path) + '.meta')
        if meta.exists():
            protected.add(meta)
    overlap = protected & candidates.keys()
    if overlap:
        blocked.extend({'protected': relative(p)} for p in sorted(overlap))

    # Also preserve the current import inputs and official source data intact.
    for base in ['SourceAssets', 'Assets/ThirdParty/GithubCharacters',
                 'Assets/ThirdParty/PmxCharacters']:
        protected.update(p for p in (ROOT / base).rglob('*')
                         if p.is_file() and p not in candidates)
    entries = [{'path': relative(p), 'bytes': p.stat().st_size,
                'sha256': hashlib.sha256(p.read_bytes()).hexdigest(), 'reason': reason}
               for p, reason in sorted(candidates.items())]
    report = {'completed': False, 'projectRoot': str(ROOT), 'blockedReferences': blocked,
              'plannedFiles': entries, 'plannedBytes': sum(e['bytes'] for e in entries),
              'protectedHashes': {relative(p): hashlib.sha256(p.read_bytes()).hexdigest()
                                  for p in sorted(protected) if p.is_file()},
              'characterPrefabCount': len(roots) - 2,
              'catalogSourceCount': len(re.findall(rb'^  - source:', catalog.read_bytes(), re.M)),
              'validation': 'Static GUID references and hashes only; no game or Unity launched'}
    output = ROOT / 'Validation/model-cleanup.json'
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    reasons = {}
    for entry in entries:
        group = reasons.setdefault(entry['reason'], {'files': 0, 'bytes': 0})
        group['files'] += 1
        group['bytes'] += entry['bytes']
    print(json.dumps({'plannedFiles': len(entries), 'plannedMB': round(report['plannedBytes']/1e6, 2),
                      'groups': reasons, 'blockedReferences': blocked,
                      'protectedFiles': len(report['protectedHashes']),
                      'characters': report['characterPrefabCount'],
                      'catalogSources': report['catalogSourceCount']}, ensure_ascii=False, indent=2))
    if blocked:
        raise SystemExit('Cleanup blocked: retained assets reference proposed deletions.')


if __name__ == '__main__':
    main()
