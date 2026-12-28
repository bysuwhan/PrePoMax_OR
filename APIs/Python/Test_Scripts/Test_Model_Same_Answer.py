#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a model gives a value known beforehand, and the same one in any unit system, moved and turned in space,
#after another step and with another element type. Every case is written once, in mm, ton, s and degrees C and in its
#own axes; a variant turns its numbers into other units or places the model in space, and the results are turned back
#before they are compared.
#
#The unit table of this script is its own, PrePoMax code is not used for it. The check itself is checked first.
#
#A script cannot replace the model it runs on, so this script starts itself in a session of its own for each case and
#variant ("solve <case> <variant>"). The solver is needed.
#
#  PrePoMax.com --script Test_Model_Same_Answer.py -g No -x Yes -w <work directory>
#
#Expected process exit code 0.

import concurrent.futures
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile

# A console program started from a process without a visible console opens a window of its own
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)

SCRIPT = os.path.abspath(sys.argv[0])
CHILD_TIMEOUT = 120
SESSIONS_AT_ONCE = 3

E = 210000.0
DENSITY = 7.85e-9
STEFAN_BOLTZMANN = 5.670374e-11
CENTRE = (10.0, 10.0, 10.0)


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


# Units and place of a variant ------------------------------------------------------------------------------------

# Exponents of length, mass, time and temperature difference
KINDS = {"one": (0, 0, 0, 0), "length": (1, 0, 0, 0), "area": (2, 0, 0, 0), "acceleration": (1, 0, -2, 0),
         "force": (1, 1, -2, 0), "stress": (-1, 1, -2, 0), "stiffness": (0, 1, -2, 0),
         "stiffness_per_area": (-2, 1, -2, 0), "density": (-3, 1, 0, 0), "energy": (2, 1, -2, 0),
         "conductivity": (1, 1, -3, -1), "expansion": (0, 0, 0, -1),
         "stefan_boltzmann": (0, 1, -3, -4)}
INCH = 25.4
POUND_FORCE = 4.4482216152605
# How many units of length, mass, time and temperature difference make one mm, ton, s and degree C, and the zero of the
# temperature
UNITS = {"MM_TON_S_C": (1.0, 1.0, 1.0, 1.0, 0.0), "M_KG_S_C": (1e-3, 1e3, 1.0, 1.0, 0.0),
         "M_TON_S_C": (1e-3, 1.0, 1.0, 1.0, 0.0),
         "IN_LB_S_F": (1 / INCH, 1e3 * INCH * 1e-3 / POUND_FORCE, 1.0, 1.8, 32.0)}


def rotation(axis, degrees):
    length = math.sqrt(sum(a * a for a in axis))
    x, y, z = [a / length for a in axis]
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    t = 1 - c
    return [[t * x * x + c, t * x * y - s * z, t * x * z + s * y],
            [t * x * y + s * z, t * y * y + c, t * y * z - s * x],
            [t * x * z - s * y, t * y * z + s * x, t * z * z + c]]


class Variant(object):
    """The units, the place and the element type a case is entered with, and the checks of its results."""

    def __init__(self, name):
        self.name = name
        self.unit_system = name if name in UNITS else "MM_TON_S_C"
        self.unit = UNITS[self.unit_system]
        self.turn = [[1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0]]
        self.shift = [0.0, 0.0, 0.0]
        if name == "place":
            self.turn, self.shift = rotation((1, 2, 3), 37), [130.0, -70.0, 55.0]
        self.later = name == "later"
        self.element = name if re.match("C[A-Z0-9]+$", name) else None
        self.checks = []
        check(name in UNITS or name in ("place", "later") or self.element, "the variant %s is not known" % name)

    def q(self, value, kind):
        """A value of the case in the units of the variant."""
        if kind == "temperature":
            return value * self.unit[3] + self.unit[4]
        for unit, power in zip(self.unit, KINDS[kind]):
            value *= unit ** power
        return value

    def back(self, value, kind):
        if kind == "temperature":
            return (value - self.unit[4]) / self.unit[3]
        return value / self.q(1.0, kind)

    def direction(self, vector):
        return [sum(self.turn[i][j] * vector[j] for j in range(3)) for i in range(3)]

    def vector(self, vector, kind):
        return [self.q(component, kind) for component in self.direction(vector)]

    def back_vector(self, vector, kind):
        return [self.back(sum(self.turn[j][i] * vector[j] for j in range(3)), kind) for i in range(3)]

    def point(self, point):
        return [(a + b) * self.unit[0] for a, b in zip(self.direction(point), self.shift)]

    def check(self, name, found, expected, tolerance, scale=None):
        """The tolerance is relative to the scale, or to the expected value without one."""
        self.checks.append([name, float(found), float(expected), tolerance * abs(expected if scale is None else scale)])


