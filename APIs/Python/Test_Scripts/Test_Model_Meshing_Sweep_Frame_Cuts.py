#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a plane sweep source with windows or with a row of round holes is cut into regions beside them, and that a
#block of constant thickness is swept straight across it:
#
#  - A cover 4 mm thick, bent on both sides, with two rounded windows and five holes R3 in its top plate and two holes R3 in
#    each flange, 1.25 mm from the bend. The top plate is cut where the straight sides of the windows end, the flanges beside
#    their holes, and every region is a structured grid: the irregular nodes are the four around every hole and at most one at
#    every window.
#  - The mesh lines of the rectangular regions between the windows and the near edge of the top plate are straight and square.
#    Those beside the windows run straight on across the bends into the flanges, whose cuts lie at other places.
#  - The mesh is mirrored as the cover is, although gmsh spaces the nodes of its edges a little unevenly, and the nodes under
#    the top plate lie straight below those on it, also beside the bends, whose walls lean.
#  - The same cover without submapping takes no cuts.
#
#  sweep_frame_cuts.brep is written by Models/Generators/Make_Sweep_Frame_Cuts.py.
#
#  PrePoMax.com -f sweep_frame_cuts.brep -u MM_TON_S_C --script Test_Model_Meshing_Sweep_Frame_Cuts.py -g No -x Yes -w <dir>
#
#Expected process exit code 0.

import math
from System.Reflection import BindingFlags
from System.Windows.Forms import Application

THICKNESS = 4
HALF_WIDTH = 100
NUM_WINDOWS = 2
NUM_PLATE_HOLES = 5
WINDOW_SIDE = (26, 66)
WINDOW_BOTTOM = 34
WINDOW_EDGE = 76
WINDOW_STRAIGHT = (44, 68)
BEND_RADIUS = 8


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


main_form = [form for form in Application.OpenForms if form.GetType().Name == "FrmMain"][0]
output = main_form.GetType().GetField("_outputLines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(main_form)
part = [part for part in pmx.model.geometry.parts][0]


def mesh(submapped):
    """Sweeps the cover and returns its hexahedra, the coordinates and the output."""
    items = pmx.model.mesh.setup_items
    names = ["PyTest_Frames_Size", "PyTest_Frames_Sweep"]
    items.add_meshing_parameters(names[0], pmx.create.selection_by_ids('geometry', 'parts', 'parts', [part.id]),
                                 relative_size=False, max_size=10, min_size=0.5, second_order=False)
    items.add_sweep_mesh(names[1], pmx.create.selection_by_ids('geometry', 'geometry', 'parts', [part.id]),
                         algorithm_recombine="QuadDominant", transfinite_submapped=submapped)
    output.Clear()
    try:
        report = pmx.model.mesh.generate([part.name])
    finally:
        items.remove(names)
    check(report[part.name] == "", "meshing the cover reported: " + report[part.name])
    lines = [str(line) for line in output]
    data = pmx.model.elements.get_data()
    check(all(int(n) == 8 for n in data.node_counts), "the cover is not made of hexahedra only")
    offsets = [int(i) for i in data.offsets]
    connectivity = [int(i) for i in data.connectivity]
    hexahedra = [connectivity[i:i + 8] for i in offsets[:len(data.ids)]]
    mesh_part = [p for p in pmx.model.parts if p.name == part.name][0]
    xyz = dict(zip([int(i) for i in mesh_part.get_node_ids()], [list(c) for c in mesh_part.get_node_coordinates()]))
    return hexahedra, xyz, lines


SIDES = ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))


def get_quads(hexahedra, xyz, axis, value):
    """The sides of the hexahedra in a plane."""
    quads = [[h[i] for i in side] for h in hexahedra for side in SIDES]
    return [quad for quad in quads if all(abs(xyz[n][axis] - value) < 1E-6 for n in quad)]


def measure(name, quads, xyz):
    """The worst and the mean corner of the quads, and the number of irregular nodes inside their face."""
    worst, valences, sides = [], {}, {}
    for quad in quads:
        sines = []
        for c in range(4):
            node, after, before = quad[c], quad[(c + 1) % 4], quad[c - 1]
            a = [xyz[after][k] - xyz[node][k] for k in range(3)]
            b = [xyz[before][k] - xyz[node][k] for k in range(3)]
            cross = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
            sines.append(math.hypot(*cross) / (math.hypot(*a) * math.hypot(*b)))
            valences[node] = valences.get(node, 0) + 1
            side = (min(node, after), max(node, after))
            sides[side] = sides.get(side, 0) + 1
        worst.append(min(sines))
    edge_nodes = set(n for side, count in sides.items() if count == 1 for n in side)
    irregular = sum(1 for node, count in valences.items() if node not in edge_nodes and count != 4)
    mean = sum(worst) / len(worst)
    print("%s: %d quads, worst corner %.3f, mean %.3f, %d irregular nodes" % (name, len(quads), min(worst), mean, irregular))
    return min(worst), mean, irregular


