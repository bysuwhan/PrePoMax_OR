#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that the lines of a quad mesh run smoothly and that neighbouring elements have similar sizes (QuadLineGrade,
#QuadLineSmoother, KeepUnlessSmoother), on three plates with holes, each as a shell and as the source of a sweep, with two
#element sizes:
#
#  - A plate with rounded corners and three holes in a triangle.
#  - A plate of two round ends with a hole in each.
#  - A plate that is its own mirror image. The source of its sweep, whose grid is one as well, has to stay so.
#
#A line of the mesh goes on through every inner node of four quads. Its turn there is compared with its turns at the nodes
#before and after, so that a line that bends evenly around a hole counts as smooth. The change of size is that of the lengths
#of two quads across their common side. The limits hold for all but one in 20 of the turns and changes, as the lines have to
#turn at the irregular nodes.
#
#  smooth_lines.brep is written by Models/Generators/Make_Smooth_Lines.py: the solids at y = 0 and the faces at y = 400.
#
#  PrePoMax.com -f smooth_lines.brep -u MM_TON_S_C --script Test_Model_Meshing_Smooth_Lines.py -g No -x Yes -w <dir>
#
#Expected process exit code 0.

import math


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


def find_parts():
    parts = {}
    for part in pmx.model.geometry.parts:
        points = part.get_vertex_data().coordinates
        x, y = [0.5 * (min(c[k] for c in points) + max(c[k] for c in points)) for k in (0, 1)]
        parts[(int(round(x / 300)) * 300, y > 200)] = part
    check(len(parts) == 6, "the parts of smooth_lines.brep were not found: " + str(sorted(parts)))
    return parts


def mesh(part, size, sweep):
    """Meshes the part and returns the quads of its face at z = 0, all turning the same way, and the coordinates."""
    items = pmx.model.mesh.setup_items
    names = ["PyTest_Lines_Size", "PyTest_Lines_Mesh"]
    items.add_meshing_parameters(names[0], pmx.create.selection_by_ids('geometry', 'parts', 'parts', [part.id]),
                                 relative_size=False, max_size=size, min_size=size / 10, second_order=False)
    selection = pmx.create.selection_by_ids('geometry', 'geometry', 'parts', [part.id])
    if sweep: items.add_sweep_mesh(names[1], selection, algorithm_recombine="QuadDominant")
    else: items.add_shell_gmsh(names[1], selection, algorithm_recombine="QuadDominant")
    try:
        report = pmx.model.mesh.generate([part.name])
    finally:
        items.remove(names)
    check(report[part.name] == "", "meshing " + part.name + " reported: " + report[part.name])
    data = pmx.model.elements.get_data()
    offsets = [int(i) for i in data.offsets]
    connectivity = [int(i) for i in data.connectivity]
    counts = [int(n) for n in data.node_counts]
    index = dict((int(element_id), i) for i, element_id in enumerate(data.ids))
    mesh_part = [p for p in pmx.model.parts if p.name == part.name][0]
    xyz = dict(zip([int(i) for i in mesh_part.get_node_ids()], [list(c) for c in mesh_part.get_node_coordinates()]))
    elements = [connectivity[offsets[i]:offsets[i] + counts[i]] for i in [index[int(e)] for e in mesh_part.get_element_ids()]]
    if sweep: elements = [side for h in elements for side in (h[:4], h[4:]) if all(abs(xyz[n][2]) < 1E-6 for n in side)]
    check(len(elements) > 0 and all(len(quad) == 4 for quad in elements), part.name + " is not made of quads only")
    return [quad if get_area(quad, xyz) > 0 else quad[::-1] for quad in elements], xyz


def get_area(quad, xyz):
    a, b, c, d = [xyz[node] for node in quad]
    return 0.5 * ((c[0] - a[0]) * (d[1] - b[1]) - (c[1] - a[1]) * (d[0] - b[0]))


def get_worst_corner(quad, xyz):
    sines = []
    for c in range(4):
        p, a, b = [xyz[quad[(c + k) % 4]] for k in (0, 1, 3)]
        u, v = (a[0] - p[0], a[1] - p[1]), (b[0] - p[0], b[1] - p[1])
        sines.append((u[0] * v[1] - u[1] * v[0]) / (math.hypot(*u) * math.hypot(*v)))
    return min(sines)