def failures(checks):
    return ["%s is %.6g, expected %.6g" % (name, found, expected) for name, found, expected, tolerance in checks
            if not abs(found - expected) <= tolerance]


# Meshes ----------------------------------------------------------------------------------------------------------

HEXA_FACES = {"S1": (0, 1, 2, 3), "S2": (4, 5, 6, 7), "S3": (0, 1, 5, 4), "S4": (1, 2, 6, 5), "S5": (2, 3, 7, 6),
              "S6": (3, 0, 4, 7)}
HEXA_SIDES = {"z0": "S1", "z1": "S2", "y0": "S3", "x1": "S4", "y1": "S5", "x0": "S6"}
QUAD_SIDES = {"y0": (0, 1), "x1": (1, 2), "y1": (2, 3), "x0": (3, 0)}


class Mesh(object):
    """Structured blocks and plates with a node set and a surface on each side, as N_<name>_x0 and S_<name>_x0."""

    def __init__(self):
        self.points = {}
        self.polar = {}
        self.lines = []
        self.node_sets = {}
        self.element_id = 0

    def add(self, name, origin, size, divisions, kind="C3D8", bend=False):
        """With bend the second coordinate is an angle in degrees about the z axis and the first one the radius."""
        ids = {}
        rows = []
        sides = {}
        two_d = not kind.startswith("C3D")
        levels = 1 if two_d else divisions[2]
        corners = [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)]
        if not two_d:
            corners += [(a, b, 1) for a, b, _ in corners]
        cells = [(i, j, k) for k in range(levels) for j in range(divisions[1]) for i in range(divisions[0])]
        for cell in cells:
            nodes = []
            for corner in corners:
                key = tuple(a + b for a, b in zip(cell, corner))
                if key not in ids:
                    ids[key] = len(self.points) + 1
                    p = [origin[m] + (key[m] * size[m] / divisions[m] if m < len(size) else 0.0) for m in range(3)]
                    self.polar[ids[key]] = p
                    if bend:
                        angle = math.radians(p[1])
                        p = [p[0] * math.cos(angle), p[0] * math.sin(angle), p[2]]
                    self.points[ids[key]] = p
                nodes.append(ids[key])
            self.element_id += 1
            rows.append(", ".join(str(a) for a in [self.element_id] + nodes))
            for m, axis in enumerate("xy" if two_d else "xyz"):
                for end, at in ((0, 0), (1, divisions[m] - 1)):
                    if cell[m] == at:
                        side = axis + str(end)
                        local = QUAD_SIDES[side] if two_d else HEXA_FACES[HEXA_SIDES[side]]
                        elements, side_nodes = sides.setdefault(side, ([], set()))
                        elements.append(self.element_id)
                        side_nodes.update(nodes[a] for a in local)
        self.lines += ["*Element, Type=%s, Elset=%s" % (kind, name)] + rows
        for side, (elements, side_nodes) in sides.items():
            self.node_sets["N_%s_%s" % (name, side)] = sorted(side_nodes)
            if not two_d:
                face = HEXA_SIDES[side]
                self.lines += ["*Elset, Elset=E_%s_%s" % (name, side)] + [str(a) for a in elements]
                self.lines += ["*Surface, Name=S_%s_%s, Type=Element" % (name, side),
                               "E_%s_%s, %s" % (name, side, face)]
        return self

    def open(self, v):
        """Imports the mesh into the model, placed and in the units of the variant."""
        path = os.path.join(pmx.work_directory, "mesh.inp")
        with open(path, "w") as writer:
            writer.write("*Node\n")
            for node_id, point in self.points.items():
                writer.write("%d, %s\n" % (node_id, ", ".join("%.12g" % a for a in v.point(point))))
            for name, ids in self.node_sets.items():
                self.lines += ["*Nset, Nset=" + name] + [str(a) for a in ids]
            writer.write("\n".join(self.lines) + "\n")
        pmx.import_file(path)
        return self

    def node(self, *point):
        return min(self.points, key=lambda a: sum((b - c) ** 2 for b, c in zip(self.points[a], point)))


