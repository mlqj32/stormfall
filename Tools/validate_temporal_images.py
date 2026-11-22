"""Check rendered TAA output against supersampled reference images and disocclusion fixtures."""
from pathlib import Path
import json, sys, os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import numpy as np
from PIL import Image

folder=Path(sys.argv[1] if len(sys.argv)>1 else 'Validation/VisualOverhaul/regression/Validation/VisualOverhaul')
def read(name):
    rgb=np.asarray(Image.open(folder/(name+'.png')).convert('RGB'),dtype=np.float32)/255
    # Compare radiance rather than gamma-encoded values when judging subpixel coverage.
    return np.where(rgb<=.04045,rgb/12.92,((rgb+.055)/1.055)**2.4).mean(axis=2)
none=np.stack([read(f'none-{i:02}') for i in range(16)])
mode=sys.argv[2] if len(sys.argv)>2 else 'taa-extreme'
taa=np.stack([read(f'{mode}-{i:02}') for i in range(16)])
reference=np.stack([read(f'reference-{i:02}') for i in range(16)])
roi=np.s_[:,80:640,100:1180]
baseline_error=float(np.mean(np.abs(none[roi]-reference[roi])))
taa_error=float(np.mean(np.abs(taa[roi]-reference[roi])))
ratio=taa_error/max(baseline_error,1e-6)
# Consecutive error change isolates temporal shimmer from the intended camera pan.
baseline_shimmer=float(np.mean(np.abs(np.diff((none-reference)[roi],axis=0))))
taa_shimmer=float(np.mean(np.abs(np.diff((taa-reference)[roi],axis=0))))
before,after,fresh=read('ghost-before'),read('ghost-after'),read('ghost-reference')
vacated=(before>.45)&(fresh<.02)
ghost=float(np.mean(after[vacated])) if np.count_nonzero(vacated)>100 else 1.0
cut=float(np.max(read('camera-cut')))
result={
    'mode':mode,'reference_mean_error_no_aa':baseline_error,'reference_mean_error_taa':taa_error,'error_ratio':ratio,
    'temporal_error_change_no_aa':baseline_shimmer,'temporal_error_change_taa':taa_shimmer,
    'vacated_pixels':int(vacated.sum()),'vacated_region_residual':ghost,'camera_cut_max_linear_luminance':cut,
    'criteria':{'reference_error_ratio_max':.9,'shimmer_ratio_max':.9,'ghost_residual_max':.025,'cut_residual_max':.002},
}
if mode in ('taa-clear','taa-extreme'):
    spatial_only=np.stack([read(f'none-{mode[4:]}-{i:02}') for i in range(16)])
    error=spatial_only-reference
    result['same_scale_without_taa']={
        'reference_mean_error':float(np.mean(np.abs(error[roi]))),
        'temporal_error_change':float(np.mean(np.abs(np.diff(error[roi],axis=0))))}
result['passed']=bool(ratio<.9 and taa_shimmer<baseline_shimmer*.9 and ghost<.025 and cut<.002)
(folder/('temporal-image-metrics-'+mode+'.json')).write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result,indent=2))
print('TEMPORAL_IMAGES_'+('PASS' if result['passed'] else 'FAIL'))
sys.exit(0 if result['passed'] else 1)
