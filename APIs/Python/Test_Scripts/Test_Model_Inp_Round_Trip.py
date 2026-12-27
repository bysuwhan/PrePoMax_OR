#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a CalculiX deck survives a round trip: a deck PrePoMax writes is imported and written again, and the
#second deck must hold the same mesh, sets, keywords, options and data in every step. What the import does not take
#over must be named in one of its messages. No solver is needed.
#
#The decks are compared by meaning, not by text: independent of case, spaces, number format, the names of the items
#and the way conditions are grouped or carried over from step to step. The comparison is checked first, on a deck
#with a loss made by hand.
#
#A script cannot replace the model it runs on, so this script starts itself in a session of its own to build each
#model ("build <model>") and to import each deck ("import <model>").
#
#  PrePoMax.com --script Test_Model_Inp_Round_Trip.py -g No -x Yes -w <work directory>
#
#Expected process exit code 0.

import concurrent.futures
import os
import re
import shutil
import subprocess
import sys
import tempfile
from collections import Counter

# A console program started from a process without a visible console opens a window of its own
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)

SCRIPT = os.path.abspath(sys.argv[0])
CHILD_TIMEOUT = 120
SESSIONS_AT_ONCE = 3


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


# The comparison of two decks -------------------------------------------------------------------------------------

# Definitions that other keywords refer to by name, and the option that gives the name
NAME_OPTIONS = {"MATERIAL": "NAME", "AMPLITUDE": "NAME", "ORIENTATION": "NAME", "SURFACE INTERACTION": "NAME",
                "TIE": "NAME", "COUPLING": "CONSTRAINT NAME", "SECTION PRINT": "NAME"}
# Options that refer to a definition
REFERENCES = {"MATERIAL": "MATERIAL", "AMPLITUDE": "AMPLITUDE", "FILM AMPLITUDE": "AMPLITUDE",
              "RADIATION AMPLITUDE": "AMPLITUDE", "ORIENTATION": "ORIENTATION", "INTERACTION": "SURFACE INTERACTION"}
# Keywords that belong to the definition above them
CHILDREN = {"MATERIAL": ("ELASTIC", "DENSITY", "PLASTIC", "HYPERELASTIC", "EXPANSION", "CONDUCTIVITY",
                         "SPECIFIC HEAT", "SLIP WEAR"),
            "SURFACE INTERACTION": ("SURFACE BEHAVIOR", "FRICTION", "GAP CONDUCTANCE"),
            "COUPLING": ("KINEMATIC", "DISTRIBUTING")}
# Conditions on nodes or elements, which stay active in the next steps until Op=New or a new value, as Nlgeom does
NODE_CONDITIONS = ("BOUNDARY", "CLOAD", "CFLUX", "TEMPERATURE")
ELEMENT_CONDITIONS = ("DLOAD", "DFLUX", "FILM", "RADIATE")
# The solver ends Nlgeom with these procedures
LINEAR_PROCEDURES = ("FREQUENCY", "COMPLEX FREQUENCY", "BUCKLE", "MODAL DYNAMIC", "STEADY STATE DYNAMICS")
OUTPUTS = ("NODE FILE", "EL FILE", "CONTACT FILE", "NODE PRINT", "EL PRINT", "CONTACT PRINT", "SECTION PRINT")


def normalize(text):
    """A number with seven digits, any other text in upper case with single spaces."""
    text = re.sub(r"\s+", " ", text.strip().strip('"')).upper()
    try:
        return "%.7g" % (float(text) + 0.0)
    except ValueError:
        return text


class Block(object):
    """A keyword with its options and data lines."""

    def __init__(self, line):
        parts = line.split(",")
        self.keyword = normalize(parts[0].strip()[1:])
        self.options = {}
        for part in parts[1:]:
            if part.strip():
                name, _, value = part.partition("=")
                self.options[normalize(name)] = normalize(value)
        # The default, which needs no option
        if self.keyword == "ELASTIC" and self.options.get("TYPE", "").startswith("ISO"):
            del self.options["TYPE"]
        self.rows = []
        self.children = []


def read_blocks(text):
    blocks = []
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith("**"):
            continue
        if line.startswith("*"):
            blocks.append(Block(line))
            continue
        row = [normalize(value) for value in line.split(",")]
        previous = blocks[-1].rows[-1] if blocks[-1].rows else None
        # The nodes of an element continue on the next line after a comma
        if blocks[-1].keyword == "ELEMENT" and previous is not None and previous[-1] == "":
            previous[-1:] = row
        else:
            blocks[-1].rows.append(row)
    for block in blocks:
        for row in block.rows:
            while len(row) > 1 and row[-1] == "":
                row.pop()
    return blocks