# Building and reading --------------------------------------------------------------------------------------------

def region(kind, name):
    return pmx.create.region(kind, name)


def node_set(name):
    return region("NodeSetName", name)


def surface(name):
    return region("SurfaceName", name)


def nodes(ids):
    return pmx.create.selection_by_ids("femodel", "nodes", "nodes", [int(a) for a in ids])


def whole_part(name):
    names = [str(a) for a in pmx.model.element_sets.get_names()]
    return region("ElementSetName" if name in names else "PartName", name)


def components(prefix, vector):
    return {"%s%d" % (prefix, i + 1): component for i, component in enumerate(vector)}


def add_steel(v, poisson=0.0, conductivity=50.0):
    create = pmx.create
    pmx.model.materials.add("Steel", [create.elastic(v.q(E, "stress"), poisson),
                                      create.density(v.q(DENSITY, "density")),
                                      create.thermal_expansion(v.q(1.2e-5, "expansion"), v.q(20.0, "temperature")),
                                      create.thermal_conductivity(v.q(conductivity, "conductivity"))])


def add_block(v, size, divisions, **steel):
    mesh = Mesh().add("Blk", (0, 0, 0), size, divisions, v.element or "C3D8").open(v)
    add_steel(v, **steel)
    pmx.model.sections.add_solid("Section", "Steel", whole_part("Blk"))
    return mesh


def add_dynamic(v, time, increments, **options):
    return pmx.model.steps.add_dynamic("Dynamic", time_period=time, initial_time_increment=time / increments,
                                       incrementation_type="Direct", max_increments=10 * increments, **options)


def nodal(field, component, node_id, step_index=-1):
    current = pmx.results.current
    step_id = list(current.steps.get_ids())[step_index]
    increment_id = list(current.steps[step_id].increments.get_ids())[-1]
    return current.get_nodal_value(step_id, increment_id, field, component, int(node_id))


def displacement(v, node_id, step_index=-1):
    return v.back_vector([nodal("DISP", "U%d" % a, node_id, step_index) for a in (1, 2, 3)], "length")


def reaction(v, node_ids, step_index=-1):
    return v.back_vector([sum(nodal("FORC", "F%d" % a, b, step_index) for b in node_ids) for a in (1, 2, 3)], "force")


def history(set_name, field, component):
    """The last value of a history output and its unit."""
    entries = pmx.results.current.history_outputs[set_name].fields[field].components[component].entries
    data = entries[list(pmx.results.current.history_outputs[set_name].fields[field].components[component]
                        .get_entry_names())[0]].get_data()
    value = list(data.values)[-1]
    return float(value if isinstance(value, (int, float)) else list(value)[0]), str(data.unit)


# Cases: each builds a model, yields, and after the solution checks its results -----------------------------------

