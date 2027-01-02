#PrePoMax Python Script
#The PrePoMax object is available as 'pmx'
#
#Harmonic.frd contains a synthetic tetrahedron at 10 and 20 Hz. At nodes 1, 6 and 9 the only nonzero
#components are U1 = (3 + 4i) and S11 = (12 + 5i), both multiplied by node ID and increment ID.
#Node 4 has U1 = 1 + 1e8i and unit shear superimposed on a hydrostatic stress of 1e8.
#
#  PrePoMax.com -f Harmonic.frd -u MM_TON_S_C --script Test_Result_Harmonic.py -g No -x Yes -w <dir>
#
#Expected process exit code 0.

import math


def check(condition, message):
    if not condition:
        raise Exception("TEST FAILED: " + message)


def check_unavailable_history(component, mode, replace):
    from System.Windows.Forms import Application
    controller = next(form.Controller for form in Application.OpenForms if form.GetType().Name == "FrmMain")
    count = controller.GetCommands().Count
    names = list(histories.get_names())
    try:
        if replace:
            histories.replace_from_field("Real1", "Real1", "DISP", [component], region, step_id=1, increment_id=1,
                                         complex_result_type=mode)
        else:
            histories.add_from_field("Unavailable", "DISP", [component], region, step_id=1, increment_id=1,
                                     complex_result_type=mode)
    except Exception as error:
        check("complex_result_type" in str(error) and component in str(error), "unexpected error " + str(error))
    else:
        raise Exception("TEST FAILED: an unavailable history component was accepted")
    check(controller.GetCommands().Count == count, "a refused history was recorded")
    check(list(histories.get_names()) == names, "a refused history changed the result")
    check_curve("Real1", "Local", "U2", 9, [-27], [10])


def check_history_from_another_view():
    from System.Windows.Forms import Application
    from CaeResults import ComplexResultTypeEnum
    current = next(form.Controller.CurrentResult for form in Application.OpenForms if form.GetType().Name == "FrmMain")
    mode, angle = current.ComplexResultType, current.ComplexAngleDeg
    try:
        current.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 33)
        histories.add_from_field("RealNorm", "local", ["all"], region, step_id=1, increment_id=1)
        check_curve("RealNorm", "Local", "ALL", 9, [27], [10])
        check(current.ComplexResultType == ComplexResultTypeEnum.Phase, "the real history changed the displayed phase")
        current.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 33)
        histories.add_from_field("Wave", "disp", ["u1"], region, step_id=1, increment_id=1, harmonic=True)
        check_curve("Wave", "DISP", "U1", 9, [9 * value for value in displacement], angles)
        check(current.ComplexResultType == ComplexResultTypeEnum.Max, "the harmonic history changed the displayed maximum")
    finally:
        current.SetComplexResultTypeAndAngle(mode, angle)


def curve(name, field, component, node):
    return histories[name].fields[field].components[component].entries[str(node)].get_data()


def check_curve(name, field, component, node, expected, times):
    data = curve(name, field, component, node)
    label = "%s.%s.%s at node %s" % (name, field, component, node)
    check(list(data.time) == list(times), label + " has an incorrect time or angle axis")
    check(data.count == len(expected), label + " has an incorrect sample count")
    for time, value, target in zip(times, data.values, expected):
        check(abs(value - target) < 1e-5, "%s at %s returned %s instead of %s" % (label, time, value, target))


def check_rotation(sign):
    for inc in (1, 2):
        for node in nodes:
            factor = sign * inc * node
            for mode, value in (("Real", 3), ("Imaginary", 4), ("RealAtAngle", -4), ("Magnitude", 5)):
                check_curve(mode + str(inc), "Local", "U2", node, [factor * value if mode != "Magnitude" else abs(factor) * 5],
                            [10 * inc])
            check_curve("LocalWave" + str(inc), "Local", "U2", node, [factor * u for u in displacement], angles)


