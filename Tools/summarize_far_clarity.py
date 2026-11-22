"""Summarize only GPU samples that fall within the measured render intervals."""
import csv
import json
import re
import sys
from datetime import datetime
from pathlib import Path

visual = '--visual' in sys.argv
root = Path(__file__).resolve().parents[1] / "Validation" / ('VisualOverhaul' if visual else 'FarClarity')
summary = {}
labels = [f'{quality}-map{m}' for m in range(3) for quality in ('balanced','extreme')] if visual else ("baseline", "balanced", "extreme", "extreme-map2", "balanced-map1")
for label in labels:
    logfile, gpufile = root / f"{label}-player.log", root / f"{label}-gpu.csv"
    if not logfile.exists() or not gpufile.exists():
        continue
    log = logfile.read_text(encoding="utf-8-sig")
    rows = []
    with gpufile.open(encoding="utf-8-sig") as stream:
        for row in csv.reader(stream):
            try:
                rows.append((datetime.strptime(row[0], "%Y/%m/%d %H:%M:%S.%f"),
                             *[float(re.search(r"[\d.]+", s).group()) for s in row[1:]]))
            except (ValueError, AttributeError):
                continue
    scenes = []
    for scene, start in re.findall(r"CLARITY_BENCH_BEGIN (\S+) time=(\S+)", log):
        match = re.search(rf"CLARITY_BENCH_END {re.escape(scene)} time=(\S+) fps=([\d.]+)", log)
        if not match:
            continue
        begin = datetime.fromisoformat(start).replace(tzinfo=None)
        end = datetime.fromisoformat(match[1]).replace(tzinfo=None)
        samples = [r for r in rows if begin <= r[0] <= end]
        data = {"scene": scene, "fps": float(match[2]), "samples": len(samples)}
        if samples:
            data.update(gpu_mean=round(sum(r[1] for r in samples)/len(samples), 1),
                        gpu_peak=max(r[1] for r in samples),
                        total_vram_peak_mib=max(r[2] for r in samples),
                        power_mean_w=round(sum(r[3] for r in samples)/len(samples), 1),
                        temperature_peak_c=max(r[4] for r in samples))
        scenes.append(data)
    summary[label] = {"pass": "CLARITY_TEST_PASS errors=0" in log,
                      "checks": log.count("CLARITY_CHECK_PASS"), "scenes": scenes}
(root / "metrics.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
print(json.dumps(summary, indent=2))
