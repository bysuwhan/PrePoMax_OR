#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a plate with holes whose rounded end is much shorter than the straight end across is not meshed by one grid
#(SubmapFaceDetector.IsStretched), as a shell and as the source of a sweep. The grid gives both ends as many elements, so
#those of the arc come out at less than half of the element size:
#
#  - With one hole the plate is split into patches: no irregular node, and rows that run around the hole.
#  - With three holes it gets no patches, whose rows would wind around the holes, but the free mesh, the source of the sweep
#    with its cuts where these are better. The arc has the elements of its own length.
#  - A rounded end that is not that short, and two straight ends however unlike, keep the grid: as many elements on either
#    end, and four irregular nodes at every hole.
#  - The rounded end of a folded plate gets cuts between its holes that leave a region whose rim crosses itself, which gmsh
#    never ends on: the face is left whole. The nodes of the fold, moved to face those of the grid beyond it, are not left
#    more than two elements apart.
#
#  submap_rounded_ends.brep is written by Models/Generators/Make_Submap_Rounded_Ends.py: the solids at x = 0 and x = 600,
#  the faces of the same shape at x = 300 and x = 900, the shorter end at x = 1200 and the straight ends at x = 1500.
#  submap_rounded_ends_folded.brep, which it writes as well, is the skin of the solid of split_periodic_mirrored.brep.
#
#  PrePoMax.com -f submap_rounded_ends.brep -u MM_TON_S_C --script Test_Model_Meshing_Submap_Rounded_Ends.py -g No -x Yes
#               -w <dir>
#
#Expected process exit code 0.

import math
import os
import sys

MODELS = os.path.join(os.path.dirname(os.path.abspath(sys.argv[0])), "Models")
RADIUS = 30.0
SIZE = 8.0
FOLDED_SIZE = 11.9


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


def find_parts():
    parts = {}
    for part in pmx.model.geometry.parts:
        parts[int(math.floor(min(c[0] for c in part.get_vertex_data().coordinates) / 300 + 0.5)) * 300] = part
    check(sorted(parts) == [0, 300, 600, 900, 1200, 1500], "the parts of submap_rounded_ends.brep were not found")
    return parts


def mesh(part, sweep, size=SIZE):
    """Meshes the part and returns the quads of its face at z = 0 and the coordinates."""
    items = pmx.model.mesh.setup_items
    names = ["PyTest_Rounded_Size", "PyTest_Rounded_Mesh"]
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
    if not sweep: return elements, xyz
    check(all(len(element) == 8 for element in elements), part.name + " is not made of hexahedra only")
    source = [side for h in elements for side in (h[:4], h[4:]) if all(abs(xyz[n][2]) < 1E-6 for n in side)]
    check(len(source) > 0 and len(elements) % len(source) == 0, "the layers of " + part.name + " do not match")
    return source, xyz


def worst_corner(quad, xyz):
    """The smallest sine of a corner of the quad, negative where it folds."""
    sines = []
    for c in range(4):
        p, a, b = [xyz[quad[(c + k) % 4]] for k in (0, 1, 3)]
        u, v = (a[0] - p[0], a[1] - p[1]), (b[0] - p[0], b[1] - p[1])
        sines.append((u[0] * v[1] - u[1] * v[0]) / (math.hypot(*u) * math.hypot(*v)))
    return max(min(sines), -max(sines))


def measure(name, quads, xyz, x):
    """The irregular nodes, the mean corner, the lengths of the elements on the arc and the elements on the straight end."""
    check(all(len(quad) == 4 for quad in quads), "the " + name + " has triangles")
    uses, valence = {}, {}
    for quad in quads:
        for c in range(4):
            side = tuple(sorted((quad[c], quad[(c + 1) % 4])))
            uses[side] = uses.get(side, 0) + 1
            valence[quad[c]] = valence.get(quad[c], 0) + 1
    edges = [side for side, count in uses.items() if count == 1]
    boundary = set(node for side in edges for node in side)
    irregular = sum(1 for node, count in valence.items() if node not in boundary and count != 4)
    end = max(xyz[node][0] for node in boundary)
    straight = sum(1 for side in edges if all(abs(xyz[node][0] - end) < 1E-6 for node in side))
    arc = [math.hypot(xyz[a][0] - xyz[b][0], xyz[a][1] - xyz[b][1]) for a, b in edges
           if all(abs(math.hypot(xyz[node][0] - x, xyz[node][1]) - RADIUS) < 1E-3 for node in (a, b))]
    worst = [worst_corner(quad, xyz) for quad in quads]
    mean = sum(worst) / len(worst)
    print("%s: %d quads, %d irregular nodes, worst corner %.3f, mean %.3f, %d elements on the arc, %d on the straight end" %
          (name, len(quads), irregular, min(worst), mean, len(arc), straight))
    check(min(worst) > 0.6, "the worst corner of the %s is %.3f" % (name, min(worst)))
    return irregular, mean, arc, straight


parts = find_parts()
for x, sweep in ((0, True), (300, False)):
    name = "plate with one hole, " + ("swept" if sweep else "as a shell")
    irregular, mean, arc, straight = measure(name, *mesh(parts[x], sweep), x)
    check(irregular == 0, "the %s has %d irregular nodes" % (name, irregular))
    check(mean > 0.96, "the mean corner of the %s is %.3f" % (name, mean))
    check(max(arc) < 1.5 * min(arc), "the elements on the arc of the %s are uneven" % name)

for x, sweep in ((600, True), (900, False)):
    name = "plate with three holes, " + ("swept" if sweep else "as a shell")
    irregular, mean, arc, straight = measure(name, *mesh(parts[x], sweep), x)
    check(irregular > 0, "the %s is split into patches" % name)
    check(mean > 0.9, "the mean corner of the %s is %.3f" % (name, mean))
    check(min(arc) > 0.6 * SIZE, "an element on the arc of the %s is %.2f mm long" % (name, min(arc)))

irregular, mean, arc, straight = measure("plate with a longer rounded end", *mesh(parts[1200], False), 1200)
check(len(arc) == 2 * straight, "the plate with the longer rounded end is not meshed by one grid")

quads, xyz = mesh(parts[1500], False)
irregular, mean, arc, straight = measure("plate with straight ends", quads, xyz, 1500)
uses = {}
for quad in quads:
    for c in range(4):
        side = tuple(sorted((quad[c], quad[(c + 1) % 4])))
        uses[side] = uses.get(side, 0) + 1
short = sum(1 for side, count in uses.items() if count == 1 and all(abs(xyz[node][0] - 1500) < 1E-6 for node in side))
check(short == straight and irregular == 12, "the plate with straight ends is not meshed by one grid")

known = set(part.name for part in pmx.model.geometry.parts)
pmx.import_file(os.path.join(MODELS, "submap_rounded_ends_folded.brep"))
folded = [part for part in pmx.model.geometry.parts if part.name not in known]
check(len(folded) == 1, "submap_rounded_ends_folded.brep is not one part")
quads, xyz = mesh(folded[0], False, FOLDED_SIZE)
check(all(len(quad) == 4 for quad in quads), "the folded plate has triangles")
longest = max(math.dist(xyz[quad[c]], xyz[quad[c - 1]]) for quad in quads for c in range(4))
print("folded plate: %d quads, longest side %.1f" % (len(quads), longest))
check(longest < 2.2 * FOLDED_SIZE, "a side of the folded plate is %.1f mm long" % longest)
print("TEST PASSED")
