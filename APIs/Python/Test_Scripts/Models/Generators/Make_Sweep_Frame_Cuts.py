"""Rebuild sweep_frame_cuts.brep with the repository's Gmsh 4.13 Python SDK.

A cover bent from a sheet 4 mm thick, mirrored across x = 0: a top plate with two rounded windows, a hole in the web between
them and two holes beside each of them, and a flange with two holes along either side, close below the
bend.
The seams of the holes in the top plate lie along y, so that they are mirrored too.
"""
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[5] / "ThirdParty/gmsh-4.13.0-Windows64-sdk/lib"))
import gmsh

MODELS = Path(__file__).resolve().parents[1]
THICKNESS = 4
HALF_WIDTH = 100
LENGTH = 110
FLANGE = 26
BEND_RADIUS = 8
WINDOWS = [(-76, 34, 60, 44), (16, 34, 60, 44)]
WINDOW_RADIUS = 10
PLATE_HOLES = [(0, 56), (-60, 96), (-34, 96), (60, 96), (34, 96)]
FLANGE_HOLES = [28, 84]
FLANGE_HOLE_DISTANCE = 1.25
HOLE_RADIUS = 3


def add_side(offset):
    """The corners of one side of the sheet, from the end of the left flange to that of the right one, with the bends."""
    x, z, r = HALF_WIDTH - offset, -offset, BEND_RADIUS - offset
    return [((-x, -FLANGE), None), ((-x, z - r), (-x + r, z - r)), ((-x + r, z), None), ((x - r, z), (x - r, z - r)),
            ((x, z - r), None), ((x, -FLANGE), None)]


def add_curves(side):
    points = [occ.addPoint(x, 0, z) for (x, z), _ in side]
    curves = []
    for k in range(len(side) - 1):
        centre = side[k][1]
        if centre is None: curves.append(occ.addLine(points[k], points[k + 1]))
        else: curves.append(occ.addCircleArc(points[k], occ.addPoint(centre[0], 0, centre[1]), points[k + 1]))
    return points, curves


gmsh.initialize()
gmsh.option.setNumber("General.Terminal", 0)
gmsh.model.add("sweep_frame_cuts")
occ = gmsh.model.occ
outer_points, outer = add_curves(add_side(0))
inner_points, inner = add_curves(add_side(THICKNESS))
loop = occ.addCurveLoop(outer + [occ.addLine(outer_points[-1], inner_points[-1])] + [-c for c in reversed(inner)] +
                        [occ.addLine(inner_points[0], outer_points[0])])
sheet = [entity for entity in occ.extrude([(2, occ.addPlaneSurface([loop]))], 0, LENGTH, 0) if entity[0] == 3]
tools = []
for x, y, width, height in WINDOWS:
    window = occ.addRectangle(x, y, -2 * THICKNESS, width, height, roundedRadius=WINDOW_RADIUS)
    tools += [entity for entity in occ.extrude([(2, window)], 0, 0, 4 * THICKNESS) if entity[0] == 3]
for x, y in PLATE_HOLES:
    tools.append((3, occ.addCylinder(x, y, -2 * THICKNESS, 0, 0, 4 * THICKNESS, HOLE_RADIUS)))
    occ.rotate(tools[-1:], x, y, 0, 0, 0, 1, math.pi / 2)
tools += [(3, occ.addCylinder(-HALF_WIDTH - 5, y, -BEND_RADIUS - FLANGE_HOLE_DISTANCE - HOLE_RADIUS, 2 * HALF_WIDTH + 10, 0, 0, HOLE_RADIUS)) for y in FLANGE_HOLES]
occ.cut(sheet, tools)
occ.synchronize()
assert len(gmsh.model.getEntities(3)) == 1
gmsh.write(str(MODELS / "sweep_frame_cuts.brep"))
gmsh.finalize()
