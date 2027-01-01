#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a plane sweep source no single grid fits is cut beside its windows, and that only the round heads of it stay free:
#
#  - A plate 4 mm thick: a bar with a window, a hole below it and two holes in the web on either side, and a round head with a
#    window and eight holes at either end. The bar below and above its window, the square around the hole and the two webs are
#    structured grids, the heads are meshed freely.
#  - The webs end at a straight cut across the narrowest place between a corner of the window of the head and the fillet the
#    bar runs into the head with.
#  - The mesh lines above and below the window are straight, the irregular nodes there are the four around the hole, and those
#    of the webs the four around each hole and at most two at each corner of a window.
#  - The mesh is mirrored as the plate is and has no wedges.
#  - The same plate without submapping takes no cuts.
#
#  sweep_head_cuts.brep is written by Models/Generators/Make_Sweep_Head_Cuts.py.
#
#  PrePoMax.com -f sweep_head_cuts.brep -u MM_TON_S_C --script Test_Model_Meshing_Sweep_Head_Cuts.py -g No -x Yes -w <dir>
#
#Expected process exit code 0.

import math
from System.Reflection import BindingFlags
from System.Windows.Forms import Application

WINDOW_STRAIGHT = 31
WINDOW_HEIGHTS = (22, 38)
WEB_END = 74
CORNER_CENTER, CORNER_RADIUS = (84, 33), 5
FILLET_CENTER, FILLET_RADIUS = (120 - math.sqrt(50 ** 2 - 22 ** 2), 52), 8


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


main_form = [form for form in Application.OpenForms if form.GetType().Name == "FrmMain"][0]
output = main_form.GetType().GetField("_outputLines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(main_form)
part = [part for part in pmx.model.geometry.parts][0]


def mesh(submapped):
    """Sweeps the plate and returns its hexahedra, the coordinates and the output."""
    items = pmx.model.mesh.setup_items
    names = ["PyTest_Heads_Size", "PyTest_Heads_Sweep"]
    items.add_meshing_parameters(names[0], pmx.create.selection_by_ids('geometry', 'parts', 'parts', [part.id]),
                                 relative_size=False, max_size=10, min_size=0.5, second_order=False)
    items.add_sweep_mesh(names[1], pmx.create.selection_by_ids('geometry', 'geometry', 'parts', [part.id]),
                         algorithm_recombine="QuadDominant", transfinite_submapped=submapped)
    output.Clear()
    try:
        report = pmx.model.mesh.generate([part.name])
    finally:
        items.remove(names)
    check(report[part.name] == "", "meshing the plate reported: " + report[part.name])
    lines = [str(line) for line in output]
    data = pmx.model.elements.get_data()
    check(all(int(n) == 8 for n in data.node_counts), "the plate is not made of hexahedra only")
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


def get_cut_nodes(quads, xyz, side):
    """The nodes on the straight way between the corner of the window of a head and the fillet beside it, its ends left out."""
    dx, dy = FILLET_CENTER[0] - CORNER_CENTER[0], FILLET_CENTER[1] - CORNER_CENTER[1]
    length = math.hypot(dx, dy)
    nodes = set()
    for n in set(n for quad in quads for n in quad):
        x, y = side * xyz[n][0] - CORNER_CENTER[0], xyz[n][1] - CORNER_CENTER[1]
        along, across = (x * dx + y * dy) / length, (x * dy - y * dx) / length
        if abs(across) < 0.3 and CORNER_RADIUS + 0.1 < along < length - FILLET_RADIUS - 0.1: nodes.add(n)
    return nodes


hexahedra, xyz, lines = mesh(True)
print("\n".join(line for line in lines if "Submapping" in line))
check(any("8 regions (6 structured, 2 free)" in line for line in lines), "the plate is not cut into its bar, its webs and heads")
check(not any("without the cuts" in line for line in lines), "the cuts were refused")
top = get_quads(hexahedra, xyz, 2, 4)
low, mean, irregular = measure("plate", top, xyz)
check(low > 0.6 and mean > 0.9, "the cuts skew the plate")
bar = [quad for quad in top if all(abs(xyz[n][0]) < WINDOW_STRAIGHT + 0.01 for n in quad)]
low, mean, irregular = measure("above the window", [quad for quad in bar if all(
    xyz[n][1] > WINDOW_HEIGHTS[1] - 0.01 for n in quad)], xyz)
check(low > 0.99 and irregular == 0, "the mesh lines above the window bend")
low, mean, irregular = measure("below the window", [quad for quad in bar if all(
    xyz[n][1] < WINDOW_HEIGHTS[0] + 0.01 for n in quad)], xyz)
check(irregular == 4 and mean > 0.95, "the mesh lines below the window do not run straight past the hole")
for side in (-1, 1):
    low, mean, irregular = measure("web", [quad for quad in top if all(
        WINDOW_STRAIGHT - 0.01 < side * xyz[n][0] < WEB_END for n in quad)], xyz)
    check(low > 0.6 and mean > 0.93 and irregular <= 16, "a web is not a structured grid")
    check(len(get_cut_nodes(top, xyz, side)) > 0, "a web does not end at the narrowest place beside the fillet")
points = list(xyz.values())
check(count_missing([[-p[0], p[1], p[2]] for p in points], points) == 0, "the mesh is not mirrored as the plate is")

hexahedra, xyz, lines = mesh(False)
measure("plate without submapping", get_quads(hexahedra, xyz, 2, 4), xyz)
check(not any("split into" in line for line in lines), "the source was cut without submapping")
print("TEST PASSED")