def pulled_bar(v):
    """A bar of 10 x 10 x 40 mm under 4000 N of traction, and in a step of its own under gravity along it."""
    mesh = add_block(v, (10, 10, 40), (2, 2, 4))
    if v.later:
        step = pmx.model.steps.add_static("Other")
        step.bcs.add_fixed("Fix", node_set("N_Blk_z0"))
        step.loads.add_pressure("Side", surface("S_Blk_x1"), 30.0)
    step = pmx.model.steps.add_static("Pull")
    step.bcs.add_fixed("Fix", node_set("N_Blk_z0"))
    step.loads.add_surface_traction("Traction", surface("S_Blk_z1"), **components("f", v.vector((0, 0, 4000), "force")))
    step = pmx.model.steps.add_static("Weight")
    step.bcs.add_fixed("Fix", node_set("N_Blk_z0"))
    step.loads.add_gravity("Gravity", whole_part("Blk"), **components("f", v.vector((0, 0, 1e7), "acceleration")))
    yield
    end = mesh.node(10, 10, 40)
    held = mesh.node_sets["N_Blk_z0"]
    for i, expected in enumerate((0, 0, 4000.0 * 40 / (E * 100))):
        v.check("elongation " + "xyz"[i], displacement(v, end, -2)[i], expected, 1e-4, 7.6e-3)
        v.check("reaction " + "xyz"[i], reaction(v, held, -2)[i], (0, 0, -4000)[i], 1e-4, 4000)
    v.check("elongation under gravity", displacement(v, end)[2], DENSITY * 1e7 * 40 ** 2 / (2 * E), 1e-4)


def heated_bar(v):
    """A bar whose one end is held at 600 C radiates from the other, with the constants the model properties offer."""
    from CaeGlobals import UnitSystem, UnitSystemType
    conductivity = 5.0
    mesh = add_block(v, (10, 10, 40), (1, 1, 4), conductivity=conductivity)
    constants = UnitSystem(getattr(UnitSystemType, v.unit_system))
    scope = constants.PutInForce()
    try:
        pmx.model.properties.replace(absolute_zero=float(constants.AbsoluteZero),
                                     stefan_boltzmann=float(constants.StefanBoltzmann))
    finally:
        scope.Dispose()
    step = pmx.model.steps.add_heat_transfer("Heat", steady_state=True)
    step.bcs.add_temperature("Hot", node_set("N_Blk_z0"), v.q(600.0, "temperature"))
    step.loads.add_radiation_heat_transfer("Radiation", surface("S_Blk_z1"), v.q(20.0, "temperature"), 0.8)
    yield
    low, high = 20.0, 600.0
    for _ in range(60):
        end = (low + high) / 2
        radiated = 0.8 * STEFAN_BOLTZMANN * ((end + 273.15) ** 4 - 293.15 ** 4)
        if conductivity * (600 - end) / 40 > radiated:
            low = end
        else:
            high = end
    v.check("temperature of the end", v.back(nodal("NDTEMP", "T", mesh.node(5, 5, 40)), "temperature"), end, 1e-3, 580)


def spinning_block(v):
    """A free block turning about the axis along x through its middle nodes: u = w x r t."""
    mesh = add_block(v, (20, 20, 20), (2, 2, 2))
    time, speed = 1e-5, 100.0
    pmx.model.initial_conditions.add_angular_velocity("Spin", nodes(mesh.points), v.point((0, 10, 10)),
                                                      v.direction((1, 0, 0)), speed)
    add_dynamic(v, time, 10, nlgeom=True)
    yield
    for node_id, p in mesh.points.items():
        expected = (0, -speed * (p[2] - 10) * time, speed * (p[1] - 10) * time)
        for i, component in enumerate(displacement(v, node_id)):
            v.check("motion %s of the node at %s" % ("xyz"[i], p), component, expected[i], 2e-3, 1e-2)


def spinning_rigid_body(v):
    """The same for a rigid body whose reference point is not on the axis."""
    mesh = add_block(v, (20, 20, 20), (2, 2, 2))
    time, speed = 1e-5, 100.0
    pmx.model.reference_points.add("RP", v.point(CENTRE))
    pmx.model.constraints.add_rigid_body("Body", "RP", nodes(mesh.points))
    pmx.model.initial_conditions.add_angular_velocity("Spin", region("ReferencePointName", "RP"), v.point((0, 0, 0)),
                                                      v.direction((0, 0, 1)), speed)
    add_dynamic(v, time, 10, nlgeom=True)
    yield
    for p in ((0, 0, 0), (20, 0, 0), (20, 20, 20)):
        expected = (-speed * p[1] * time, speed * p[0] * time, 0)
        for i, component in enumerate(displacement(v, mesh.node(*p))):
            v.check("motion %s of the node at %s" % ("xyz"[i], p), component, expected[i], 2e-3, 2e-2)