class Deck(object):
    """The content of a deck: the model and the steps as counters of items, where every reference to a set, a surface
    or a definition is replaced by what it refers to.

    An item is (keyword, options, data). Nodes and elements are known by their number as long as the other deck has
    the same node or element under it, else by their coordinates or nodes.
    """

    def __init__(self, text, other=None):
        self.blocks = read_blocks(text)
        self.nodes, self.elements = {}, {}
        for block in self.blocks:
            if block.keyword == "NODE":
                self.nodes.update((row[0], tuple((row[1:] + ["0", "0"])[:3])) for row in block.rows)
            elif block.keyword == "ELEMENT":
                self.elements.update((row[0], (block.options["TYPE"],) + tuple(row[1:])) for row in block.rows)
        self.other = other
        self.model_blocks = []
        self.sets = {"NSET": {}, "ELSET": {}, "SURFACE": {}}
        self.definitions = {}
        self.model, self.steps = Counter(), []
        self.read()

    def node(self, number):
        if self.other is None or self.other.nodes.get(number) == self.nodes.get(number):
            return number
        return "at %s" % (self.nodes.get(number, "undefined " + number),)

    def element(self, number):
        if self.other is None or self.other.elements.get(number) == self.elements.get(number):
            return number
        element = self.elements.get(number)
        return "%s" % ((element[0],) + tuple(self.node(n) for n in element[1:]),) if element else "undefined " + number

    def targets(self, kind, name):
        """The nodes or elements of a set or of a single number."""
        if name in self.sets[kind]:
            return self.sets[kind][name]
        if name.isdigit():
            return {self.node(name) if kind == "NSET" else self.element(name)}
        return {"undefined " + name}

    def surface(self, name):
        return "faces " + ", ".join(sorted(self.sets["SURFACE"].get(name, {"undefined " + name})))

    def option(self, name, value):
        if name in ("NSET", "ELSET"):
            return ", ".join(sorted(self.targets(name, value)))
        if name in ("SURFACE", "MASTER", "SLAVE") and value:
            return self.surface(value)
        if name in ("REF NODE", "ROT NODE", "NODE") and value:
            return self.node(value)
        if name in REFERENCES:
            return str(self.definitions.get((REFERENCES[name], value), "undefined " + value))
        return value

    def options(self, block, *left_out):
        return tuple(sorted((name, self.option(name, value)) for name, value in block.options.items()
                            if name not in left_out and name != NAME_OPTIONS.get(block.keyword)))

    def rows(self, block):
        if block.keyword in ("TIE", "CONTACT PAIR"):
            return tuple(tuple(self.surface(name) for name in row) for row in block.rows)
        if block.keyword == "EQUATION":
            terms = [value for row in block.rows[1:] for value in row]
            return tuple((self.node(terms[i]),) + tuple(terms[i + 1:i + 3]) for i in range(0, len(terms), 3))
        if block.keyword == "AMPLITUDE":
            return tuple(value for row in block.rows for value in row)
        if block.keyword in OUTPUTS:
            return tuple(sorted(value for row in block.rows for value in row))
        if "COMPOSITE" in block.options:
            return tuple(tuple(str(self.definitions.get(("MATERIAL", value)) or
                                   self.definitions.get(("ORIENTATION", value)) or value) for value in row)
                         for row in block.rows)
        return tuple(tuple(row) for row in block.rows)

    def item(self, block):
        children = tuple(sorted(self.item(child) for child in block.children))
        return (block.keyword, self.options(block), self.rows(block) + children)

    def read_set(self, block):
        kind = block.keyword
        members = self.sets[kind].setdefault(block.options.get("NAME" if kind == "SURFACE" else kind), set())
        for row in block.rows:
            if kind == "SURFACE":
                of_nodes = block.options.get("TYPE") == "NODE"
                members.update(" ".join([target] + row[1:])
                               for target in self.targets("NSET" if of_nodes else "ELSET", row[0]))
            elif "GENERATE" in block.options:
                numbers = range(int(row[0]), int(row[1]) + 1, int(row[2]) if len(row) > 2 else 1)
                members.update(target for number in numbers for target in self.targets(kind, str(number)))
            else:
                members.update(target for value in row if value for target in self.targets(kind, value))

    def read(self):
        conditions, step, parent, nlgeom = {}, None, None, None
        for block in self.blocks:
            kind = block.keyword
            if kind in ("HEADING", "END STEP"):
                continue
            if kind in ("NODE", "ELEMENT"):
                name = "NSET" if kind == "NODE" else "ELSET"
                if name in block.options:
                    members = self.sets[name].setdefault(block.options[name], set())
                    members.update(target for row in block.rows for target in self.targets(name, row[0]))
            elif kind in self.sets:
                self.read_set(block)
            elif parent is not None and kind in CHILDREN.get(parent.keyword, ()):
                parent.children.append(block)
                self.definitions[(parent.keyword, parent.options[NAME_OPTIONS[parent.keyword]])] = self.item(parent)
            elif kind in NODE_CONDITIONS + ELEMENT_CONDITIONS:
                self.read_condition(block, conditions, len(self.steps))
                if step is None:
                    continue
            else:
                if kind == "STEP":
                    # What the step before ended with stays active in this one
                    self.close_step(conditions)
                    nlgeom = block.options.pop("NLGEOM", nlgeom)
                    if nlgeom in ("", "YES"):
                        block.options["NLGEOM"] = ""
                    step = []
                    self.steps.append(step)
                elif kind in LINEAR_PROCEDURES:
                    nlgeom = None
                if kind in NAME_OPTIONS and NAME_OPTIONS[kind] in block.options:
                    self.definitions[(kind, block.options[NAME_OPTIONS[kind]])] = self.item(block)
                if step is None:
                    parent = block if kind in CHILDREN else None
                    self.model_blocks.append(block)
                else:
                    step.append(self.item(block))
        self.close_step(conditions)
        self.steps = [Counter(step) for step in self.steps]
        self.model.update(item for block in self.model_blocks for item in self.model_items(block))
        self.model.update(("NODE", (), (self.node(number),) + node) for number, node in self.nodes.items())
        self.model.update(("ELEMENT", (), (self.element(number),) + element[:1])
                          for number, element in self.elements.items())
        self.model.update({(kind, (), tuple(sorted(members))): 1
                           for kind, sets in self.sets.items() for members in sets.values() if members})

    def model_items(self, block):
        if block.keyword != "INITIAL CONDITIONS":
            return [self.item(block)]
        kind = "ELSET" if block.options.get("TYPE") == "STRESS" else "NSET"
        return [(block.keyword, self.options(block), (target,) + tuple(row[1:]))
                for row in block.rows for target in self.targets(kind, row[0])]

    def read_condition(self, block, conditions, step):
        """Adds the rows to the active conditions, one for each node or element and degree of freedom or face."""
        kind = block.keyword
        active = conditions.setdefault(kind, {})
        if block.options.get("OP") == "NEW":
            active.clear()
        options = self.options(block, "OP")
        for row in block.rows:
            if kind == "BOUNDARY":
                last = row[2] if len(row) > 2 and row[2] else row[1]
                parts = [(str(dof), tuple(row[3:]) or ("0",)) for dof in range(int(row[1]), int(last) + 1)]
            elif kind == "TEMPERATURE":
                parts = [("", tuple(row[1:]))]
            else:
                parts = [(row[1], tuple(row[2:]))]
            for target in self.targets("NSET" if kind in NODE_CONDITIONS else "ELSET", row[0]):
                for label, values in parts:
                    since, items = active.get((target, label), (step, []))
                    if since != step or kind == "BOUNDARY":
                        items = []
                    active[(target, label)] = (step, items + [(kind, options, (target, label) + values)])

    def close_step(self, conditions):
        if self.steps:
            self.steps[-1].extend(item for active in conditions.values()
                                  for _, items in active.values() for item in items)


