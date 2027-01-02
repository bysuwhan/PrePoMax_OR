#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks a compound meshed by a tetrahedral gmsh item that recombines its triangles. gmsh stands no pyramids on both sides
#of a face two solids share ("Pyramid top vertex already classified on volume 1 (!= 2) - non-manifold quad boundaries not
#supported yet"), so the volumes of such a compound are filled by Netgen.
#
#  - the models are written by gmsh as BREP files into a temporary folder: two boxes that share a face, and a box split
#    along its diagonal into two wedges with an edge of 34 degrees;
#  - every solid holds tetrahedra and pyramids, with nothing inverted or poor, for every recombination and in both orders;
#  - the quadrilaterals at the sharp edges of the wedges are split into triangles, since the pyramids on them would run
#    into each other, and the boxes, which have no sharp edge, keep a pyramid on both sides of the face they share;
#  - a surface set to Tetrahedra by a face meshing item, also the shared one, is left out of the recombination.
#
#  PrePoMax.com -u MM_TON_S_C --script Test_Model_Meshing_Recombined_Compound.py -g No -x Yes -w <dir>
#
#Expected process exit code 0.

import os
import shutil
import tempfile
import clr
clr.AddReference('GmshCommon')
from GmshCommon import Gmsh
from System import Array, Int32, Double, Tuple

OCC = Gmsh.Model.OCC


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


def dimtags(dim, tags):
    return Array[Tuple[Int32, Int32]]([Tuple[Int32, Int32](dim, t) for t in tags])


def face(points):
    ids = [OCC.AddPoint(x, y, z) for x, y, z in points]
    lines = [OCC.AddLine(ids[k], ids[(k + 1) % len(ids)]) for k in range(len(ids))]
    return OCC.AddPlaneSurface(Array[Int32]([OCC.AddCurveLoop(Array[Int32](lines))]))


def prism(points, dz):
    extruded = OCC.Extrude(dimtags(2, [face(points)]), 0.0, 0.0, dz, None, Array[Int32]([]), Array[Double]([]), False)
    return [t.Item2 for t in extruded if t.Item1 == 3][0]


def boxes():
    lower, upper = [prism([(0, 0, z), (6, 0, z), (6, 6, z), (0, 6, z)], 4.0) for z in (0.0, 4.0)]
    OCC.Fragment(dimtags(3, [lower]), dimtags(3, [upper]), None, None, True, True)


def wedges():
    first = prism([(0, 0, 0), (6, 0, 0), (0, 4, 0)], 4.0)
    second = prism([(6, 0, 0), (6, 4, 0), (0, 4, 0)], 4.0)
    OCC.Fragment(dimtags(3, [first]), dimtags(3, [second]), None, None, True, True)


MODELS = {"boxes": boxes, "wedges": wedges}


def items():
    return pmx.model.mesh.setup_items


def count_elements(part_name, shape, min_quality=-2.0):
    sets = pmx.model.element_sets
    ids = list(sets.add_from_quality("Quality", "minSICN", [part_name], True, min_quality,
                                     element_shapes=shape).get_element_ids())
    sets.remove(["Quality"])
    return len(ids)


def open_model(folder, name):
    path = os.path.join(folder, name + ".brep")
    Gmsh.Initialize()
    Gmsh.Option.SetNumber("General.Terminal", 0)
    Gmsh.Model.Add("m")
    MODELS[name]()
    OCC.Synchronize()
    Gmsh.Write(path)
    Gmsh.FinalizeAll()
    if not pmx.model.is_open() or str(pmx.model.properties.model_space) in ("Undefined", "None"):
        pmx.model.properties.model_space = "ThreeD"
        pmx.model.properties.unit_system = "MM_TON_S_C"
    for collection in [items(), pmx.model.parts, pmx.model.geometry.parts]:
        names = list(collection.get_names())
        if len(names) > 0: collection.remove(names)
    pmx.import_file(path)
    parts = pmx.model.geometry.parts
    return [part for part in parts if part.get_face_data().count == 0][0]


def select_parts(selected):
    return pmx.create.selection_by_ids('geometry', 'geometry', 'parts', [part.id for part in selected])


def select_plane(part, z):
    data = part.get_face_data()
    ids = [int(data.ids[i]) for i in range(data.count)
           if abs(abs(data.normals[i][2]) - 1) < 1e-6 and abs(data.centroids[i][2] - z) < 1e-6]
    check(len(ids) == 1, "%s has %d faces at z = %g" % (part.name, len(ids), z))
    return pmx.create.selection_by_ids('geometry', 'geometry', 'surfaces', {part.id: ids})