def pushed_after_rest(v):
    """A dynamic step with the default outputs after a static one: u = p A / m t^2 / 2."""
    mesh = add_block(v, (10, 10, 40), (2, 2, 4))
    pmx.model.steps.add_static("Rest").bcs.add_fixed("Fix", nodes(mesh.points))
    time = 1e-3
    step = add_dynamic(v, time, 100)
    step.loads.add_pressure("Push", surface("S_Blk_z0"), v.q(1.0, "stress"))
    yield
    v.check("motion", displacement(v, mesh.node(10, 10, 40))[2], 100 / (DENSITY * 4000) * time ** 2 / 2, 2e-3)


def pulled_ring(v):
    """An axisymmetric ring under a surface traction given as a force and as a force per area: an even elongation."""
    mesh = Mesh().add("Ring", (10, 0, 0), (20, 20), (4, 4), v.element or "CAX4").open(v)
    add_steel(v)
    pmx.model.sections.add_solid("Section", "Steel", whole_part("Ring"))
    pmx.model.surfaces.add_from_node_set("Top", "N_Ring_y1")
    pmx.model.distributions.add_from_equation("Even", "1")
    area = math.pi * (30 ** 2 - 10 ** 2)
    loads = (("force", {"f2": v.q(5000.0, "force")}, 5000.0),
             ("force per area", {"p2": v.q(2.0, "stress"), "distribution_name": "Even"}, 2 * area))
    for name, options, _ in loads:
        step = pmx.model.steps.add_static(name.replace(" ", "_"))
        step.bcs.add_fixed("Fix", node_set("N_Ring_y0"))
        step.loads.add_surface_traction("Traction", surface("Top"), **options)
    yield
    for i, (name, _, force) in enumerate(loads):
        v.check("reaction to the " + name, reaction(v, mesh.node_sets["N_Ring_y0"], i)[1], -force, 1e-3)
        for radius in (10, 20, 30):
            elongation = displacement(v, mesh.node(radius, 20, 0), i)[1]
            v.check("elongation by the %s at radius %d" % (name, radius), elongation, force / area * 20 / E, 1e-3)


def spinning_sector(v):
    """A sector of a spinning disc with cyclic symmetry about any axis moves out as the whole disc does."""
    mesh = Mesh().add("Sec", (20, 0, 0), (20, 30, 5), (8, 4, 1), "C3D8I", bend=True).open(v)
    add_steel(v)
    pmx.model.sections.add_solid("Section", "Steel", whole_part("Sec"))
    pmx.model.coordinate_systems.add("Axes", v.point((0, 0, 0)), v.point((1, 0, 0)), v.point((0, 1, 0)), "Cylindrical")
    pmx.model.constraints.add_cyclic_symmetry("Cyclic", surface("S_Sec_y0"), surface("S_Sec_y1"),
                                              axis_point=v.point((0, 0, 0)), axis_direction=v.direction((0, 0, 1)),
                                              number_of_sectors=12)
    step = pmx.model.steps.add_static("Spin")
    held = [a for a in mesh.node_sets["N_Sec_z0"] if 0 < round(mesh.polar[a][1], 6) < 30]
    step.bcs.add_displacement_rotation("Guide", nodes(held), u2=0, u3=0, coordinate_system_name="Axes")
    step.loads.add_centrifugal("Centrifugal", whole_part("Sec"), axis_point=v.point((0, 0, 0)),
                               axis_direction=v.direction((0, 0, 1)), rotational_speed=3000.0)
    yield
    # Without lateral contraction u at the outer radius b is density w^2 b (3 a^2 + b^2) / (4 E)
    expected = DENSITY * 3000.0 ** 2 * 40 * (3 * 20 ** 2 + 40 ** 2) / (4 * E)
    for node_id in mesh.node_sets["N_Sec_x1"]:
        p, u = mesh.points[node_id], displacement(v, node_id)
        v.check("radial motion", (u[0] * p[0] + u[1] * p[1]) / 40, expected, 1e-2)