def describe(item):
    keyword, options, data = item
    text = "*" + ", ".join([keyword] + [name + ("=" + value if value else "") for name, value in options])
    text += " | " + ", ".join(str(value) for value in data)
    return text if len(text) < 300 else text[:300] + " ..."


def is_named(item, others, messages):
    """True when a message names a lost item: its keyword, and the options too when they are all that is missing."""
    options = set(item[1])
    missing = [options - set(other[1]) for other in others if other[0] == item[0] and other[2] == item[2]]
    names = [name for name, _ in min(missing, key=len, default=())]
    for message in [normalize(message) for message in messages]:
        # A message about an option does not excuse a loss of data
        if not names and re.search(r"\bOPTION\b", message):
            continue
        if all(re.search(r"(?<![A-Z])%s(?![A-Z])" % re.escape(name), message) for name in ["*" + item[0]] + names):
            return True
    return False


def describe_all(items):
    """One line for each item, where a condition that many nodes or elements share is one item."""
    regions = {}
    for keyword, options, data in items:
        is_condition = keyword in NODE_CONDITIONS + ELEMENT_CONDITIONS
        key = (keyword, options, data[1:] if is_condition else data)
        regions.setdefault(key, []).extend(data[:1] if is_condition else [])
    return [describe(item) + (" on " + ", ".join(sorted(region)[:5]) + (", ..." if len(region) > 5 else "")
                              if region else "") for item, region in regions.items()]


def compare(first_text, second_text, messages=(), added_keywords=None):
    """What the second deck lost or changed without a message, and what it has in addition.

    With added_keywords None everything the second deck adds counts, except sets and surfaces the application made for
    its items, else only the keywords named there.
    """
    first = Deck(first_text, Deck(second_text))
    second = Deck(second_text, Deck(first_text))
    problems = []
    if len(first.steps) != len(second.steps):
        problems.append("%d steps instead of %d" % (len(second.steps), len(first.steps)))
    pairs = [("model", first.model, second.model)]
    pairs += [("step %d" % (i + 1), a, b) for i, (a, b) in enumerate(zip(first.steps, second.steps))]
    for where, a, b in pairs:
        lost, added = list((a - b).elements()), list((b - a).elements())
        named = [item for item in lost if is_named(item, added, messages)]
        # What is left of an item whose loss is named is no addition
        rest = {(item[0], item[2]) for item in named}
        added = [item for item in added if item[0] not in ("NSET", "ELSET", "SURFACE") and
                 (item[0], item[2]) not in rest and (added_keywords is None or item[0] in added_keywords)]
        problems += [where + " lost  " + text for text in describe_all(item for item in lost if item not in named)]
        problems += [where + " added " + text for text in describe_all(added)]
    return problems


# The models ------------------------------------------------------------------------------------------------------

HEXA_FACES = {"z0": ("S1", (0, 1, 2, 3)), "z1": ("S2", (4, 5, 6, 7)), "y0": ("S3", (0, 1, 5, 4)),
              "x1": ("S4", (1, 2, 6, 5)), "y1": ("S5", (2, 3, 7, 6)), "x0": ("S6", (3, 0, 4, 7))}
QUAD_EDGES = {"y0": (0, 1, 4), "x1": (1, 2, 5), "y1": (2, 3, 6), "x0": (3, 0, 7)}


