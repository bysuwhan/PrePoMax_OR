"""Rebuild submap_rounded_ends.brep and submap_rounded_ends_folded.brep with the repository's Gmsh 4.13 Python SDK.

Plates in z = 0 that widen from one end to the other. The rounded end of the first four is one arc R30 tangent to the
sides, and the straight end across is 2.3 times as long as half the arc: with one hole as a solid 16 mm thick (x = 0) and
as a face (x = 300), with three holes as a solid (x = 600) and as a face (x = 900). The face at x = 1200 has a rounded end
and one hole as well, but a straight end only 1.4 times as long, and the one at x = 1500 has two straight ends, 60 mm and
156 mm long, and three holes. The folded plate is the skin of the solid of split_periodic_mirrored.brep, whose rounded end
carries three holes beside the fold.
"""
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[5] / "ThirdParty/gmsh-4.13.0-Windows64-sdk/lib"))
import gmsh

MODELS = Path(__file__).resolve().parents[1]
RADIUS = 30
LENGTH = 170
ONE_HOLE = [(0, 0, 15)]


def add_face(x, outline, holes):
    loops = [occ.addCurveLoop([occ.addCircle(x + u, v, 0, radius)]) for u, v, radius in holes]
    return occ.addPlaneSurface([occ.addCurveLoop(outline)] + loops)


def add_rounded_plate(x, ratio, holes):
    """The straight end is as many times as long as half the arc as ratio tells."""
    low, high = 0.8 * RADIUS, 300
    for _ in range(80):
        half = 0.5 * (low + high)
        angle = math.atan2(half, LENGTH) + math.acos(RADIUS / math.hypot(LENGTH, half))
        if 2 * half < ratio * (math.pi - angle) * RADIUS: low = half
        else: high = half
    start, middle, end = [occ.addPoint(x + RADIUS * math.cos(a), RADIUS * math.sin(a), 0) for a in (angle, math.pi, -angle)]
    bottom, top = [occ.addPoint(x + LENGTH, v, 0) for v in (-half, half)]
    return add_face(x, [occ.addLine(top, start), occ.addCircleArc(start, middle, end, center=False),
                        occ.addLine(end, bottom), occ.addLine(bottom, top)], holes)


def add_tapered_plate(x):
    points = [occ.addPoint(x + u, v, 0) for u, v in ((0, -30), (180, -78), (180, 78), (0, 30))]
    return add_face(x, [occ.addLine(points[i], points[(i + 1) % 4]) for i in range(4)],
                    [(40, 4, 13), (110, -26, 15), (140, 31, 11)])


gmsh.initialize()
gmsh.option.setNumber("General.Terminal", 0)
gmsh.model.add("submap_rounded_ends")
occ = gmsh.model.occ
three_holes = [(0, 0, 14), (70, -6, 18), (135, 22, 12)]
occ.extrude([(2, add_rounded_plate(0, 2.3, ONE_HOLE))], 0, 0, 16)
add_rounded_plate(300, 2.3, ONE_HOLE)
occ.extrude([(2, add_rounded_plate(600, 2.3, three_holes))], 0, 0, 16)
add_rounded_plate(900, 2.3, three_holes)
add_rounded_plate(1200, 1.4, ONE_HOLE)
add_tapered_plate(1500)
occ.synchronize()
occ.remove([(0, tag) for dim, tag in gmsh.model.getEntities(0) if not gmsh.model.getAdjacencies(0, tag)[0].size])
occ.synchronize()
assert len(gmsh.model.getEntities(3)) == 2
assert all(gmsh.model.occ.getMass(2, tag) > 0 for dim, tag in gmsh.model.getEntities(2))
gmsh.write(str(MODELS / "submap_rounded_ends.brep"))
gmsh.clear()
occ.importShapes(str(MODELS / "split_periodic_mirrored.brep"))
occ.synchronize()
occ.remove(gmsh.model.getEntities(3))
occ.synchronize()
assert not gmsh.model.getEntities(3)
gmsh.write(str(MODELS / "submap_rounded_ends_folded.brep"))
gmsh.finalize()