def lifted_bar(v):
    """A bar on a compression only support with the default tensile force is lifted by a spring alone."""
    mesh = add_block(v, (10, 10, 40), (2, 2, 4))
    pmx.model.constraints.add_compression_only("Support", surface("S_Blk_z0"), non_linear=True)
    pmx.model.constraints.add_surface_spring("Spring", surface("S_Blk_z1"),
                                             **{"k%d" % a: v.q(500.0, "stiffness") for a in (1, 2, 3)})
    step = pmx.model.steps.add_static("Lift", incrementation_type="Automatic", time_period=1.0,
                                      initial_time_increment=0.5, min_time_increment=1e-5, max_time_increment=1.0)
    step.bcs.add_displacement_rotation("Guide", nodes(mesh.points), u1=0, u2=0)
    step.loads.add_pressure("Lift", surface("S_Blk_z1"), v.q(-1.0, "stress"))
    yield
    v.check("lift", displacement(v, mesh.node(0, 0, 0))[2], 100.0 / 500, 1e-3)


def joined_blocks(v):
    """Two touching blocks with a ball joint of springs whose centre is a node of both."""
    mesh = Mesh().add("Low", (0, 0, 0), (20, 20, 20), (2, 2, 2)).add("Upp", (0, 0, 20), (20, 20, 20), (2, 2, 2)).open(v)
    add_steel(v)
    for name in ("Low", "Upp"):
        pmx.model.sections.add_solid("Section_" + name, "Steel", whole_part(name))
    pmx.model.constraints.add_joint("Joint", surface("S_Low_z1"), surface("S_Upp_z0"), joint_type="Ball",
                                    center=v.point((10, 10, 20)), formulation="Springs")
    pmx.model.constraints.add_point_spring("Spring", node_set("N_Upp_z1"),
                                           **{"k%d" % a: v.q(300.0, "stiffness") for a in (1, 2, 3)})
    step = pmx.model.steps.add_static("Press")
    step.bcs.add_fixed("Fix", node_set("N_Low_z0"))
    step.loads.add_pressure("Press", surface("S_Upp_z1"), v.q(2.0, "stress"))
    yield
    carried = reaction(v, mesh.node_sets["N_Low_z0"])[2]
    springs = sum(-300.0 * displacement(v, a)[2] for a in mesh.node_sets["N_Upp_z1"])
    v.check("force of the support and the springs", carried + springs, 800, 1e-4)
    v.check("the joint carries the load", carried > 400, 1, 0)
    centres = [a for a in mesh.node_sets["N_Low_z1"] + mesh.node_sets["N_Upp_z0"] if mesh.points[a] == [10, 10, 20]]
    low, upper = [displacement(v, a) for a in centres]
    v.check("the centres stay together", math.dist(low, upper), 0, 1, 1e-3)