def get_kinks(quads, xyz):
    """The turn of every line at every inner node of four quads against its mean turn at the nodes before and after."""
    after = dict(((quad[c], quad[(c + 1) % 4]), quad[c - 1]) for quad in quads for c in range(4))
    rings = {}
    for quad in quads:
        for c in range(4):
            node, ring = quad[c], [quad[(c + 1) % 4]]
            while (node, ring[-1]) in after and len(ring) < 5: ring.append(after[(node, ring[-1])])
            if len(ring) == 5 and ring[0] == ring[4]: rings[node] = ring[:4]

    def get_turn(a, node, b):
        u, v = [(xyz[q][0] - xyz[p][0], xyz[q][1] - xyz[p][1]) for p, q in ((a, node), (node, b))]
        return math.degrees(math.atan2(u[0] * v[1] - u[1] * v[0], u[0] * v[0] + u[1] * v[1]))

    kinks = []
    for node, ring in rings.items():
        for k in (0, 1):
            a, b = ring[k], ring[k + 2]
            turns = []
            if a in rings: turns.append(get_turn(rings[a][(rings[a].index(node) + 2) % 4], a, node))
            if b in rings: turns.append(get_turn(node, b, rings[b][(rings[b].index(node) + 2) % 4]))
            kinks.append(abs(get_turn(a, node, b) - (sum(turns) / len(turns) if turns else 0)))
    return kinks


def get_jumps(quads, xyz):
    """The ratio of the lengths of every two neighbours across their common side."""
    lengths = {}
    for quad in quads:
        for c in range(4):
            a, b, d, e = [xyz[quad[(c + k) % 4]] for k in range(4)]
            length = 0.5 * math.hypot(a[0] + b[0] - d[0] - e[0], a[1] + b[1] - d[1] - e[1])
            lengths.setdefault(tuple(sorted((quad[c], quad[(c + 1) % 4]))), []).append(length)
    return [max(pair) / min(pair) for pair in lengths.values() if len(pair) == 2]


def get_side_ratio(quad, xyz):
    sides = [math.hypot(*[xyz[quad[c]][k] - xyz[quad[c - 1]][k] for k in (0, 1)]) for c in range(4)]
    return max(sides) / min(sides)


def get_mirror_distance(quads, xyz, x):
    nodes = set(node for quad in quads for node in quad)
    return max(min(math.hypot(2 * x - xyz[node][0] - xyz[other][0], xyz[node][1] - xyz[other][1]) for other in nodes)
               for node in nodes)


parts = find_parts()
names = {0: "plate with three holes", 300: "plate with two holes", 600: "mirrored plate"}
# The turn in degrees, the change of size and the ratio of the sides of a quad allowed for each plate and element size
limits = {(0, 9.0): (5, 1.33, 4), (0, 14.0): (19, 1.8, 5.5), (300, 9.0): (13, 1.7, 6), (300, 14.0): (14, 1.8, 5),
          (600, 9.0): (16, 2.42, 8), (600, 14.0): (21, 2.25, 9)}
for size in (9.0, 14.0):
    for (x, is_face), part in sorted(parts.items()):
        name = "%s as a %s, %g mm" % (names[x], "shell" if is_face else "sweep", size)
        quads, xyz = mesh(part, size, not is_face)
        kinks = sorted(get_kinks(quads, xyz))
        jumps = sorted(get_jumps(quads, xyz))
        corners = [get_worst_corner(quad, xyz) for quad in quads]
        ratio = max(get_side_ratio(quad, xyz) for quad in quads)
        kink, jump = [values[int(0.95 * len(values))] for values in (kinks, jumps)]
        print("%s: %d quads, kinks to %.1f degrees, one in 20 above %.1f, sizes to %.2f times the next one, one in 20 above "
              "%.2f, sides to 1:%.2f, corners from %.3f, mean %.3f" %
              (name, len(quads), kinks[-1], kink, jumps[-1], jump, ratio, min(corners), sum(corners) / len(corners)))
        max_kink, max_jump, max_ratio = limits[(x, size)]
        check(kink <= max_kink, "%s: one in 20 turns differs by more than %.1f degrees from those beside it" % (name, kink))
        check(jump <= max_jump, "%s: one in 20 quads is more than %.2f times as long as the next one" % (name, jump))
        check(ratio <= max_ratio, "%s: the sides of a quad are 1:%.2f" % (name, ratio))
        check(min(corners) > 0.45, "%s: the sine of the worst corner is %.3f" % (name, min(corners)))
        if x == 600 and not is_face:
            distance = get_mirror_distance(quads, xyz, x)
            check(distance < 1E-6, "%s: a node is %.3g mm from the mirror image of the nearest one" % (name, distance))
print("TEST PASSED")
