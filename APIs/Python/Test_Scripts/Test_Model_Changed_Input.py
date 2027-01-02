#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Checks that a model regenerated with changed input either uses the same regions as before or says which items may not:
#the geometry file, the mesh size and the parameters are changed, and files are taken away or damaged. A bracket whose
#arm, thickness or hole changes is regenerated from a saved model and in the session it was made in.
#
#A script cannot replace the model it runs on, so this script starts itself in sessions of its own
#("<session> <arguments>"). The solver is not needed.
#
#  PrePoMax.com --script Test_Model_Changed_Input.py -g No -x Yes -w <work directory>
#
#Expected process exit code 0.

import concurrent.futures
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

# A console program started from a process without a visible console opens a window of its own
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)

SCRIPT = os.path.abspath(sys.argv[0])
CHILD_TIMEOUT = 100
SESSIONS_AT_ONCE = 4
PARAMETERS = "parameters.pmp"
WARNING = "may no longer use the region they were made for"
PART = "part.brep"

# Arm length, thickness, position and radius of the hole
SHAPES = {"base": (100.0, 10.0, 60.0, 4.0), "longer": (140.0, 10.0, 60.0, 4.0), "thicker": (100.0, 15.0, 60.0, 4.0),
          "moved_hole": (100.0, 10.0, 75.0, 4.0), "no_hole": (100.0, 10.0, 60.0, 0.0)}


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


# Sessions started by the test ------------------------------------------------------------------------------------

def write_shapes(folder):
    """The geometry files, each a bracket in the plane xy that is 100 long and 20 wide with an arm along y."""
    import clr
    clr.AddReference("GmshCommon")
    from GmshCommon import Gmsh
    from System import Array, Double, Int32, Tuple
    occ = Gmsh.Model.OCC

    def loop(curves):
        return occ.AddCurveLoop(Array[Int32](curves))

    Gmsh.Initialize()
    Gmsh.Option.SetNumber("General.Terminal", 0)
    for name, (arm, thickness, x, radius) in SHAPES.items():
        Gmsh.Model.Add(name)
        corners = [occ.AddPoint(a, b, 0.0) for a, b in ((0.0, 0.0), (100.0, 0.0), (100.0, 20.0), (20.0, 20.0),
                                                        (20.0, arm), (0.0, arm))]
        loops = [loop([occ.AddLine(corners[i], corners[(i + 1) % 6]) for i in range(6)])]
        area = 2000.0 + 20.0 * (arm - 20.0) - 3.141592654 * radius ** 2
        if radius > 0:
            centre, top, bottom = [occ.AddPoint(x, 10.0 + y, 0.0) for y in (0.0, radius, -radius)]
            arcs = [-occ.AddCircleArc(top, centre, bottom, True), -occ.AddCircleArc(bottom, centre, top, True)]
            loops.append(loop(arcs[::-1]))
        face = occ.AddPlaneSurface(Array[Int32](loops))
        occ.Extrude(Array[Tuple[Int32, Int32]]([Tuple[Int32, Int32](2, face)]), 0.0, 0.0, thickness, None,
                    Array[Int32]([]), Array[Double]([]), False)
        occ.Synchronize()
        volume = sum(occ.GetMass(3, entity.Item2) for entity in Gmsh.Model.OCC.GetEntities(3))
        check(abs(volume - area * thickness) < 1e-3 * volume, "the shape %s has a wrong volume" % name)
        Gmsh.Write(os.path.join(folder, name + ".brep"))


def pick(target, point, select_by):
    return pmx.create.selection_by_pick("femodel", target, point, select_by)