def pulled_plate(v):
    """The section print of a plate of 10 x 2.5 mm under 100 MPa, for the element types CalculiX prints differently."""
    Mesh().add("Plt", (0, 0, 0), (40, 10), (4, 2), v.element or "CPS4").open(v)
    add_steel(v)
    pmx.model.sections.add_solid("Section", "Steel", whole_part("Plt"), thickness=v.q(2.5, "length"))
    pmx.model.surfaces.add_from_node_set("End", "N_Plt_x1")
    step = pmx.model.steps.add_static("Pull")
    step.bcs.add_fixed("Fix", node_set("N_Plt_x0"))
    step.loads.add_pressure("Pull", surface("End"), v.q(-100.0, "stress"))
    step.history_outputs.add_section("Section", surface("End"), ["SOF", "SOM", "SOAREA"])
    yield
    for field, component, kind, expected in (("SURFACE_AREA", "A", "area", 25),
                                             ("TOTAL_SURFACE_FORCE", "FX", "force", 2500),
                                             ("SURFACE_LOADS", "NORMAL_FORCE", "force", 2500),
                                             ("CENTER_OF_GRAVITY_CG", "Y", "length", 5)):
        v.check(field + " " + component, v.back(history("END", field, component)[0], kind), expected, 1e-4)
    moment = v.back(history("END", "MOMENT_ABOUT_ORIGIN", "MZ")[0], "energy")
    v.check("moment about the origin", moment, -12500, 1e-4)
    normal, unit = history("END", "MEAN_SURFACE_NORMAL", "NX")
    v.check("mean normal", normal, 1, 1e-4)
    v.check("the mean normal has no unit", unit in ("", "/"), 1, 0)


def pressed_blocks(v):
    """The printed force and energy of two blocks pressed with 10 MPa on 400 mm2: p^2 A / (2 k)."""
    mesh = Mesh().add("Low", (0, 0, 0), (20, 20, 10), (2, 2, 2)).add("Upp", (0, 0, 10), (20, 20, 10), (2, 2, 2)).open(v)
    add_steel(v)
    for name in ("Low", "Upp"):
        pmx.model.sections.add_solid("Section_" + name, "Steel", whole_part(name))
    behavior = pmx.create.surface_behavior("Linear", k=v.q(1e5, "stiffness_per_area"), s_inf=v.q(1e-6, "stress"))
    pmx.model.surface_interactions.add("Interaction", [behavior])
    pmx.model.contact_pairs.add("Contact", "Interaction", surface("S_Low_z1"), surface("S_Upp_z0"),
                                method="SurfaceToSurface")
    step = pmx.model.steps.add_static("Press")
    step.bcs.add_fixed("Fix", node_set("N_Low_z0"))
    step.bcs.add_displacement_rotation("Guide", nodes(mesh.node_sets["N_Upp_z0"] + mesh.node_sets["N_Upp_z1"]),
                                       u1=0, u2=0)
    step.loads.add_pressure("Press", surface("S_Upp_z1"), v.q(10.0, "stress"))
    step.history_outputs.add_contact("Contact", "Contact", ["CNUM", "CELS"], totals_type="Only")
    yield
    v.check("force", reaction(v, mesh.node_sets["N_Low_z0"])[2], 4000, 1e-4)
    energy = history("ALL_CONTACT_ELEMENTS", "TOTAL_CONTACT_SPRING_ENERGY", "ENERGY")[0]
    v.check("contact energy", v.back(energy, "energy"), 10.0 ** 2 * 400 / (2 * 1e5), 1e-3)


# The first variant is always the base; the others are chosen where a mistake shows
CASES = {"pulled_bar": ("MM_TON_S_C", "M_KG_S_C", "M_TON_S_C", "IN_LB_S_F", "place", "later", "C3D8R", "C3D8I"),
         "heated_bar": ("MM_TON_S_C", "M_TON_S_C", "IN_LB_S_F"),
         "spinning_block": ("MM_TON_S_C", "M_KG_S_C", "place"),
         "spinning_rigid_body": ("MM_TON_S_C", "IN_LB_S_F", "place"),
         "pushed_after_rest": ("MM_TON_S_C", "place"),
         "pulled_ring": ("MM_TON_S_C", "M_KG_S_C", "CAX4R"),
         "spinning_sector": ("MM_TON_S_C", "place"),
         "lifted_bar": ("MM_TON_S_C", "M_TON_S_C"),
         "joined_blocks": ("MM_TON_S_C", "place"),
         "pulled_plate": ("MM_TON_S_C", "IN_LB_S_F", "CPS4R"),
         "pressed_blocks": ("MM_TON_S_C", "M_KG_S_C")}
SPACES = {"pulled_ring": "Axisymmetric", "pulled_plate": "PlaneStress"}