# The animation legend is produced by the display actor. Use the same deferred component provider as a harmonic view.
def check_animation_range():
    from math import sqrt
    from System import Array, Double, Func, Int32, Object, Single
    from System.Reflection import BindingFlags
    from CaeGlobals import AnimationFrameSource, NodesExchangeData, ResultFieldExchangeData, ResultFieldTypeEnum
    from vtkControl import vtkMaxActor, vtkMaxActorAnimationData, vtkMaxActorData

    def field(frame):
        # Four samples of 3 cos(a) - 4 sin(a) along X. In the rotated copy the Y component follows X.
        result = ResultFieldExchangeData()
        result.Type = ResultFieldTypeEnum.Vector
        result.ComponentIndex = 1
        x = [3, -4, -3, 4][frame]
        result.ComponentValues = Array[Array[Single]]([Array[Single]([v]) for v in (x, 0, 0)])
        return result

    data = vtkMaxActorData()
    data.FrameSource = AnimationFrameSource()
    data.FrameSource.ResultFieldProvider = Func[Int32, ResultFieldExchangeData](field)
    frames = [NodesExchangeData() for _ in range(4)]
    frames[0].FlatCoor = Array[Single]([0, 0, 0])
    frames[0].ResultField = field(0)
    data.Geometry.Nodes = frames[0]
    data.Geometry.NodesAnimation = Array[NodesExchangeData](frames)
    actor = vtkMaxActor(data)
    actor.InitializeAnimation(data)
    flags = BindingFlags.NonPublic | BindingFlags.Instance
    method = actor.GetType().GetMethod("TryGetAnimationResultRange", flags)
    turn = Array[Double]([0, -1, 0, 1, 0, 0, 0, 0, 1])
    arguments = Array[Object]([Array[Array[Double]]([turn]), Double(0), Double(0)])
    found = method.Invoke(actor, arguments)
    check(found and arguments[1] == -4 and arguments[2] == 4,
          "rotated animation range should be -4 to 4, got %s to %s" % (arguments[1], arguments[2]))

    # A scale animation shares component arrays and changes only the scale. The copy must blend it continuously.
    base = field(0)
    first, second = NodesExchangeData(), NodesExchangeData()
    first.ResultField = base.WithScaleFactor(-1)
    second.ResultField = base.WithScaleFactor(1)
    start = vtkMaxActorAnimationData(first, None)
    end = vtkMaxActorAnimationData(second, None)
    blended = None
    for weight in (0.25, 0.5, 0.75):
        blended = vtkMaxActorAnimationData.Blend(start, end, weight, blended)
        actual = blended.ResultField.GetTransformedValues(turn)[0]
        check(actual == 3 * (2 * weight - 1), "scaled copy jumps at weight %s" % weight)
    check(base.GetTransformedValues(turn)[0] == 3, "animation changed the original field")

    # Across increments the viewport interpolates displayed scalars. A copy must interpolate its own
    # transformed endpoint values even when taking magnitude or phase is nonlinear.
    from CaeGlobals import ResultFieldValueModeEnum

    def check_blend(first, second, rotation, expected):
        data = vtkMaxActorData()
        frames = [NodesExchangeData(), NodesExchangeData()]
        for frame, values in zip(frames, (first, second)):
            frame.FlatCoor = Array[Single]([0, 0, 0])
            frame.ResultField = values
        data.Geometry.Nodes = frames[0]
        data.Geometry.NodesAnimation = Array[NodesExchangeData](frames)
        actor = vtkMaxActor(data)
        actor.InitializeAnimation(data)
        copy = vtkMaxActor(actor)
        copy.ApplyResultFieldTransformation(rotation)
        refresh = actor.GetType().GetMethod("RefreshAnimationCopy", flags)
        for weight, target in zip((0.25, 0.5, 0.75), expected):
            actor.SetAnimationFrame(0, 1, weight)
            refresh.Invoke(copy, Array[Object]([actor]))
            check(abs(copy.Values[0] - target) < 1e-5,
                  "%s copy interpolated to %s instead of %s" % (first.ValueMode, copy.Values[0], target))

    def components(*values):
        return Array[Array[Single]]([Array[Single]([value]) for value in values])

    for mode, expected in ((ResultFieldValueModeEnum.ComplexMagnitude, (3.25, 3.5, 3.75)),
                           (ResultFieldValueModeEnum.ComplexPhase, (45, 90, 135))):
        first, second = field(0), field(1)
        first.ValueMode = second.ValueMode = mode
        first.ImaginaryComponentValues = second.ImaginaryComponentValues = components(0, 0, 0)
        check_blend(first, second, turn, expected)
        # The displayed phase goes from +45 to -45 degrees even when the real array is shared.
        second.ComponentValues = first.ComponentValues
        first.ImaginaryComponentValues = components(3, 0, 0)
        second.ImaginaryComponentValues = components(-3, 0, 0)
        expected = (sqrt(18),) * 3 if mode == ResultFieldValueModeEnum.ComplexMagnitude else (22.5, 0, -22.5)
        check_blend(first, second, turn, expected)
    check_blend(field(0).WithScaleFactor(-1), field(1), turn, (-3.25, -3.5, -3.75))

    # Blending diagonal stresses before rotation rounds away the difference between adjacent floats.
    first, second = ResultFieldExchangeData(), ResultFieldExchangeData()
    first.Type = second.Type = ResultFieldTypeEnum.SymmetricTensor
    first.ComponentIndex = second.ComponentIndex = 3
    first.ComponentValues = components(1e8, 1e8, 1e8, 0, 0, 0)
    second.ComponentValues = components(1e8 + 8, 1e8, 1e8, 0, 0, 0)
    c = sqrt(0.5)
    check_blend(first, second, Array[Double]([c, -c, 0, c, c, 0, 0, 0, 1]), (1, 2, 3))


