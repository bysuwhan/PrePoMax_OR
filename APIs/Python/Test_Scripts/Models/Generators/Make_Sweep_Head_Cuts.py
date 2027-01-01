"""Rebuild sweep_head_cuts.brep with the repository's Gmsh 4.13 Python SDK.

A plate 4 mm thick, mirrored across x = 0: a bar with a window, a hole below it and two holes in the web on either side of it,
and a round head at either end. The bar runs into the heads with fillets, and the window of each head has a corner beside the
upper one. The heads have a large hole and a row of small ones along their rim.
The seams of the holes lie along y, so that they are mirrored too.
"""
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[5] / "ThirdParty/gmsh-4.13.0-Windows64-sdk/lib"))
import gmsh

MODELS = Path(__file__).resolve().parents[1]
THICKNESS = 4
BAR = (120, 44)
HEAD = (120, 30, 42)
FILLET_RADIUS = 8
WINDOWS = [(-36, 22, 72, 16), (79, 22, 29, 16), (-108, 22, 29, 16)]
WINDOW_RADIUS = 5
SMALL_HOLE = 2.5
HOLES = [(0, 11, SMALL_HOLE), (57.5, 11, SMALL_HOLE), (57.5, 30, SMALL_HOLE), (134, 30, 8)]
RIM_HOLES = (35, SMALL_HOLE, [100, 60, 20, -20, -60, -100])

gmsh.initialize()
gmsh.option.setNumber("General.Terminal", 0)
gmsh.model.add("sweep_head_cuts")
occ = gmsh.model.occ
bar = occ.addBox(-BAR[0], 0, 0, 2 * BAR[0], BAR[1], THICKNESS)
heads = [(3, occ.addCylinder(side * HEAD[0], HEAD[1], 0, 0, 0, THICKNESS, HEAD[2])) for side in (-1, 1)]
plate, _ = occ.fuse([(3, bar)], heads)
occ.synchronize()
corners = []
for _, curve in gmsh.model.getEntities(1):
    box = gmsh.model.getBoundingBox(1, curve)
    if abs(box[5] - box[2] - THICKNESS) < 1E-3 and box[3] - box[0] < 1E-3 and min(abs(box[1]), abs(box[1] - BAR[1])) < 1E-3:
        corners.append(curve)
assert len(corners) == 4
plate = occ.fillet([plate[0][1]], corners, [FILLET_RADIUS])
tools = []
for x, y, width, height in WINDOWS:
    window = occ.addRectangle(x, y, -THICKNESS, width, height, roundedRadius=WINDOW_RADIUS)
    tools += [entity for entity in occ.extrude([(2, window)], 0, 0, 3 * THICKNESS) if entity[0] == 3]
holes = set(HOLES) | set((-x, y, radius) for x, y, radius in HOLES)
for angle in RIM_HOLES[2]:
    x = HEAD[0] + RIM_HOLES[0] * math.cos(math.radians(angle))
    y = HEAD[1] + RIM_HOLES[0] * math.sin(math.radians(angle))
    holes |= {(x, y, RIM_HOLES[1]), (-x, y, RIM_HOLES[1])}
for x, y, radius in sorted(holes):
    tools.append((3, occ.addCylinder(x, y, -THICKNESS, 0, 0, 3 * THICKNESS, radius)))
    occ.rotate(tools[-1:], x, y, 0, 0, 0, 1, math.pi / 2)
occ.cut(plate, tools)
occ.synchronize()
assert len(gmsh.model.getEntities(3)) == 1
gmsh.write(str(MODELS / "sweep_head_cuts.brep"))
gmsh.finalize()