class Mesh(object):
    """Blocks of hexahedrons and plates of quadrilaterals as the text of an .inp file.

    The part <name> has the node set N_<name>_<side> and, when it is a block, the surface S_<name>_<side> on each
    side; a shell has the surfaces S_<name>_neg and S_<name>_pos and one on each edge.
    """

    def __init__(self):
        self.lines, self.sets = ["*Heading", "Round trip"], []
        self.node_count = self.element_count = 0

    def add(self, name, origin, size, divisions, element_type="C3D8"):
        solid, quadratic = element_type.startswith("C3D"), element_type == "S8R"
        first_element = self.element_count + 1
        # A quadratic plate has its nodes on a grid twice as fine, without the middles of the elements
        step = 2 if quadratic else 1
        nx, ny = divisions[0] * step, divisions[1] * step
        nz = divisions[2] if solid else 0
        numbers = {}
        self.lines.append("*Node")
        for k in range(nz + 1):
            for j in range(ny + 1):
                for i in range(nx + 1):
                    if quadratic and i % 2 and j % 2:
                        continue
                    self.node_count += 1
                    numbers[i, j, k] = self.node_count
                    height = origin[2] + (size[2] * k / nz if solid else 0)
                    self.lines.append("%d, %.10g, %.10g, %.10g" % (self.node_count, origin[0] + size[0] * i / nx,
                                                                   origin[1] + size[1] * j / ny, height))
        corners = [(0, 0), (step, 0), (step, step), (0, step)]
        middles = [(1, 0), (2, 1), (1, 2), (0, 1)] if quadratic else []
        self.lines.append("*Element, Type=%s, Elset=%s" % (element_type, name))
        sides = {}
        for k in range(max(nz, 1)):
            for j in range(0, ny, step):
                for i in range(0, nx, step):
                    self.element_count += 1
                    nodes = [numbers[i + a, j + b, k] for a, b in corners + middles]
                    if solid:
                        nodes += [numbers[i + a, j + b, k + 1] for a, b in corners]
                    self.lines.append(", ".join(str(n) for n in [self.element_count] + nodes))
                    on_side = {"x0": i == 0, "x1": i + step == nx, "y0": j == 0, "y1": j + step == ny,
                               "z0": solid and k == 0, "z1": solid and k + 1 == nz}
                    for side in [side for side, is_on in on_side.items() if is_on]:
                        places = HEXA_FACES[side][1] if solid else QUAD_EDGES[side][:3 if quadratic else 2]
                        side_nodes, side_elements = sides.setdefault(side, (set(), []))
                        side_nodes.update(nodes[place] for place in places)
                        side_elements.append(self.element_count)
        surfaces = {side: (HEXA_FACES[side][0], ids) for side, (_, ids) in sides.items()} if solid else {}
        if element_type.startswith("S"):
            everything = list(range(first_element, self.element_count + 1))
            surfaces = {"neg": ("S1", everything), "pos": ("S2", everything), "x1": ("S4", sides["x1"][1])}
        for side, (side_nodes, _) in sides.items():
            self.add_set("Nset", "N_%s_%s" % (name, side), sorted(side_nodes))
        for side, (face, ids) in surfaces.items():
            self.add_set("Elset", "E_%s_%s" % (name, side), ids)
            self.sets += ["*Surface, Name=S_%s_%s, Type=Element" % (name, side), "E_%s_%s, %s" % (name, side, face)]

    def add_set(self, keyword, name, ids):
        self.sets.append("*%s, %s=%s" % (keyword, keyword, name))
        self.sets += [", ".join(str(i) for i in ids[first:first + 12]) for first in range(0, len(ids), 12)]

    def text(self):
        return "\n".join(self.lines + self.sets) + "\n"

    def import_mesh(self):
        path = os.path.join(pmx.work_directory, "mesh.inp")
        with open(path, "w") as writer:
            writer.write(self.text())
        pmx.import_file(path)


def nodes_of(name):
    return pmx.create.region("NodeSetName", name)


def nodes_by_ids(first, last):
    return pmx.create.selection_by_ids("femodel", "nodes", "nodes", list(range(first, last + 1)))


def surface_of(name):
    return pmx.create.region("SurfaceName", name)


def point_of(name):
    return pmx.create.region("ReferencePointName", name)


def part_of(name):
    in_sets = name in list(pmx.model.element_sets.get_names())
    return pmx.create.region("ElementSetName" if in_sets else "PartName", name)


def add_steel(*properties):
    pmx.model.materials.add("Steel", [pmx.create.elastic(210000, 0.3), pmx.create.density(7.85e-9)] + list(properties))


def add_thermal_steel():
    add_steel(pmx.create.thermal_expansion(1.2e-5, 20), pmx.create.thermal_conductivity(50),
              pmx.create.specific_heat(4.6e8))


def automatic(**options):
    return dict(dict(incrementation_type="Automatic", time_period=1.0, initial_time_increment=0.25,
                     min_time_increment=1e-5, max_time_increment=0.5, max_increments=50), **options)


def build_statics():
    """Static and buckling steps, boundary conditions and loads that come, change and go, prints."""
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [10, 10, 40], [2, 2, 4])
    mesh.import_mesh()
    c, model = pmx.create, pmx.model
    add_steel(c.plastic([[200, 0, 0], [250, 0.05, 0], [280, 0.2, 0]], "Kinematic"))
    model.sections.add_solid("Section", "Steel", part_of("Blk"))
    model.amplitudes.add("In_Step", [[0, 0], [0.25, 0.2], [0.5, 1], [0.75, 0.3], [0.9, 0.9], [1, 0.5]])
    model.amplitudes.add("In_Total", [[0, 1], [1, 0.4], [2, 2]], time_span="TotalTime")
    step = model.steps.add_static("Step-1", nlgeom=True, **automatic())
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.bcs.add_displacement_rotation("Pull", nodes_of("N_Blk_z1"), u3=0.02, amplitude_name="In_Step")
    step.bcs.add_displacement_rotation("Side", nodes_by_ids(14, 15), u1=0.001, u2=0)
    step.loads.add_pressure("P", surface_of("S_Blk_x1"), 3, amplitude_name="In_Step")
    step.loads.add_concentrated_force("F", nodes_of("N_Blk_z1"), f1=0.4, amplitude_name="In_Total")
    step.set_controls([c.time_incrementation_control(i0=5, ir=9, ic=20, df=0.3, dd=1.4),
                       c.field_control(rna=0.002, cna=0.02, ea=1e-6)])
    step.history_outputs.add_nodal("HN", nodes_of("N_Blk_z0"), ["RF", "U"], totals_type="Yes")
    step.history_outputs.add_element("HE", part_of("E_Blk_z0"), ["S", "E", "EVOL"], totals_type="Only")
    step.history_outputs.add_section("HS", surface_of("S_Blk_z0"), ["SOF", "SOM"])
    # Pull is gone, Side has another value, and the increments are direct
    step = model.steps.add_static("Step-2", nlgeom=True, incrementation_type="Direct", time_period=1.0,
                                  initial_time_increment=0.2, max_increments=20, output_frequency=2)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.bcs.add_displacement_rotation("Side", nodes_by_ids(14, 15), u1=0.003, u2=0)
    step.loads.add_gravity("G", part_of("Blk"), f1=9810, f3=-9810, amplitude_name="In_Step")
    step.loads.add_centrifugal("C", part_of("Blk"), axis_point=[1, 2, 3], axis_direction=[0, 0, 1],
                               rotational_speed=1000)
    step.loads.add_body_force("B", part_of("Blk"), f1=0.1, f2=0.2, f3=0.3)
    step.loads.add_surface_traction("T", surface_of("S_Blk_z1"), f1=100, f3=-50)
    # A linear step after the nonlinear ones
    step = model.steps.add_static("Linear", **automatic())
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.loads.add_pressure("P", surface_of("S_Blk_x1"), 2)
    step = model.steps.add_buckle("Step-3", number_of_buckling_factors=3, accuracy=0.005)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.loads.add_pressure("P", surface_of("S_Blk_z1"), 1)