def check_animation_extrema():
    from System import Array, Double, Func, Int32, Object, Single, String
    from System.Reflection import BindingFlags
    from CaeGlobals import NodesExchangeData, ResultFieldExchangeData, ResultFieldTypeEnum
    from vtkControl import vtkMaxActor, vtkMaxActorData

    # A sharp edge repeats label 2. Interior label 14 is absent from both surfaces.
    # It wins the blended frame although the surface nodes win both endpoints.
    def sample(ids, x, y, xyz):
        nodes = NodesExchangeData()
        nodes.Ids = Array[Int32](ids)
        nodes.FlatCoor = Array[Single](xyz)
        nodes.Values = Array[Single](y)
        if directional:
            field = ResultFieldExchangeData()
            field.Type = ResultFieldTypeEnum.Vector
            field.ComponentIndex = 1
            field.ComponentValues = Array[Array[Single]]([Array[Single](a) for a in (x, y, [0] * len(x))])
            nodes.ResultField = field
        return nodes

    def interior(name, frame, ids):
        check(list(ids) == [14], "expected only the interior label")
        return sample([14], [9 + 2 * frame], [2.75], [1 + frame, 2, 0])

    for directional in (False, True):
        data = vtkMaxActorData()
        data.Name = "Part"
        data.HasVolumeCells = data.VolumeGridAvailable = True
        data.PartNodeIds = Array[Int32]([1, 2, 14])
        frames, extremes = [], []
        for i, y in enumerate(([3, 0, 3], [0, 5, 0])):
            frames.append(sample([2, 1, 2], [0, 1, 0], y, [0, 0, 0, 3, 4, 0, 0, 0, 0]))
            ends = NodesExchangeData()
            ends.Ids = Array[Int32]([1, 2] if i == 0 else [2, 1])
            ends.Values = Array[Single]([0, max(y)])
            ends.Coor = Array[Array[Double]]([Array[Double]([3, 4, 0] if n == 1 else [0, 0, 0]) for n in ends.Ids])
            extremes.append(ends)
        data.Geometry.Nodes = frames[0]
        data.Geometry.NodesAnimation = Array[NodesExchangeData](frames)
        data.Geometry.ExtremeNodesAnimation = Array[NodesExchangeData](extremes)
        actor = vtkMaxActor(data)
        actor.AnimationNodesProvider = Func[String, Int32, Array[Int32], NodesExchangeData](interior)
        copy = vtkMaxActor(actor)
        turn = Array[Double]([0, -1, 0, 6, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1])
        copy.AppendTransform(turn)
        rotation = vtkMaxActor.GetResultFieldTransformation(turn)
        copy.ApplyResultFieldTransformation(rotation)
        if directional:
            check(copy.MaxNode.Id == 14 and copy.MaxNode.Value == 7, "stationary copy missed an interior maximum")
            check(list(copy.MaxNode.Coor) == [4, 0, 0], "stationary interior maximum location")
        else:
            copy.SetValues(frames[0].Values, extremes[0])
            copy.UpdateResultFields(None)
            check(list(copy.MaxNode.Coor) == [6, 0, 0], "refresh lost a stationary marker transformation")
        actor.InitializeAnimation(data)
        copy = vtkMaxActor(actor)
        copy.AppendTransform(turn)
        copy.ApplyResultFieldTransformation(rotation)
        flags = BindingFlags.NonPublic | BindingFlags.Instance
        if directional:
            args = Array[Object]([Array[Array[Double]]([rotation]), Double(0), Double(0)])
            found = actor.GetType().GetMethod("TryGetAnimationResultRange", flags).Invoke(actor, args)
            check(found and args[1] == 0 and args[2] == 11, "legend skipped a rotated interior node")
        actor.SetAnimationFrame(0, 1, 0.5)
        actor.GetType().GetMethod("RefreshAnimationCopy", flags).Invoke(copy, Array[Object]([actor]))
        check(actor.MaxNode.Id == 14 and actor.MaxNode.Value == 2.75, "blended maximum did not follow the interior node")
        check(copy.MaxNode.Id == 14 and copy.MaxNode.Value == (10 if directional else 2.75), "incorrect copied maximum")
        check(list(copy.MaxNode.Coor) == [4, 1.5, 0], "copied maximum did not follow the transformed point")