def build(with_job=False):
    """The model on the bracket: regions on the end of the arm, on the hole and on the face at x = 100."""
    model, create = pmx.model, pmx.create
    model.properties.model_space = "ThreeD"
    model.properties.unit_system = "MM_TON_S_C"
    model.parameters.add("E", 210000.0)
    pmx.import_file(os.path.join(pmx.work_directory, PART))
    part = model.geometry.parts.first()
    model.mesh.setup_items.add_meshing_parameters(
        "Size", create.selection_by_ids("geometry", "geometry", "parts", [part.id]), max_size=8.0)
    model.mesh.generate(part.name)
    model.node_sets.add("End", pick("nodes", [10.0, 100.0, 5.0], "Geometry"))
    model.node_sets.add("End_Corner", pick("nodes", [0.0, 100.0, 10.0], "Node"))
    model.node_sets.add("Hole", pick("nodes", [64.0, 10.0, 5.0], "Geometry"))
    model.node_sets.add("Side", pick("nodes", [100.0, 10.0, 5.0], "Geometry"))
    ids = list(model.node_sets["End"].get_node_ids())
    model.node_sets.add("End_Numbers", create.selection_by_ids("femodel", "nodes", "nodes", [int(i) for i in ids]))
    model.reference_points.add_from_region("End_Centre", "CenterOfGravity", "NodeSetName", "End")
    model.materials.add("Steel", [create.elastic("=E", 0.3)])
    step = model.steps.add_static("Step-1")
    step.bcs.add_fixed("Fix", pick("nodes", [100.0, 10.0, 5.0], "Geometry"))
    step.loads.add_pressure("Press", pick("surfaces", [10.0, 100.0, 5.0], "Geometry"), 1.0)
    if with_job:
        pmx.jobs.add("Job", work_directory=pmx.work_directory, number_of_cpus=1)


def state():
    """What the model has: the parts and the box of every node set."""
    data = pmx.model.nodes.get_data()
    at = {int(node_id): i for i, node_id in enumerate(data.ids)}
    sets = {}
    for name in ("End", "End_Corner", "Hole", "Side", "End_Numbers"):
        if name not in list(pmx.model.node_sets.get_names()):
            continue
        points = [data.coordinates[at[int(i)]] for i in pmx.model.node_sets[name].get_node_ids() if int(i) in at]
        sets[name] = [len(points)] + [round(float(f(p[k] for p in points)), 3) for k in range(3) for f in (min, max)
                                      if points]
    return {"jobs": list(pmx.jobs.get_names()), "parts": [[part.name, part.node_count] for part in pmx.model.parts], "sets": sets}


class Session(object):
    """The regeneration and the undo of a user, which a script may not start, on commands recorded one by one."""

    def __init__(self):
        import System
        from System.Reflection import BindingFlags
        self.flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic
        assembly = [a for a in System.AppDomain.CurrentDomain.GetAssemblies() if a.GetName().Name == "PrePoMax"][0]
        form = assembly.GetType("PrePoMax.Program").GetField("_mainForm", self.flags).GetValue(None)
        self.controller = form.GetType().GetField("_controller", self.flags).GetValue(form)
        self.all = System.Enum.Parse(assembly.GetType("PrePoMax.Commands.RegenerateTypeEnum"), "All")
        self.objects = System.Array[System.Object]
        self.controller.BatchRegenerationMode = False
        while self.commands().IsCommandRecordingSuppressed:
            self.commands().EndCommandRecordingSuppression()

    def commands(self):
        return self.controller.GetType().GetField("_commands", self.flags).GetValue(self.controller)

    def call(self, name, *arguments):
        try:
            self.controller.GetType().GetMethod(name, self.flags).Invoke(self.controller, self.objects(list(arguments)))
        except Exception as error:
            return str(getattr(error, "InnerException", None) or error)
        return ""

    def regenerate(self):
        return self.call("RegenerateHistoryCommands", False, False, self.all)

    def undo(self):
        return self.call("UndoHistory", self.all)

    def position(self):
        return self.commands().CurrPositionIndex

    def close(self):
        self.commands().BeginCommandRecordingSuppression()


def change_in_session(shape):
    """The part changes under the open model, and the history is regenerated."""
    session = Session()
    build()
    before = state()
    if shape != "size":
        shutil.copyfile(os.path.join(os.path.dirname(pmx.work_directory), "shapes", shape + ".brep"),
                        os.path.join(pmx.work_directory, PART))
        error = session.regenerate()
    else:
        pmx.model.mesh.setup_items.replace_meshing_parameters("Size", max_size=14.0)
        pmx.model.mesh.generate(pmx.model.geometry.parts.first().name)
        error = ""
    session.call("WarnAboutMovedPicks")
    result = {"error": error, "before": before, "after": state()}
    session.close()
    return result


def lose_in_session(what, action):
    """The part is taken away or damaged before an undo or a regeneration, and put back after it."""
    session = Session()
    build(True)
    before, position = state(), session.position()
    file_name = os.path.join(pmx.work_directory, PART)
    os.remove(file_name)
    if what == "damaged":
        with open(file_name, "w") as writer:
            writer.write("this is no geometry\n" * 20)
    error = session.undo() if action == "undo" else session.regenerate()
    result = {"error": error, "before": before, "after": state(), "position": [position, session.position()]}
    shutil.copyfile(os.path.join(os.path.dirname(pmx.work_directory), "shapes", "base.brep"), file_name)
    result["error_of_repaired"] = session.regenerate()
    result["repaired"] = state()
    session.close()
    return result