def build_dynamics():
    """Frequencies, modal, steady state and implicit dynamics with their damping, springs and point masses."""
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [2, 4, 40], [2, 2, 4])
    mesh.import_mesh()
    c, model = pmx.create, pmx.model
    add_steel()
    model.sections.add_solid("Section", "Steel", part_of("Blk"))
    model.sections.add_point_mass("Mass", nodes_by_ids(28, 30), 1e-5)
    model.constraints.add_point_spring("Springs", nodes_by_ids(19, 21), k1=1000, k2=2000, k3=3000)
    model.amplitudes.add("Ramp", [[0, 0], [1e-4, 1], [1, 1]])
    model.initial_conditions.add_translational_velocity("Velocity", nodes_of("N_Blk_z1"), 0, 500, 100)
    step = model.steps.add_static("Preload", nlgeom=True)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.loads.add_pressure("P", surface_of("S_Blk_z1"), -20)
    step = model.steps.add_frequency("Frequency", number_of_frequencies=6, lower_frequency=10, upper_frequency=1e6,
                                     storage=True, perturbation=True)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    damping = c.modal_damping("Direct", damping_ratios=[c.damping_ratio(0.02, 1, 3), c.damping_ratio(0.05, 4, 6)])
    step = model.steps.add_modal_dynamics("Modal", initial_time_increment=1e-4, time_period=1e-3,
                                          max_increments=100, modal_damping=damping)
    step.loads.add_concentrated_force("F", nodes_of("N_Blk_z1"), f1=0.1, amplitude_name="Ramp")
    damping = c.modal_damping("Rayleigh", alpha=10.0, beta=1e-6)
    step = model.steps.add_steady_state_dynamics("Harmonic", harmonic=True, lower_frequency=100, upper_frequency=3000,
                                                 number_of_data_points=4, bias=2, modal_damping=damping)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.loads.add_concentrated_force("F", nodes_of("N_Blk_z1"), f1=0.5, phase_deg=30)
    step.loads.add_pressure("P", surface_of("S_Blk_y0"), 0.1, phase_deg=60)
    step.loads.add_gravity("G", part_of("Blk"), f1=9810, phase_deg=90)
    step.loads.add_centrifugal("C", part_of("Blk"), axis_point=[1, 2, 3], axis_direction=[0, 0, 1], rotational_speed=100,
                               phase_deg=200)
    step = model.steps.add_dynamic("Dynamic", alpha=-0.1, nlgeom=True, relative_to_absolute=True,
                                   damping=c.damping("Rayleigh", alpha=20.0, beta=1e-7),
                                   **automatic(time_period=2e-4, initial_time_increment=2e-5, min_time_increment=1e-9,
                                               max_time_increment=5e-5))
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))


def build_assembly():
    """A tie, a contact pair, a rigid body and couplings, loads on their reference points, contact outputs."""
    mesh = Mesh()
    mesh.add("Low", [0, 0, 0], [20, 20, 10], [2, 2, 2])
    mesh.add("Mid", [0, 0, 10], [20, 20, 10], [3, 3, 2])
    mesh.add("Top", [0, 0, 20.05], [20, 20, 10], [2, 2, 2])
    mesh.import_mesh()
    c, model = pmx.create, pmx.model
    add_steel()
    for part in ("Low", "Mid", "Top"):
        model.sections.add_solid("Section_" + part, "Steel", part_of(part))
    model.constraints.add_tie("Tie", surface_of("S_Top_z0"), surface_of("S_Mid_z1"), position_tolerance=0.1,
                              adjust=False)
    model.surface_interactions.add("Touch", [c.surface_behavior("Linear", k=1e6, s_inf=1, c0=0.001),
                                             c.friction(0.2, stick_slope=10000)])
    model.contact_pairs.add("Pair", "Touch", surface_of("S_Low_z1"), surface_of("S_Mid_z0"), method="NodeToSurface",
                            small_sliding=True, adjust=True, adjustment_size=0.01)
    model.reference_points.add("Rigid", [10, 10, 40])
    model.reference_points.add("Kinematic", [30, 10, 5])
    model.reference_points.add("Distributing", [30, 10, 15])
    model.constraints.add_rigid_body("Rigid_Body", "Rigid", nodes_of("N_Top_z1"))
    model.constraints.add_kinematic_coupling("Kinematic_Coupling", "Kinematic", surface_of("S_Low_x1"), u1=True,
                                             u2=True, u3=False)
    model.constraints.add_distributing_coupling("Distributing_Coupling", "Distributing", surface_of("S_Mid_x1"),
                                                u1=True, u2=True, u3=True, ur1=True, ur2=True, ur3=True)
    step = model.steps.add_static("Step-1", nlgeom=True, **automatic())
    step.bcs.add_fixed("Fix", nodes_of("N_Low_z0"))
    step.loads.add_concentrated_force("FR", point_of("Rigid"), f1=10, f3=-20)
    step.loads.add_moment("MR", point_of("Rigid"), m1=20, m3=50)
    step.loads.add_concentrated_force("FK", point_of("Kinematic"), f1=50)
    step.loads.add_concentrated_force("FD", point_of("Distributing"), f1=-20, f2=70)
    step.field_outputs.add_contact("CF", ["CDIS", "CSTR"])
    step.history_outputs.add_contact("CH", "Pair", ["CDIS", "CSTR"])
    step.history_outputs.add_nodal("HR", point_of("Rigid"), ["U", "RF"])
    step = model.steps.add_static("Step-2", nlgeom=True, **automatic())
    step.bcs.add_fixed("Fix", nodes_of("N_Low_z0"))
    step.bcs.add_displacement_rotation("Turn", point_of("Rigid"), u1=0, u2=0, u3=-0.01, ur1=0, ur2=0, ur3=0.002)


