"""Repair the source AI atlas's face-colour projection onto the left temple hair.

The bounded region was located by raycasting component 5 and barycentric UVs;
the face/eyes and all pixels outside this small hair island are untouched.
"""
from pathlib import Path
import sys
import cv2
import numpy as np
from PIL import Image

def repair(source,output):
    im=Image.open(source).convert('RGB');assert im.size==(4096,4096)
    rgb=np.array(im);x0,y0,x1,y1=875,1505,986,1702
    patch=rgb[y0:y1,x0:x1];r,g,b=np.moveaxis(patch.astype(np.int16),-1,0)
    mask=((g>b-12)|(g<155)).astype(np.uint8)*255
    mask=cv2.dilate(mask,np.ones((5,5),np.uint8))
    full=np.zeros(rgb.shape[:2],np.uint8);full[y0:y1,x0:x1]=mask
    restored=cv2.inpaint(rgb,full,7,cv2.INPAINT_TELEA)
    Image.fromarray(restored).save(output)
    changed=np.any(restored!=rgb,axis=-1)
    assert not np.any(changed[full==0])
    print('HAIR_ATLAS_REPAIR changedPixels='+str(np.count_nonzero(changed)))

if __name__=='__main__':repair(Path(sys.argv[1]),Path(sys.argv[2]))
