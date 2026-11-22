"""Inventory reviewed generated waste; preserve source, dependencies and one release."""
from pathlib import Path
from collections import Counter
import ctypes
import hashlib
import json
import os
import re
import time

ROOT=Path(__file__).resolve().parents[1]
REPORT=ROOT/'Validation/project-cleanup.json'
SKIP_IMPORT_CACHE={'Library/Artifacts','Library/PackageCache','Library/ShaderCache'}
CACHE_ROOTS={'Library/PlayerDataCache','Library/Bee','Library/BurstCache',
             'Library/TempArtifacts','Library/BuildPlayerData','Library/BuildInstructions',
             'Logs','_zcode_tmp','Assets/_zcode_tmp'}
LATEST={'Validation/WalkFocus/'}
ROSTER_LOGS={'build-stripped.log','lightweight.log','menu-acceptance.log','shell-final.log'}


class Memory(ctypes.Structure):
    _fields_=[('length',ctypes.c_ulong),('load',ctypes.c_ulong),('values',ctypes.c_ulonglong*7)]


last_memory_check=0
def memory_guard():
    global last_memory_check
    if time.monotonic()-last_memory_check<1:
        return
    status=Memory();status.length=ctypes.sizeof(status)
    if not ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status)):
        raise RuntimeError('Cannot check system memory')
    if status.load>=80:
        raise RuntimeError('STOP: system physical memory reached 80 percent')
    last_memory_check=time.monotonic()


def hash_file(path):
    digest=hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda:stream.read(1024*1024),b''):
            memory_guard();digest.update(block)
    return digest.hexdigest()


def under(path,parent):
    return path==parent or path.startswith(parent+'/')


def notice(path):
    name=path.name.lower().removesuffix('.meta')
    return name.startswith(('license','readme','copyright','notice','terms'))


def main():
    if REPORT.exists() and json.loads(REPORT.read_text(encoding='utf-8-sig')).get('completed'):
        raise SystemExit('This audit is already completed; preserve its deletion record.')
    files=[];directories=[];before=Counter()
    for base,dirs,names in os.walk(ROOT,followlinks=False):
        memory_guard()
        for name in dirs:
            path=Path(base)/name
            if path.is_symlink() or path.is_junction():
                raise RuntimeError('Linked directory found: '+str(path))
            directories.append(path)
        for name in names:
            path=Path(base)/name
            if path.is_symlink():raise RuntimeError('Linked file found: '+str(path))
            files.append(path);before[path.relative_to(ROOT).parts[0]]+=path.stat().st_size
    exchange='Validation/Performance60/NativeClosure/MeshExchange'
    manifest=ROOT/exchange/'manifest.txt'
    current_guids={line.split()[0] for line in manifest.read_text().splitlines() if line.strip()}
    candidates={}
    for path in files:
        rel=path.relative_to(ROOT).as_posix();parts=path.relative_to(ROOT).parts
        reason=None
        if any(under(rel,p) for p in CACHE_ROOTS) or rel=='Assets/_zcode_tmp.meta':
            reason='Temporary files and reproducible build intermediates'
        elif rel.startswith('Validation/'):
            if rel.startswith('Validation/WalkFocus/'):
                continue
            if 'tooldeps' in parts:
                if '__pycache__' in parts or path.suffix=='.pyc':reason='Python bytecode cache'
            elif any(p in parts for p in ('Before','ImplementationArchive')):
                reason='Superseded implementation backups'
            elif 'Research' in parts:
                reason='Temporary research/downloaded web pages'
            elif rel.startswith('Validation/VisualOverhaul/downloads/'):
                reason='Duplicate environment source download cache'
            elif path.suffix.lower() in {'.png','.jpg','.jpeg','.webp','.bmp','.exr','.hdr'}:
                reason='Historical test screenshots and renders'
            elif path.suffix.lower() in {'.log','.csv'}:
                latest_roster=parts[1]=='TitleRoster' and any(path.name in (n,n+'.memory.csv') for n in ROSTER_LOGS)
                if not latest_roster:reason='Historical raw logs and frame traces'
            elif path.suffix.lower() in {'.patch','.diff','.cmd','.py'}:
                reason='Superseded patch scripts and historical launch wrappers'
            elif rel.startswith(exchange+'/') and path.suffix in {'.bin','.lod'}:
                if path.stem.split('-')[0] not in current_guids:
                    reason='LOD interchange for removed character meshes'
        elif '__pycache__' in parts and parts[0]=='Tools':
            reason='Python bytecode cache'
        if reason and not notice(path):candidates[path]=reason

    # No retained Unity asset may reference a proposed temporary asset removal.
    removed_guids=set()
    for path in candidates:
        if path.suffix=='.meta' and path.relative_to(ROOT).parts[0]=='Assets':
            match=re.search(rb'^guid:\s*([0-9a-f]{32})',path.read_bytes(),re.M)
            if match:removed_guids.add(match[1])
    for path in files:
        if path in candidates or path.relative_to(ROOT).parts[0] not in {'Assets','ProjectSettings'}:
            continue
        if path.suffix in {'.meta','.prefab','.asset','.unity','.mat','.controller','.anim','.json','.cs'}:
            if set(re.findall(rb'guid:\s*([0-9a-f]{32})',path.read_bytes())) & removed_guids:
                raise RuntimeError('Retained asset references temporary target: '+str(path))

    # Full hashes for all source, dependencies, project settings, release files and tools.
    protected={}
    for path in files:
        part=path.relative_to(ROOT).parts[0]
        if path not in candidates and (part in {'Assets','Packages','ProjectSettings','SourceAssets','Builds','Tools','Docs','UserSettings'} or len(path.relative_to(ROOT).parts)==1):
            protected[path.relative_to(ROOT).as_posix()]=hash_file(path)
    entries=[{'path':p.relative_to(ROOT).as_posix(),'bytes':p.stat().st_size,
              'sha256':hash_file(p),'reason':reason} for p,reason in sorted(candidates.items())]
    empty_dirs=[]
    occupied=set()
    for path in files:
        if path not in candidates:occupied.update(path.parents)
    removable_roots=CACHE_ROOTS|{'Validation','Tools/__pycache__'}
    for path in sorted(directories,key=lambda p:len(p.parts),reverse=True):
        rel=path.relative_to(ROOT).as_posix()
        if not any(under(rel,p) for p in removable_roots):continue
        if rel=='Validation':continue
        if path not in occupied:empty_dirs.append(rel)
    report={'completed':False,'projectRoot':str(ROOT),'beforeBytesByRoot':dict(before),
            'plannedBytes':sum(e['bytes'] for e in entries),'plannedFiles':entries,
            'emptyDirectories':empty_dirs,'protectedHashes':protected,
            'retainedCaches':sorted(SKIP_IMPORT_CACHE),
            'scope':'Whole-project read-only scan; no Unity or game execution',
            'retainedEvidence':'Compact reports, results, source manifests, latest WalkFocus and final TitleRoster logs'}
    REPORT.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    groups=Counter()
    for entry in entries:groups[entry['reason']]+=entry['bytes']
    print(json.dumps({'files':len(entries),'GB':round(report['plannedBytes']/1e9,3),
                      'protectedFiles':len(protected),'emptyDirectories':len(empty_dirs),
                      'categoriesMB':{k:round(v/1e6,2) for k,v in groups.items()}},ensure_ascii=False,indent=2))


if __name__=='__main__':main()