def build_thermal():
    """Heat transfer with every flux type, a coupled step, initial and defined temperatures."""
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [10, 10, 40], [2, 2, 4])
    mesh.import_mesh()
    model = pmx.model
    add_thermal_steel()
    model.sections.add_solid("Section", "Steel", part_of("Blk"))
    model.properties.replace(absolute_zero=-273.15, stefan_boltzmann=5.67e-11)
    model.amplitudes.add("A1", [[0, 0], [1, 1]])
    model.amplitudes.add("A2", [[0, 1], [0.5, 2], [1, 1]])
    model.initial_conditions.add_temperature("Initial", nodes_by_ids(1, 45), 20)
    step = model.steps.add_heat_transfer("Heat", deltmx=100, **automatic())
    step.bcs.add_temperature("T0", nodes_of("N_Blk_z0"), 60, amplitude_name="A1")
    step.loads.add_concentrated_flux("CF", nodes_of("N_Blk_z1"), 500, amplitude_name="A2")
    step.loads.add_surface_flux("SF", surface_of("S_Blk_x1"), 10, amplitude_name="A1")
    step.loads.add_body_flux("BF", part_of("Blk"), 0.5, amplitude_name="A2")
    step.loads.add_film_heat_transfer("Film", surface_of("S_Blk_z1"), 200, 0.5, amplitude_name="A1",
                                      coefficient_amplitude_name="A2")
    step.loads.add_radiation_heat_transfer("Radiation", surface_of("S_Blk_x0"), 300, 0.8, amplitude_name="A1",
                                           emissivity_amplitude_name="A2")
    step.field_outputs.add_nodal("NF", ["NT", "RFL"])
    step.field_outputs.add_element("EF", ["HFL"])
    step = model.steps.add_heat_transfer("Steady", steady_state=True)
    step.bcs.add_temperature("T0", nodes_of("N_Blk_z0"), 20)
    step.loads.add_surface_flux("SF", surface_of("S_Blk_z1"), 15)
    step = model.steps.add_coupled_temp_disp("Coupled", nlgeom=True, deltmx=500, **automatic())
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.bcs.add_temperature("T0", nodes_of("N_Blk_z0"), 20)
    step.loads.add_surface_flux("SF", surface_of("S_Blk_z1"), 100)
    step.loads.add_pressure("P", surface_of("S_Blk_x1"), 1)
    step = model.steps.add_static("Warm", nlgeom=True)
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.defined_fields.add_temperature("Warm", nodes_by_ids(1, 45), 120, amplitude_name="A2")


def build_shells():
    """Shell, composite and membrane sections with a material orientation, edge loads and both shell sides."""
    mesh = Mesh()
    mesh.add("Shl", [0, 0, 0], [40, 10], [4, 2], "S4")
    mesh.add("Com", [0, 20, 0], [40, 10], [4, 2], "S8R")
    mesh.add("Mem", [0, 40, 0], [40, 10], [4, 2], "M3D4")
    mesh.import_mesh()
    c, model = pmx.create, pmx.model
    add_steel()
    model.materials.add("Ply", [c.elastic_lamina([[130000, 9000, 0.28, 5000, 5000, 3300, 0]]), c.density(1.6e-9)])
    model.material_orientations.add("Turned", part_of("Com"), rotation_angle_deg=30)
    model.sections.add_shell("Shell", "Steel", part_of("Shl"), thickness=1.5, offset=0.5)
    model.sections.add_composite_shell("Composite", part_of("Com"),
                                       [[0.25, "Ply", 0], [0.25, "Ply", 45], [0.25, "Ply", 90]], offset=0.1,
                                       symmetric=True)
    model.sections.add_membrane("Membrane", "Steel", part_of("Mem"), thickness=0.4, offset=0.25)
    step = model.steps.add_static("Step-1")
    for part in ("Shl", "Com", "Mem"):
        step.bcs.add_fixed("Fix_" + part, nodes_of("N_" + part + "_x0"))
    step.loads.add_shell_edge_load("Edge", surface_of("S_Shl_x1"), 5)
    step.loads.add_pressure("Negative", surface_of("S_Shl_neg"), 0.01)
    step.loads.add_pressure("Positive", surface_of("S_Com_pos"), 0.02)
    step.field_outputs.remove(step.field_outputs.get_names())
    step.field_outputs.add_nodal("NF", ["U", "RF"], global_output=False)
    step.field_outputs.add_element("EF", ["S", "E", "ENER"], output="ThreeD")


def build_plane():
    """Plane stress with a thickness and loads on the edges."""
    mesh = Mesh()
    mesh.add("Plt", [0, 0, 0], [40, 10], [4, 2], "CPS4")
    mesh.import_mesh()
    add_steel()
    pmx.model.sections.add_solid("Section", "Steel", part_of("Plt"), thickness=2.5)
    for side in ("x1", "y1"):
        pmx.model.surfaces.add_from_node_set("S_" + side, "N_Plt_" + side)
    step = pmx.model.steps.add_static("Step-1")
    step.bcs.add_fixed("Fix", nodes_of("N_Plt_x0"))
    step.loads.add_pressure("P", surface_of("S_x1"), -5)
    step.loads.add_surface_traction("T", surface_of("S_y1"), f1=100)
    step.loads.add_concentrated_force("F", nodes_of("N_Plt_x1"), f2=3)


