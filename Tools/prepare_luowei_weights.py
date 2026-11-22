"""Fit a humanoid to the supplied posed sculpt, with separate cloth/hair weights.

The source remains untouched. Component labels come from mesh connectivity, not
material names (the AI source has one atlas for everything).
"""
import json
from pathlib import Path
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components,dijkstra

ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Validation/LuoWeiImport'
src=np.load(OUT/'source-mesh.npz');raw=src['vertices'];faces=src['faces']
edges=np.vstack((faces[:,[0,1]],faces[:,[1,2]],faces[:,[2,0]]))
graph=coo_matrix((np.linalg.norm(raw[edges[:,0]]-raw[edges[:,1]],axis=1),(edges[:,0],edges[:,1])),shape=(len(raw),len(raw))).tocsr()
count,labels=connected_components(graph,directed=False)
def point(v):
    x,y,z=v;return np.array([(y+.045)*1.72,-(x-.065)*1.72,(z+.49975586)*1.72])
verts=np.array([point(v) for v in raw]);bones=[]
def add(name,parent,a,b,ta=None,tb=None):
    bones.append(dict(name=name,parent=parent,sourceHead=point(a).tolist(),sourceTail=point(b).tolist(),head=(point(a) if ta is None else np.array(ta)).tolist(),tail=(point(b) if tb is None else np.array(tb)).tolist()))
    return len(bones)-1
add('Hips',None,(.065,-.045,.06),(.065,-.045,.14))
add('Spine','Hips',(.065,-.045,.14),(.065,-.045,.22))
add('Chest','Spine',(.065,-.045,.22),(.065,-.045,.29))
add('Neck','Chest',(.065,-.045,.29),(.055,-.037,.33))
add('Head','Neck',(.055,-.037,.33),(.055,-.037,.455))

# The AI source has two differently posed hands. Measure each cuff, palm and
# finger chain before converting them to the same neutral palm-down T-pose.
from luowei_hand_fit import fit_hand, FINGERS
hand_fits={side:fit_hand(verts,faces,labels,side) for side in ['Left','Right']}
arm={
 'Right':[(.055,-.115,.275),(.078,-.145,.163)],
 'Left':[(.055,.025,.275),(.070,.064,.155)]}
for side,sign in [('Right',-1),('Left',1)]:
    s,e=arm[side];height=point(s)[2];fit=hand_fits[side]
    t=[np.array((sign*x,0,height)) for x in (.120,.340,.540,.600)]
    add(side+'Shoulder','Chest',(.065,-.045,.275),s,(0,0,height),t[0])
    sources=[point(s),point(e),fit['wrist'],fit['chains']['Middle'][0]]
    for j,(part,parent) in enumerate([('UpperArm','Shoulder'),('LowerArm','UpperArm'),('Hand','LowerArm')]):
        bones.append(dict(name=side+part,parent=side+parent,sourceHead=sources[j].tolist(),sourceTail=sources[j+1].tolist(),head=t[j].tolist(),tail=t[j+1].tolist()))
    target_frame=np.column_stack(([sign,0,0],[0,-1,0],[0,0,-sign]))
    scale=.060/np.linalg.norm(sources[3]-sources[2])
    fit['scale']=scale;fit['targetFrame']=target_frame
    linear=target_frame@fit['frame'].T*scale
    for finger,fname in enumerate(FINGERS):
        chain=fit['chains'][fname]
        tp=t[2]+linear@(chain[0]-fit['wrist'])
        direction=np.array([sign,0,0],dtype=float)
        if fname=='Thumb':direction=np.array([sign*.70,-.70,-.14]);direction/=np.linalg.norm(direction)
        for j,joint in enumerate(['Proximal','Intermediate','Distal']):
            length=np.linalg.norm(chain[j+1]-chain[j])*scale
            tail=tp+direction*length
            parent=side+'Hand' if j==0 else side+fname+['Proximal','Intermediate'][j-1]
            bones.append(dict(name=side+fname+joint,parent=parent,sourceHead=chain[j].tolist(),sourceTail=chain[j+1].tolist(),head=tp.tolist(),tail=tail.tolist()))
            tp=tail
hand_metadata={side:{key:(value.tolist() if isinstance(value,np.ndarray) else value) for key,value in fit.items() if key in ['wrist','frame','targetFrame','scale']} for side,fit in hand_fits.items()}
(OUT/'hand-frames.json').write_text(json.dumps(hand_metadata,indent=2))
hand_vertex_finger={}
for side,fit in hand_fits.items():
    for local,index in enumerate(fit['ids']):
        branch=int(fit['branch'][local]);length=[.049,.058,.065,.060,.050][branch]
        hand_vertex_finger[int(index)]=(FINGERS[branch] if fit['tip_distances'][branch,local]<length+.010 else None)

# Geodesic assignment distinguishes the crossing legs without bleeding weights
# through adjacent surfaces. The original ankle straps are detached components.
legids=np.flatnonzero(labels==0)
seeds=[]
for ankle in [(.075,-.026,-.47),(.070,.034,-.432)]:
    seeds.append(legids[np.argmin(np.linalg.norm(raw[legids]-ankle,axis=1))])