# Sessions --------------------------------------------------------------------------------------------------------

def solve(case, variant_name):
    """What a session this script started does: build, solve and read a case, and write its checks."""
    variant = Variant(variant_name)
    pmx.model.properties.model_space = SPACES.get(case, "ThreeD")
    pmx.model.properties.unit_system = variant.unit_system
    steps = globals()[case](variant)
    next(steps)
    job = pmx.jobs.add("job", work_directory=pmx.work_directory, number_of_cpus=1)
    status = str(job.run(timeout=CHILD_TIMEOUT - 30))
    check(status == "OK", "the solver ended with %s: %s" % (status, job.get_output()[-500:]))
    pmx.jobs.open_results("job")
    for _ in steps:
        pass
    with open(os.path.join(pmx.work_directory, "checks.json"), "w") as writer:
        json.dump(variant.checks, writer)


def run_session(directory, *options):
    import System
    executable = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName
    launcher = os.path.join(os.path.dirname(executable), "PrePoMax.com")
    check(os.path.isfile(launcher), launcher + " does not exist")
    command = [launcher] + list(options) + ["-g", "No", "-x", "Yes", "--noSettingsSave", "-w", directory,
                                            "--timeout", str(CHILD_TIMEOUT)]
    completed = subprocess.run(command, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               timeout=CHILD_TIMEOUT + 30, creationflags=NO_WINDOW)
    output = completed.stdout.decode("utf-8", "replace")
    check(completed.returncode == 0, "exit code %d: %s" % (completed.returncode, output[-2000:]))


def run_case(root, case, variant_name):
    """The failures of a case in a variant."""
    directory = os.path.join(root, case + "_" + variant_name)
    os.makedirs(directory)
    try:
        run_session(directory, "--script", SCRIPT, "--scriptArgs", "solve %s %s" % (case, variant_name))
        with open(os.path.join(directory, "checks.json")) as reader:
            checks = json.load(reader)
        return failures(checks) if checks else ["nothing was checked"]
    except Exception as error:
        return [str(error)]


# The test --------------------------------------------------------------------------------------------------------

def test_the_check():
    """A value off by one percent, a wrong unit and a vector that is not turned back must be reported."""
    for name in ("M_KG_S_C", "M_TON_S_C", "IN_LB_S_F", "place"):
        v = Variant(name)
        force = v.vector((10.0, -20.0, 30.0), "force")
        for i, component in enumerate(v.back_vector(force, "force")):
            v.check("force", component, (10.0, -20.0, 30.0)[i], 1e-9)
        check(failures(v.checks) == [], "a vector must come back from the variant " + name)
        v.check("force", v.back_vector(force, "force")[0] * 1.01, 10.0, 1e-3)
        v.check("force", force[0], 10.0, 1e-3)
        check(len(failures(v.checks)) == (1 if name == "M_KG_S_C" else 2),
              "a wrong value must fail in the variant " + name)
    v = Variant("MM_TON_S_C")
    v.check("nothing", float("nan"), 0.0, 1.0, 1.0)
    check(len(failures(v.checks)) == 1, "a value that is not a number must fail")


def main():
    test_the_check()
    root = tempfile.mkdtemp(prefix="PyTest_Same_Answer_")
    try:
        work = [(case, variant) for case, variants in CASES.items() for variant in variants]
        with concurrent.futures.ThreadPoolExecutor(SESSIONS_AT_ONCE) as pool:
            results = list(pool.map(lambda item: run_case(root, *item), work))
        problems = ["%s, %s: %s" % (case, variant, "; ".join(result[:3]))
                    for (case, variant), result in zip(work, results) if result]
        check(not problems, "%d of %d models give a wrong answer:\n%s"
              % (len(problems), len(work), "\n".join(problems)))
        print("TEST PASSED")
    finally:
        shutil.rmtree(root, ignore_errors=True)


if len(sys.argv) > 1:
    solve(sys.argv[2], sys.argv[3])
else:
    main()