def build_directions():
    """Forces and equations on nodes whose boundary condition has a coordinate system."""
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [10, 10, 40], [2, 2, 4])
    mesh.import_mesh()
    model = pmx.model
    add_steel()
    model.sections.add_solid("Section", "Steel", part_of("Blk"))
    model.coordinate_systems.add("Turned", [0, 0, 0], [0.6, 0.8, 0], [-0.8, 0.6, 0], "Rectangular")
    model.constraints.add_compression_only("Support", surface_of("S_Blk_x1"), spring_stiffness=50)
    step = model.steps.add_static("Step-1")
    step.bcs.add_fixed("Fix", nodes_of("N_Blk_z0"))
    step.bcs.add_displacement_rotation("Roll", nodes_of("N_Blk_z1"), u3=0, coordinate_system_name="Turned")
    step.loads.add_concentrated_force("Global", nodes_of("N_Blk_z1"), f1=100)
    step.loads.add_concentrated_force("Same", nodes_of("N_Blk_z1"), f1=7, coordinate_system_name="Turned")


def build_fluxes():
    """A body flux that ends, in a model without a surface flux."""
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [10, 10, 40], [2, 2, 4])
    mesh.import_mesh()
    add_thermal_steel()
    pmx.model.sections.add_solid("Section", "Steel", part_of("Blk"))
    for name in ("Heated", "Cooled"):
        step = pmx.model.steps.add_heat_transfer(name, steady_state=True)
        step.bcs.add_temperature("T0", nodes_of("N_Blk_z0"), 60)
        if name == "Heated":
            step.loads.add_body_flux("BF", part_of("Blk"), 0.5)


# What the decks of the models must hold, because the solver gives wrong results or stops without it
WRITTEN = {"statics": [r"\*Step, Nlgeom=NO, Inc=50\n\*Static"],
           "dynamics": [r"(?s)^(?!.*, CENTRIF, .*, CENTRIF, ).*, CENTRIF, 10000, 1, 2, 3, 0, 0, 1\n",
                        r"\*Dload, Load case=1.*\n.*, Grav, 0, 1, 0, 0\n", r"\*Dload, Load case=2.*\n.*, Grav, 9810, 1, 0, 0\n"],
           "directions": [r"\*\* Name: Global\n\*Cload\n37, 1, 60\n37, 2, -80\n", r"\*\* Name: Same\n\*Cload\n37, 1, 7\n38, 1, 7\n",
                          r"\*Equation\n3\n\d+, 1, 1, 39, 1, -0\.6, 39, 2, 0\.8\n"],
           "fluxes": [r"(?s)\*Dflux, op=New.*\*End step.*\*Dflux, op=New.*\*End step"]}


# Written by hand the way an Abaqus deck is: mixed case, spaces, sets in capitals, a boundary condition before the
# steps, and conditions that the second step keeps, changes and adds to without Op=New. The third step starts anew.
# The second step reads a file whose path has a space, and keeps Nlgeom, which the third step turns off.
# The options Time reset and Follower have no counterpart in the application, so the import must name them.
FOREIGN_MODEL = """*MATERIAL ,  name = steel
*Density
 7.85e-9 ,
*ELASTIC , TYPE = isotropic
 2.1E+5 , .3
*amplitude, NAME=Ramp , time = Total Time
 0. , 0. , 1. , 1. ,
 2. , .5
*SOLID SECTION ,ELSET = BLK , material=STEEL
*boundary
n_blk_Z0 , 1 , 3
*INITIAL CONDITIONS , type = temperature
N_Blk_z0 , 20.
*Equation
2
14 , 1 , 1. , 15 , 1 , -1.
"""
FOREIGN_STEPS = """*STEP , NLGEOM , INC = 77
*STATIC , Time reset
 .1 , 1. , 1e-6 , .5
*BOUNDARY
N_BLK_Z1 , 3 , 3 , 0.01
*cload
N_Blk_Z1 , 1 , 2.5
*DLOAD
E_BLK_X1 , p4 , 3.
Blk , GRAV , 9810. , 0. , 0. , -1.
*Restart , write , frequency = 2
*NODE PRINT , nset = N_BLK_Z0 , TOTALS = yes
 rf
*END STEP
*Step, inc=88
*static , direct
 .25 , 1.
*boundary
N_BLK_Z1 , 3 , 3 , 0.02
*Cload , follower
N_Blk_Z1 , 2 , 1.5
*Temperature , file = "C:/Old results/first run.frd" , step = 1
*end step
*step , NLGEOM = no
*Static
*BOUNDARY , OP = NEW
N_BLK_Z0 , 1 , 3
*CLOAD , op = new , amplitude = RAMP
N_Blk_Z1 , 3 , 4.
*DLOAD, OP=NEW
*End Step
"""


def foreign_deck():
    mesh = Mesh()
    mesh.add("Blk", [0, 0, 0], [10, 10, 40], [2, 2, 4])
    # The element set gets the name of the part, so the section and the gravity are on a part
    return (mesh.text() + FOREIGN_MODEL + FOREIGN_STEPS).replace("Elset=Blk", "Elset=Solid_part-1") \
        .replace("ELSET = BLK", "ELSET = SOLID_PART-1").replace("Blk , GRAV", "solid_part-1 , GRAV")


BUILDERS = {"statics": build_statics, "dynamics": build_dynamics, "assembly": build_assembly,
            "thermal": build_thermal, "shells": build_shells, "plane": build_plane, "directions": build_directions,
            "fluxes": build_fluxes}


# The sessions ----------------------------------------------------------------------------------------------------

def deck_path(directory, name, exported):
    return os.path.join(directory, name + ("_again.inp" if exported else ".inp"))