def get_bend_slant(hexahedra, xyz):
    """How far apart along the bends the two ends of a mesh line across an element of them lie at most."""
    slant, count = 0, 0
    for quad in [[h[i] for i in side] for h in hexahedra for side in SIDES]:
        angles = [math.atan2(abs(xyz[n][0]) - HALF_WIDTH + BEND_RADIUS, xyz[n][2] + BEND_RADIUS) for n in quad]
        radii = [math.hypot(abs(xyz[n][0]) - HALF_WIDTH + BEND_RADIUS, xyz[n][2] + BEND_RADIUS) for n in quad]
        if any(abs(r - BEND_RADIUS) > 1E-6 for r in radii) or min(angles) < -1E-6 or max(angles) > math.pi / 2 + 1E-6: continue
        count += 1
        for c in range(4):
            if abs(angles[c] - angles[c - 1]) > 0.1: slant = max(slant, abs(xyz[quad[c]][1] - xyz[quad[c - 1]][1]))
    print("bends: %d quads, mesh lines slanted by at most %.4f mm" % (count, slant))
    return slant


def count_missing(points, others):
    """How many of the points have none of the others within 1E-3 mm."""
    cells = {}
    for p in others: cells.setdefault(tuple(int(math.floor(x)) for x in p), []).append(p)
    missing = 0
    for p in points:
        i, j, k = [int(math.floor(x)) for x in p]
        near = [q for a in (-1, 0, 1) for b in (-1, 0, 1) for c in (-1, 0, 1) for q in cells.get((i + a, j + b, k + c), [])]
        if not any(math.dist(p, q) < 1E-3 for q in near): missing += 1
    return missing


CUT = "structured, 0 free"
REFUSED = "without the cuts"
hexahedra, xyz, lines = mesh(True)
print("\n".join(line for line in lines if "Submapping" in line))
check(sum(CUT in line for line in lines) == 3, "the top plate and the flanges are not all cut into structured regions")
check(not any(REFUSED in line for line in lines), "the cuts were refused")
plate = get_quads(hexahedra, xyz, 2, 0)
low, mean, irregular = measure("top plate", plate, xyz)
check(irregular <= 4 * NUM_PLATE_HOLES + NUM_WINDOWS, "the top plate has too many irregular nodes")
check(low > 0.6 and mean > 0.9, "the cuts skew the top plate")
for side in (-1, 1):
    low, mean, irregular = measure("below a window", [quad for quad in plate if all(
        WINDOW_SIDE[0] - 0.01 < side * xyz[n][0] < WINDOW_SIDE[1] + 0.01 and xyz[n][1] < WINDOW_BOTTOM + 0.01
        for n in quad)], xyz)
    check(low > 0.9999, "the mesh lines below a window bend")
    low, mean, irregular = measure("beside a window", [quad for quad in plate if all(
        side * xyz[n][0] > WINDOW_EDGE - 0.01 and WINDOW_STRAIGHT[0] - 0.01 < xyz[n][1] < WINDOW_STRAIGHT[1] + 0.01
        for n in quad)], xyz)
    check(low > 0.99, "the mesh lines beside a window do not run straight to the bend")
    low, mean, irregular = measure("flange", get_quads(hexahedra, xyz, 0, side * HALF_WIDTH), xyz)
    check(low > 0.3 and mean > 0.8, "the cuts skew a flange")
check(get_bend_slant(hexahedra, xyz) < 0.2, "the mesh lines do not run straight across the bends")
points = list(xyz.values())
check(count_missing([[-p[0], p[1], p[2]] for p in points], points) == 0, "the mesh is not mirrored as the cover is")
below = [xyz[n] for n in set(n for quad in get_quads(hexahedra, xyz, 2, -THICKNESS) for n in quad)]
above = [xyz[n] for n in set(n for quad in plate for n in quad)]
check(count_missing([[p[0], p[1], -THICKNESS] for p in above], below) == 0, "the sweep lines of the top plate are not straight")

hexahedra, xyz, lines = mesh(False)
measure("top plate without submapping", get_quads(hexahedra, xyz, 2, 0), xyz)
check(not any("split into" in line for line in lines), "the sources were cut without submapping")
print("TEST PASSED")