dist=dijkstra(graph,directed=False,indices=seeds)
legside=np.argmin(dist,axis=0)
for k,(side,sign) in enumerate([('Right',-1),('Left',1)]):
    hip=(.065,-.090 if k==0 else .003,.035)
    knee=(.0793,-.0691,-.210) if k==0 else (.1475,-.0435,-.170)
    ankle=(.040,-.022,-.438) if k==0 else (.029,.043,-.396)
    toe=(.135,-.020,-.475) if k==0 else (.135,.031,-.428)
    end=(toe[0]+.025,toe[1],toe[2])
    targets=[(sign*.075,0,.92),(sign*.075,-.008,.505),(sign*.075,0,.105),(sign*.075,-.125,.035),(sign*.075,-.17,.035)]
    for j,(name,parent) in enumerate([('UpperLeg','Hips'),('LowerLeg',side+'UpperLeg'),('Foot',side+'LowerLeg'),('Toes',side+'Foot')]):
        add(side+name,parent,[hip,knee,ankle,toe][j],[knee,ankle,toe,end][j],targets[j],targets[j+1])

for side,y,x in [('Left',.13,-.015),('Right',-.17,-.015),('Back',-.035,-.12)]:
    points=[(x,y,z) for z in (.335,.22,.105,-.025)]
    for j in range(3):add('Hair'+side+str(j),'Head' if j==0 else 'Hair'+side+str(j-1),points[j],points[j+1])
for i in range(8):
    angle=i*np.pi/4
    a=(.065+np.cos(angle)*.068,-.045+np.sin(angle)*.105,.115)
    b=(.065+np.cos(angle)*.095,-.045+np.sin(angle)*.16,-.014)
    add('Skirt'+str(i),'Hips',a,b)

names=[b['name'] for b in bones];lookup={n:i for i,n in enumerate(names)}
heads=np.array([b['sourceHead'] for b in bones]);tails=np.array([b['sourceTail'] for b in bones])
directions=tails-heads
weights=np.zeros((len(raw),len(bones)),dtype=np.float32)
def distances(p,ids):
    delta=p-heads[ids];vec=directions[ids]
    t=np.clip(np.einsum('ij,ij->i',delta,vec)/np.einsum('ij,ij->i',vec,vec),0,1)
    return np.linalg.norm(delta-t[:,None]*vec,axis=1)
def blend(i,ns,power=4):
    ids=np.array([lookup[n] for n in ns]);d=distances(verts[i],ids)
    order=np.argsort(d)[:4];ids=ids[order];d=d[order]
    w=1/(d+.012)**power;weights[i,ids]=w/w.sum()

for i,(p,c) in enumerate(zip(raw,labels)):
    x,y,z=p
    if c==26: # The detachable star is exported separately, never a hand skin.
        weights[i,lookup['LeftHand']]=1;continue
    if c==5:
        if z>=.315 or (z>.285 and x>.085):weights[i,lookup['Head']]=1
        else:
            chain='Back' if x<-.06 and -.11<y<.065 else 'Left' if y>-.035 else 'Right'
            blend(i,['Head']+['Hair'+chain+str(j) for j in range(3)])
        continue
    if c in (4,25):
        side='Right' if c==4 else 'Left'
        finger=hand_vertex_finger[i]
        if finger is None:weights[i,lookup[side+'Hand']]=1
        else:blend(i,[side+'Hand']+[side+finger+joint for joint in ['Proximal','Intermediate','Distal']],5)
        continue
    if c in (3,24):
        side='Right' if c==3 else 'Left'
        weights[i,lookup[side+'LowerArm']]=1;continue
    if c in (1,23):weights[i,lookup[('Right' if c==1 else 'Left')+'Foot']]=1;continue
    if c==0:
        side='Right' if legside[i]==0 else 'Left'
        blend(i,['Hips',side+'UpperLeg',side+'LowerLeg',side+'Foot',side+'Toes'],5)
        if z>.03:
            t=np.clip((z-.03)/.05,0,1);weights[i]*=1-t;weights[i,lookup['Hips']]+=t
        continue
    if c==2:
        if z<.115:
            blend(i,['Skirt'+str(j) for j in range(8)],5)
            t=np.clip((z-.065)/.05,0,1);weights[i]*=1-t;weights[i,lookup['Hips']]+=t
        else:
            # The pink piece is a cape, not a sleeve. Keep it on the torso.
            blend(i,['Hips','Spine','Chest','Neck'],6)
        continue
    if z>.32:weights[i,lookup['Head']]=1
    else:blend(i,['Hips','Spine','Chest','Neck'],5)

# Preserve no more than four influences, including the explicit hip transitions.
for w in weights:
    w[np.argsort(w)[:-4]]=0;w/=w.sum()
assert np.all(np.isfinite(weights)) and np.allclose(weights.sum(1),1)
np.savez_compressed(OUT/'rig-input.npz',vertices=verts,weights=weights,component=labels)
(OUT/'rig-bones.json').write_text(json.dumps(bones,indent=2))
print(json.dumps({'vertices':len(verts),'triangles':len(faces),'bones':len(bones),'components':count,'starVertices':int(sum(labels==26)),'maxInfluences':int((weights>0).sum(1).max())}))