def run_child(leg, name):
    """What a session this script started does: build a model and write its deck, or import the deck and write it.

    The deck written by hand is opened by the command line of the session, the others by the script, because a deck
    opened by the command line becomes a 3D model.
    """
    if name in BUILDERS:
        pmx.model.properties.unit_system = "MM_TON_S_C"
        pmx.model.properties.model_space = "PlaneStress" if name == "plane" else "ThreeD"
    if leg == "build":
        BUILDERS[name]()
    elif name in BUILDERS:
        pmx.import_file(deck_path(pmx.work_directory, name, False))
    pmx.export_to_calculix(deck_path(pmx.work_directory, name, leg == "import"))


def read_messages(output):
    """The warnings and errors of a session, each with the lines that continue it."""
    messages = []
    is_open = False
    for line in output.splitlines():
        if re.match(r"\s*(Warning|Error)\b", line):
            messages.append(line)
            is_open = True
        elif re.match(r"[\w ]+:", line) or not line.strip():
            is_open = False
        elif is_open:
            messages[-1] += "\n" + line
    return messages


def run_session(root, leg, name):
    """Runs a leg in a session of its own and returns the path of the deck it wrote and its messages."""
    import System
    executable = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName
    launcher = os.path.join(os.path.dirname(executable), "PrePoMax.com")
    check(os.path.isfile(launcher), launcher + " does not exist")
    directory = os.path.join(root, name)
    command = [launcher, "--script", SCRIPT, "--scriptArgs", leg + " " + name, "-g", "No", "-x", "Yes",
               "--noSettingsSave", "--timeout", str(CHILD_TIMEOUT), "-w", directory]
    if name not in BUILDERS:
        command += ["-f", deck_path(directory, name, False), "-u", "MM_TON_S_C"]
    completed = subprocess.run(command, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               timeout=CHILD_TIMEOUT + 30, creationflags=NO_WINDOW)
    output = completed.stdout.decode("utf-8", "replace")
    path = deck_path(directory, name, leg == "import")
    check(completed.returncode == 0 and os.path.isfile(path), "the session '%s %s' ended with exit code %d: %s"
          % (leg, name, completed.returncode, output[-3000:]))
    with open(path, encoding="utf-8") as reader:
        return reader.read(), read_messages(output)


def round_trip(root, name):
    """Returns what the deck of a model lost on its way through the application."""
    directory = os.path.join(root, name)
    os.makedirs(directory)
    if name in BUILDERS:
        first, _ = run_session(root, "build", name)
        added_keywords = None
        for pattern in WRITTEN.get(name, []):
            if not re.search(pattern, first.replace("\r\n", "\n"), re.I):
                return ["the written deck does not hold " + pattern]
    else:
        first = foreign_deck()
        with open(deck_path(directory, name, False), "w", encoding="utf-8") as writer:
            writer.write(first)
        added_keywords = NODE_CONDITIONS + ELEMENT_CONDITIONS
    if name == "statics":
        test_comparison(first)
    try:
        second, messages = run_session(root, "import", name)
    except Exception as error:
        return [str(error)]
    return compare(first, second, messages, added_keywords)


# The test --------------------------------------------------------------------------------------------------------
def test_comparison(text):
    """The comparison itself: a deck written in another way is the same, and a loss made by hand is reported."""
    def replaced(old, new):
        check(re.search(old, text, re.M), "the deck of the self check holds no " + old)
        return re.sub(old, new, text, count=1, flags=re.M)

    other = replaced(r"^210000, 0\.3$", "  2.1E+05 ,0.30 ,").replace("*Step, Nlgeom", "** Comment\n*STEP ,NLGEOM ")
    other = other.replace("Steel", "Iron").replace("N_Blk_z1", "Moved")
    other = other.replace("N_Blk_z0, 1, 6, 0", "N_Blk_z0, 1, 3\nN_Blk_z0, 4, 6")
    check(other != text and compare(text, other) == [], "a deck written in another way must be the same: " +
          "\n".join(compare(text, other)))
    losses = [("*STEP", r"^\*Step, Nlgeom", "*Step"),
              ("*DLOAD", r"^\*Dload, Amplitude=\w+", "*Dload"),
              ("*MATERIAL", r"^210000, 0\.3$", "210001, 0.3"),
              ("*BOUNDARY", r"_Side, 1, 1, 0\.001$", "_Side, 1, 1, 0.002"),
              ("*MATERIAL", r"^\*Density\n.*\n", ""),
              ("*CONTROLS", r"^\*Controls.*\n(?!\*).*\n(?:(?!\*).*\n)*", ""),
              ("*AMPLITUDE", r"^\*Amplitude, Name=In_Total.*\n(?:(?!\*).*\n)*", ""),
              ("steps", r"^\*Step, Nlgeom(?:.*\n)*?\*End step\n", "")]
    for keyword, old, new in losses:
        problems = compare(text, replaced(old, new))
        check(any(keyword in problem for problem in problems), "the comparison must report the lost %s: %s"
              % (keyword, problems))
    # A message excuses only the loss it names
    other = replaced(r"^\*Step, Nlgeom", "*Step")
    check(compare(text, other, ["Warning: The option 'Nlgeom' of the keyword *STEP was not read."]) == [],
          "a loss that a message names must pass")
    check(compare(text, other, ["Warning: The option 'Inc' of the keyword *STEP was not read."]) != [],
          "a message must not excuse another loss")


def main():
    root = tempfile.mkdtemp(prefix="PyTest_Inp_Round_Trip_")
    try:
        names = list(BUILDERS) + ["foreign"]
        with concurrent.futures.ThreadPoolExecutor(SESSIONS_AT_ONCE) as pool:
            results = list(pool.map(lambda name: round_trip(root, name), names))
        problems = [name + " " + problem for name, result in zip(names, results) for problem in result]
        check(not problems, "%d differences after a round trip:\n%s" % (len(problems), "\n".join(problems)))
        print("TEST PASSED")
    finally:
        shutil.rmtree(root, ignore_errors=True)


if len(sys.argv) > 1:
    run_child(sys.argv[1], sys.argv[2])
else:
    main()
