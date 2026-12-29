#PrePoMax Python Script
# PrePoMax.com -f box_and_cylinder.brep -u MM_TON_S_C --script Test_Model_Meshing_Batch.py -g No -x Yes -w <dir>
#Expected process exit code 0.
#
# Compare meshing two independent CAD parts in one call with meshing each on its own.
# A local size outside one part's allowed range must leave the other part meshable.

parts = list(pmx.model.geometry.parts)
assert len(parts) == 2
names = [part.name for part in reversed(parts)]
items = pmx.model.mesh.setup_items


def mesh_data(name):
    # Replacing a part can change its global numbers. Compare connectivity in the part's local order.
    part = pmx.model.parts[name]
    xyz = [tuple(point) for point in part.get_node_coordinates()]
    local = {int(node): i for i, node in enumerate(part.get_node_ids())}
    data = pmx.model.elements.get_data()
    index = {int(element): i for i, element in enumerate(data.ids)}
    connectivity = list(data.connectivity)
    elements = []
    for element in part.get_element_ids():
        i = index[int(element)]
        start = int(data.offsets[i])
        end = start + int(data.node_counts[i])
        elements.append(tuple(local[int(node)] for node in connectivity[start:end]))
    assert xyz and elements, name
    return xyz, elements


for part in parts:
    selection = pmx.create.selection_by_ids("geometry", "geometry", "parts", [part.id])
    items.add_transfinite_mesh("Grid_" + str(part.id), selection, recombine=True)

report = pmx.model.mesh.generate(names)
assert list(report) == names and not any(report.values()), report
batch = {name: mesh_data(name) for name in names}
for name in names:
    report = pmx.model.mesh.generate(name)
    assert not report[name], report
    assert mesh_data(name) == batch[name], name

bad = parts[1]
edge_id = int(bad.get_edge_data().ids[0])
edge = pmx.create.selection_by_ids("geometry", "geometry", "edges", {bad.id: [edge_id]})
items.add_local_mesh_size("Oversized", edge, element_size=1e6)
report = pmx.model.mesh.generate(names)
assert "Oversized" in report[names[0]] and not report[names[1]], report
assert mesh_data(names[1]) == batch[names[1]]
print("TEST PASSED")