def damage_parameters_in_session():
    """The imported parameter file is damaged before an undo, and the mesh size changes after the refusal."""
    session = Session()
    build()
    file_name = os.path.join(pmx.work_directory, PARAMETERS)
    with open(file_name, "w") as writer:
        writer.write("E;210000\n")
    pmx.model.parameters.import_from_file(file_name)
    before = state()
    with open(file_name, "a") as writer:
        writer.write("this is no parameter\n")
    pmx.model.parameters.add("last", 1.0)
    session.call("WarnAboutMovedPicks")
    error = session.undo()
    result = {"error": error, "before": before, "after": state(),
              "kept": "last" in list(pmx.model.parameters.get_names())}
    pmx.model.mesh.setup_items.replace_meshing_parameters("Size", max_size=14.0)
    pmx.model.mesh.generate(pmx.model.geometry.parts.first().name)
    session.call("WarnAboutMovedPicks")
    session.close()
    return result


# The test --------------------------------------------------------------------------------------------------------

def run_prepomax(folder, *options):
    """The exit code and the output of PrePoMax run in the folder."""
    import System
    executable = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName
    launcher = os.path.join(os.path.dirname(executable), "PrePoMax.com")
    check(os.path.isfile(launcher), launcher + " does not exist")
    command = [launcher] + list(options) + ["-g", "No", "-x", "Yes", "--noSettingsSave", "-w", folder,
                                            "--timeout", str(CHILD_TIMEOUT)]
    completed = subprocess.run(command, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               timeout=CHILD_TIMEOUT + 30, creationflags=NO_WINDOW)
    return completed.returncode, completed.stdout.decode("utf-8", "replace")


def run_script(folder, arguments, *options):
    code, output = run_prepomax(folder, "--script", SCRIPT, "--scriptArgs", arguments, *options)
    check(code == 0, "the session '%s' ended with the exit code %d: %s" % (arguments, code, output[-1500:]))
    return output


def named_items(output):
    """How many warnings the output has, and the items they name with the reason."""
    line = r"^(?:Step-1, )?[a-zA-Z ]+ ([\w-]+): ((?:the point|is selected|uses the part) .*)$"
    items = dict(re.findall(line, output, re.M))
    return output.count(WARNING), {name: reason.strip() for name, reason in items.items()}


def new_folder(root, name, shape="base"):
    folder = os.path.join(root, name)
    os.makedirs(folder)
    shutil.copyfile(os.path.join(root, "shapes", shape + ".brep"), os.path.join(folder, PART))
    return folder


def run_session(root, arguments):
    """The output and the result of a session that changes or loses the part of its own model."""
    folder = new_folder(root, arguments.replace(" ", "_"))
    output = run_script(folder, arguments)
    with open(os.path.join(folder, "result.json")) as reader:
        return output, json.load(reader)


def test_shape(root, shape, moved, kept):
    """The items whose region moved are named once, the others are not, and those have the region they had."""
    output, result = run_session(root, "change " + shape)
    check(result["error"] == "", "%s: the regeneration failed: %s" % (shape, result["error"]))
    count, items = named_items(output)
    check(count == (1 if moved else 0), "%s: %d warnings instead of one: %s" % (shape, count, items))
    for name, reason in moved.items():
        check(reason in items.get(name, ""), "%s: %s should be named with '%s', the warning names %s"
              % (shape, name, reason, items))
    for name in kept:
        check(name not in items, "%s: %s did not move but is named: %s" % (shape, name, items.get(name)))
    if shape == "base":
        check(result["before"] == result["after"], "the same part gives another model")
    if "Side" in kept:
        box = result["after"]["sets"]["Side"][1:5]
        check(box == [100.0, 100.0, 0.0, 20.0], "%s: Side is on another face: %s" % (shape, box))
    if "End" in moved:
        check("(used by Reference point End_Centre)" in items["End"],
              "the item that uses End is not named: " + items["End"])


def test_lost_part(root, what, action):
    """An undo or a regeneration without its file changes nothing, names the file and works once the file is back."""
    name = "%s part, %s" % (what, action)
    _, result = run_session(root, "lose %s %s" % (what, action))
    check(PART in result["error"], name + ": the message does not name the file: " + result["error"])
    check(result["before"] == result["after"], name + ": the model changed: " + str(result["after"]))
    check(result["position"][0] == result["position"][1], name + ": the history position moved")
    check(result["error_of_repaired"] == "", name + ": the repaired part fails: " + result["error_of_repaired"])
    check(result["before"] == result["repaired"], name + ": the repaired part gives another model")