def check_triangles(name, z, what):
    """Every element with a face on the plane stands on a triangle there."""
    part = pmx.model.parts[name]
    on_plane = set(int(i) for i, c in zip(part.get_node_ids(), part.get_node_coordinates()) if abs(c[2] - z) < 1e-6)
    data = pmx.model.elements.get_data()
    ids = set(int(i) for i in part.get_element_ids())
    offsets, connectivity = [int(i) for i in data.offsets], [int(i) for i in data.connectivity]
    counts = {3: 0, 4: 0}
    for k, element_id in enumerate(data.ids):
        if int(element_id) not in ids: continue
        offset = offsets[k]
        corners = 4 if int(data.node_counts[k]) in (4, 10) else 5
        number = sum(1 for i in connectivity[offset:offset + corners] if i in on_plane)
        if number in counts: counts[number] += 1
    print("%s, %s: %d triangles, %d quadrilaterals at z = %g" % (what, name, counts[3], counts[4], z))
    check(counts[3] > 0 and counts[4] == 0, what + " has quadrilaterals on the surface set to triangles")


def check_mesh(compound, what, all_quads):
    report = pmx.model.mesh.generate([compound.name])[compound.name]
    check(report == "", what + " was not meshed: " + report)
    names = list(pmx.model.parts.get_names())
    check(len(names) == 2, what + " has the mesh parts " + str(names))
    for name in names:
        part = pmx.model.parts[name]
        pyramids, tetrahedra = [count_elements(name, shape) for shape in ("Pyramid", "Tetrahedron")]
        quads, triangles = count_boundary(part)
        print("%s, %s: %d pyramids, %d tetrahedra on %d quadrilaterals and %d triangles" %
              (what, name, pyramids, tetrahedra, quads, triangles))
        check(pyramids > 0 and tetrahedra > 0, what + " lacks pyramids or tetrahedra")
        check(pyramids + tetrahedra == len(list(part.get_element_ids())), what + " has other elements")
        check(pyramids == quads, what + " has a quadrilateral without a pyramid")
        check(not all_quads or triangles == 0, what + " has triangles on its structured faces")
        check(all_quads or triangles > 0, what + " has no split quadrilaterals")
        check(len(list(part.get_inverted_element_ids())) == 0, what + " has inverted elements")
        for shape, count in [("Pyramid", pyramids), ("Tetrahedron", tetrahedra)]:
            check(count_elements(name, shape, 0.1) == count, "%s has a poor %s" % (what, shape))
    shared = set.intersection(*[set(int(i) for i in pmx.model.parts[name].get_node_ids()) for name in names])
    check(len(shared) > 0, what + " shares no nodes")


def count_boundary(part):
    """The numbers of quadrilaterals and triangles that bound the part."""
    data = pmx.model.elements.get_data()
    ids = set(int(i) for i in part.get_element_ids())
    offsets, connectivity = [int(i) for i in data.offsets], [int(i) for i in data.connectivity]
    counts = {}
    for k, element_id in enumerate(data.ids):
        if int(element_id) not in ids: continue
        number = int(data.node_counts[k])
        n = connectivity[offsets[k]:offsets[k] + number]
        if number in (4, 10): faces = [n[:3], [n[0], n[1], n[3]], [n[1], n[2], n[3]], [n[2], n[0], n[3]]]
        else: faces = [n[:4]] + [[n[i], n[(i + 1) % 4], n[4]] for i in range(4)]
        for f in faces: counts[frozenset(f)] = counts.get(frozenset(f), 0) + 1
    free = [len(f) for f, count in counts.items() if count == 1]
    return free.count(4), free.count(3)


folder = tempfile.mkdtemp(prefix="pytest_recombined_")
try:
    for name in ["boxes", "wedges"]:
        compound = open_model(folder, name)
        cells = [part for part in pmx.model.geometry.parts if part.name != compound.name]
        items().add_meshing_parameters("Size", select_parts([compound]), relative_size=False, max_size=1.0, min_size=0.1,
                                       second_order=False)
        items().add_tetrahedral_gmsh("Mesher", select_parts(cells), transfinite_four_sided=True)
        for recombine in ["Simple", "Blossom", "SimpleFullQuad", "BlossomFullQuad", "QuadDominant"]:
            items().replace_tetrahedral_gmsh("Mesher", algorithm_recombine=recombine)
            check_mesh(compound, "the %s by %s" % (name, recombine), name == "boxes")
        items().replace_meshing_parameters("Size", second_order=True)
        check_mesh(compound, "the %s of second order" % name, name == "boxes")
        items().replace_meshing_parameters("Size", second_order=False)
        # The top of the first solid is the shared face of the boxes
        for recombine, mesh_type in [("Simple", "Transfinite"), ("BlossomFullQuad", "Transfinite"), ("Simple", "Free")]:
            if name == "wedges" and mesh_type == "Transfinite" and recombine != "Simple": continue
            items().replace_tetrahedral_gmsh("Mesher", algorithm_recombine=recombine)
            items().add_face_meshing("Face", select_plane(cells[0], 4.0), mesh_type=mesh_type, volume_elements="Tetrahedra")
            what = "the %s by %s with %s triangles" % (name, recombine, mesh_type)
            check_mesh(compound, what, False)
            for cell in cells if name == "boxes" else cells[:1]: check_triangles(cell.name, 4.0, what)
            items().remove(["Face"])
finally:
    shutil.rmtree(folder, ignore_errors=True)
print("TEST PASSED")