result = pmx.results.current
histories = result.history_outputs
fields = result.field_outputs
nodes = [9, 1, 6]
region = pmx.create.selection_by_ids("results", "nodes", "nodes", nodes)
angles = range(361)
displacement = [3 * math.cos(math.radians(a)) - 4 * math.sin(math.radians(a)) for a in angles]
stress = [12 * math.cos(math.radians(a)) - 5 * math.sin(math.radians(a)) for a in angles]

result.mesh.coordinate_systems.add("Left", [0, 0, 0], [0, 1, 0], [-1, 0, 0])
result.mesh.coordinate_systems.add("Right", [0, 0, 0], [0, -1, 0], [1, 0, 0])
fields.add_coordinate_system_transform("Local", "DISP", "Left")
for inc in (1, 2):
    for mode in ("Real", "Imaginary", "RealAtAngle", "Magnitude"):
        options = {"complex_angle_deg": 90} if mode == "RealAtAngle" else {}
        histories.add_from_field(mode + str(inc), "Local", ["U2"], region, step_id=1, increment_id=inc,
                                 complex_result_type=mode, **options)
    histories.add_from_field("LocalWave" + str(inc), "Local", ["U2"], region, step_id=1, increment_id=inc, harmonic=True)
    name = "StressWave" + str(inc)
    histories.add_from_field(name, "STRESS", ["S11", "MISES", "TRESCA"], region, step_id=1, increment_id=inc,
                             harmonic=True, output_node_coordinates="Deformed")
    for node in nodes:
        factor = inc * node
        check_curve(name, "COORDINATES", "X", node, [factor * u for u in displacement], angles)
        check_curve(name, "STRESS", "S11", node, [factor * s for s in stress], angles)
        for component in ("MISES", "TRESCA"):
            check_curve(name, "STRESS", component, node, [factor * abs(s) for s in stress], angles)
    name = "Mean" + str(inc)
    histories.add_from_field(name, "STRESS", ["S11", "MISES"], region, step_id=1, increment_id=inc, harmonic=True,
                             filter1=histories.create_average_filter(operate_on="Rows"))
    factor = inc * sum(nodes) / len(nodes)
    check_curve(name, "STRESS", "MISES", "Average", [factor * abs(s) for s in stress], angles)

check_rotation(-1)
check_history_from_another_view()
check_unavailable_history("ALL", "Phase", False)
check_unavailable_history("U1", "Max", True)
fields.replace_coordinate_system_transform("Local", "Local", "DISP", "Right")
check_rotation(1)

special = pmx.create.selection_by_ids("results", "nodes", "nodes", [4])
histories.add_from_field("Quadrature", "DISP", ["U1"], special, step_id=1, increment_id=1, harmonic=True)
x = curve("Quadrature", "DISP", "U1", 4)
check(list(x.values)[::90] == [1, -1e8, -1, 1e8, 1], "the smaller displacement was lost at a quarter turn")
histories.add_from_field("Shear", "STRESS", ["TRESCA"], special, step_id=1, increment_id=1, harmonic=True)
check_curve("Shear", "STRESS", "TRESCA", 4, [2 * abs(math.cos(math.radians(a))) for a in angles], angles)
check_animation_range()
check_animation_extrema()
print("TEST PASSED")