def test_damaged_parameters(root):
    """A refused undo keeps the model, and the next remeshing still says which items it moved."""
    output, result = run_session(root, "parameters")
    check(PARAMETERS in result["error"], "damaged parameters: the message does not name the file: " + result["error"])
    check(result["before"] == result["after"] and result["kept"], "damaged parameters: the model changed")
    check("End_Numbers" in named_items(output)[1], "damaged parameters: a refused undo silences the next warning")


def test_saved_model(root):
    """An unattended regeneration of a saved model: the warning, the exit code and the names of the parameters."""
    folder = new_folder(root, "saved")
    run_script(folder, "build", "--save", os.path.join(folder, "model.pmx"))
    part, model = os.path.join(folder, PART), os.path.join(folder, "model.pmx")

    code, output = run_prepomax(folder, "-r", model)
    check(code == 0 and named_items(output)[0] == 0, "the unchanged model is not regenerated quietly: %d, %s"
          % (code, named_items(output)))
    code, output = run_prepomax(folder, "-r", model, "-p", "E=70000;modulus=3")
    check(code != 0 and "modulus" in output, "a parameter the model does not have is accepted: %d" % code)
    shutil.copyfile(os.path.join(root, "shapes", "longer.brep"), part)
    code, output = run_prepomax(folder, "-r", model)
    count, items = named_items(output)
    check(code == 0 and count == 1 and {"End", "End_Corner", "Press"} <= set(items) and "Side" not in items,
          "the longer arm gives the exit code %d, %d warnings and %s" % (code, count, items))
    os.remove(part)
    code, output = run_prepomax(folder, "-r", model)
    check(code != 0 and PART in output, "a missing part gives the exit code %d" % code)


def main():
    root = tempfile.mkdtemp(prefix="PyTest_Changed_Input_")
    try:
        shapes = os.path.join(root, "shapes")
        os.makedirs(shapes)
        run_script(shapes, "write")
        far, numbers = "from the closest", "is selected by numbers"
        tests = [
            lambda: test_shape(root, "base", {}, ["End", "End_Corner", "Hole", "Side", "Fix", "Press"]),
            lambda: test_shape(root, "longer", {"End": far, "End_Corner": "", "Press": far}, ["Hole", "Side", "Fix"]),
            lambda: test_shape(root, "thicker", {"End_Numbers": numbers}, ["End", "Hole", "Side", "Fix", "Press"]),
            lambda: test_shape(root, "moved_hole", {"Hole": far}, ["End", "Side", "Fix", "Press"]),
            lambda: test_shape(root, "no_hole", {"Hole": far}, ["End", "Side", "Fix", "Press"]),
            lambda: test_shape(root, "size", {"End_Numbers": numbers}, ["End", "Hole", "Side", "Fix", "Press"]),
            lambda: test_lost_part(root, "missing", "undo"),
            lambda: test_lost_part(root, "missing", "regenerate"),
            lambda: test_lost_part(root, "damaged", "undo"),
            lambda: test_lost_part(root, "damaged", "regenerate"),
            lambda: test_damaged_parameters(root),
            lambda: test_saved_model(root)]
        with concurrent.futures.ThreadPoolExecutor(SESSIONS_AT_ONCE) as pool:
            problems = [str(e) for e in pool.map(problem_of, tests) if e]
        check(not problems, "%d of %d checks fail:\n%s" % (len(problems), len(tests), "\n".join(problems)))
        print("TEST PASSED")
    finally:
        shutil.rmtree(root, ignore_errors=True)


def problem_of(test):
    try:
        test()
    except Exception as error:
        return error


def write_result(result):
    with open(os.path.join(pmx.work_directory, "result.json"), "w") as writer:
        json.dump(result, writer)


if len(sys.argv) < 2:
    main()
elif sys.argv[1] == "write":
    write_shapes(pmx.work_directory)
elif sys.argv[1] == "build":
    build()
elif sys.argv[1] == "parameters":
    write_result(damage_parameters_in_session())
elif sys.argv[1] == "change":
    write_result(change_in_session(sys.argv[2]))
else:
    write_result(lose_in_session(sys.argv[2], sys.argv[3]))
