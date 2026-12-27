"""Rebuild smooth_lines.brep with the repository's Gmsh 4.13 Python SDK.

Three plates with holes, each as a solid 12 mm thick (y = 0) and as a face in z = 0 (y = 400): one with rounded corners and
three holes in a triangle (x = 0), one of two round ends with a hole in each (x = 300), and one that is its own mirror image
across y, with a slot between two holes (x = 600).
"""
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[5] / "ThirdParty/gmsh-4.13.0-Windows64-sdk/lib"))
import gmsh

MODELS = Path(__file__).resolve().parents[1]


def add_outline(x, y, corners):
    """The closed outline through the corners (u, v, radius), each rounded by an arc."""
    count = len(corners)
    ends = []
    for i, (u, v, radius) in enumerate(corners):
        ways = []
        for other in (corners[i - 1], corners[(i + 1) % count]):
            length = math.hypot(other[0] - u, other[1] - v)
            ways.append(((other[0] - u) / length, (other[1] - v) / length))
        half = 0.5 * math.acos(ways[0][0] * ways[1][0] + ways[0][1] * ways[1][1])
        middle = (ways[0][0] + ways[1][0], ways[0][1] + ways[1][1])
        factor = radius / math.sin(half) / math.hypot(*middle)
        ends.append([occ.addPoint(x + u + radius / math.tan(half) * way[0], y + v + radius / math.tan(half) * way[1], 0)
                     for way in ways] + [occ.addPoint(x + u + factor * middle[0], y + v + factor * middle[1], 0)])
    curves = []
    for i, (start, end, centre) in enumerate(ends):
        curves += [occ.addCircleArc(start, centre, end), occ.addLine(end, ends[(i + 1) % count][0])]
    return occ.addCurveLoop(curves)


def add_slot(x, y, half_length, radius):
    points = [occ.addPoint(x + u, y + v, 0) for u, v in ((-half_length, -radius), (half_length, -radius), (half_length, radius),
                                                         (-half_length, radius), (-half_length, 0), (half_length, 0))]
    return occ.addCurveLoop([occ.addLine(points[0], points[1]), occ.addCircleArc(points[1], points[5], points[2]),
                             occ.addLine(points[2], points[3]), occ.addCircleArc(points[3], points[4], points[0])])


def add_plate(x, y, corners, holes, slots=()):
    loops = [occ.addCurveLoop([occ.addCircle(x + u, y + v, 0, radius)]) for u, v, radius in holes]
    loops += [add_slot(x + u, y + v, half_length, radius) for u, v, half_length, radius in slots]
    return occ.addPlaneSurface([add_outline(x, y, corners)] + loops)


gmsh.initialize()
gmsh.option.setNumber("General.Terminal", 0)
gmsh.model.add("smooth_lines")
occ = gmsh.model.occ
plates = [(0, [(-95, -72, 12), (100, -64, 16), (96, 48, 14), (28, 86, 26), (-95, 40, 10)],
           [(24, 44, 14), (-14, -30, 14), (62, -26, 14)], []),
          (300, [(-88, -34, 30), (78, -52, 44), (78, 56, 46), (-88, 34, 30)], [(-52, 0, 20), (34, 4, 25)], []),
          (600, [(-100, -46, 18), (100, -46, 18), (70, 62, 24), (-70, 62, 24)], [(-62, -10, 13), (62, -10, 13)],
           [(0, 24, 20, 9)])]
for x, corners, holes, slots in plates:
    occ.extrude([(2, add_plate(x, 0, corners, holes, slots))], 0, 0, 12)
    add_plate(x, 400, corners, holes, slots)
occ.synchronize()
occ.remove([(0, tag) for dim, tag in gmsh.model.getEntities(0) if not gmsh.model.getAdjacencies(0, tag)[0].size])
occ.synchronize()
assert len(gmsh.model.getEntities(3)) == 3
assert all(occ.getMass(2, tag) > 0 for dim, tag in gmsh.model.getEntities(2))
gmsh.write(str(MODELS / "smooth_lines.brep"))
gmsh.finalize()
