"""Fit the supplied sculpt's fingers by mesh distance, not guessed finger order.

The measured cuff centers and thumb/index identities below belong only to this
source FBX. Shortest paths stay on the mesh, separating the closely spaced tips.
"""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra

FINGERS = ('Thumb', 'Index', 'Middle', 'Ring', 'Little')


def fit_hand(vertices, faces, labels, side):
    component = 4 if side == 'Right' else 25
    ids = np.flatnonzero(labels == component)
    v = vertices[ids]
    lookup = np.full(len(vertices), -1)
    lookup[ids] = np.arange(len(ids))
    f = lookup[faces[np.all(labels[faces] == component, axis=1)]]
    edges = np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    lengths = np.linalg.norm(v[edges[:, 0]] - v[edges[:, 1]], axis=1)
    graph = coo_matrix((lengths, (edges[:, 0], edges[:, 1])), shape=(len(v), len(v))).tocsr()
    wrist = np.array([-.142, -.161, 1.282] if side == 'Right' else [.307, -.119, 1.231])
    distances = dijkstra(graph, directed=False, indices=np.argmin(np.linalg.norm(v-wrist, axis=1)))
    available = np.ones(len(v), dtype=bool)
    tips = []
    for _ in range(5):
        tip = int(np.argmax(np.where(available, distances, -1)))
        tips.append(tip)
        available[dijkstra(graph, directed=False, indices=tip) < .075] = False
    # Thumb is the isolated fifth branch. Order the four fingers from the
    # thumb side using their measured height/right-hand or depth/left-hand.
    axis = 2 if side == 'Right' else 1
    four = sorted(tips[:4], key=lambda i: v[i, axis], reverse=True)
    tips = [tips[4]] + four
    tip_distances = dijkstra(graph, directed=False, indices=tips)
    branch = np.argmin(tip_distances, axis=0)
    chains = {}
    for j, name in enumerate(FINGERS):
        length = [.049, .058, .065, .060, .050][j]
        chain = []
        for distance in [length, length*.64, length*.30, .003]:
            selected = (branch == j) & (np.abs(tip_distances[j]-distance) < .004)
            assert np.count_nonzero(selected) >= 3, (side, name, distance)
            chain.append(v[selected].mean(axis=0))
        chains[name] = np.array(chain)
    forward = chains['Middle'][0]-wrist
    forward /= np.linalg.norm(forward)
    thumb = chains['Index'][0]-chains['Little'][0]
    thumb -= forward*np.dot(thumb, forward)
    thumb /= np.linalg.norm(thumb)
    assert np.dot(thumb, v[tips[0]]-wrist) > 0
    frame = np.column_stack((forward, thumb, np.cross(forward, thumb)))
    return dict(ids=ids, wrist=wrist, chains=chains, frame=frame,
                branch=branch, tip_distances=tip_distances, tips=v[tips])
