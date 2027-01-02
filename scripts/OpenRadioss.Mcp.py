"""Run with uv run scripts/OpenRadioss.Mcp.py after the x64 Debug build and Prepare-PythonRuntime.ps1."""
import json
import math
from pathlib import Path
import secrets
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "APIs/Python/Test_Scripts"))
from Test_Mcp_Workflow import ChildSession, wait_until_idle


def exercise(session):
    session.wait_until_listening()
    endpoint = session.endpoint()
    wait_until_idle(endpoint)

    def run(source):
        result = endpoint.json_tool("run_python", {"source": source, "timeout": 160})
        assert not result.get("failed") and not result.get("running"), result

    plain = Path(session.directory) / "Plain.pmx"
    run("assert pmx.project_mode == 'PMX' and not list(pmx.pmx_blockers())")
    run("pmx.set_project_mode('PMXSH')\nassert pmx.project_mode == 'PMXSH'")
    endpoint.failing_python(f"pmx.save({str(plain)!r})")
    run("pmx.set_project_mode('PMX')\nassert pmx.project_mode == 'PMX'")
    run("""
cfg = pmx.radioss.settings
assert cfg['source'] == 'bundled' and cfg['precision'] == 'SP', cfg
cfg = pmx.radioss.configure(precision='DP', mode='SMP', count=1)
assert cfg['executable'].endswith('starter_win64.exe'), cfg
external = pmx.radioss.configure(executable=cfg['executable'])
assert external['source'] == 'external'
cfg = pmx.radioss.configure(source='bundled', precision='SP', mode='MPI', count=2)
assert cfg['executable'].endswith('starter_win64_sp.exe') and cfg['count']==2, cfg
original = pmx.view.invert_zoom, pmx.view.shift_zoom
pmx.view.set_navigation(invert_zoom=not original[0], shift_zoom=not original[1])
assert pmx.view.invert_zoom != original[0] and pmx.view.shift_zoom != original[1]
pmx.view.set_navigation(*original)
pmx.model.materials.add('TestSteel', [pmx.create.plastic([[250,0,0],[300,0.1,0]], hardening="Combined", c_hard=0.65, rtcl=True, epscal=0.71)])
assert pmx.project_mode == 'PMXSH'
step = pmx.model.steps.add_dynamic('TestStep', open_radioss=True, output_intervals=8)
assert step.get_value('open_radioss') and step.get_value('solution_procedure') == 'ExplicitExplicit'
assert step.get_value('output_mode') == 'EqualIntervals'
assert step.get_value('target_step') == 0 and step.get_value('step_factor') == 0.9
step = pmx.model.steps.replace_dynamic('TestStep', output_time_interval=0.02, target_step=2e-6, step_factor=0.75)
assert step.get_value('output_mode') == 'TimeInterval' and step.get_value('output_time_interval') == 0.02
job = pmx.jobs.add('Shear', fem_solver='OpenRadioss', failure_material='S185', epscal=0.75,
                   idel=1, target_step=1e-5, step_factor=0.9, rigid_body='Rigid_Body-1',
                   components='FX,FY,MZ', history_name='Force1', deletion_time=False)
job = pmx.jobs.replace('Shear', epscal=0.8, idel=2)
assert job.epscal == 0.8 and job.idel == 2 and job.history_name == 'Force1' and not job.deletion_time
""")
    endpoint.failing_python("pmx.radioss.configure(precision='quad')")
    endpoint.failing_python("pmx.radioss.configure(count=0)")
    endpoint.failing_python("pmx.radioss.configure(source='external', precision='SP')")
    run("""
assert pmx.radioss.settings['precision']=='SP'
pmx.radioss.configure(precision='DP')
assert pmx.jobs['Shear'].executable.endswith('starter_win64.exe')
pmx.radioss.configure(precision='SP')
assert pmx.jobs['Shear'].executable.endswith('starter_win64_sp.exe')
""")
    for path, member in [("pmx.jobs['Shear']", "export_rad"), ("pmx.view", "set_navigation"),
                         ("pmx.radioss", "benchmark"), ("pmx.result_views", "duplicate"),
                         ("pmx.model.steps", "copy_items")]:
        api = endpoint.json_tool("describe_api", {"path": path})
        assert member in [x["name"] for x in api["members"]]
    endpoint.failing_python("pmx.jobs.replace('Shear', idel=9)")
    model = endpoint.json_tool("read_model")
    assert model["project_mode"] == "PMXSH"
    for item in ("TestSteel", "TestStep", "Shear"):
        assert any(item in line for line in model["pmx_blockers"]), model["pmx_blockers"]
    endpoint.failing_python("pmx.set_project_mode('PMX')")
    assert model["radioss"]["precision"] == "SP" and not model["result_views"]["views"]
    assert model["jobs"][0]["epscal"] == 0.8 and model["jobs"][0]["idel"] == 2
    assert model["rtcl_materials"]["TestSteel"]["epscal"] == 0.71
    assert model["steps_detail"][0]["open_radioss"]
    assert model["steps_detail"][0]["target_step"] == 2e-6 and model["steps_detail"][0]["step_factor"] == 0.75
    assert model["steps_detail"][0]["output_mode"] == "TimeInterval"
    journal = endpoint.json_tool("get_history", {"include_journal": True})["journal"]
    assert not journal["refusals"]
    run("pmx.jobs.remove(['Shear'])\npmx.model.steps.remove(['TestStep'])\npmx.model.materials.remove(['TestSteel'])")
    run(journal["source"])
    run("assert pmx.model.steps['TestStep'].get_value('open_radioss')")
    endpoint.failing_python("pmx.model.steps.replace_dynamic('TestStep', output_mode='Increments')")
    run("assert pmx.model.materials['TestSteel'].rtcl and pmx.model.materials['TestSteel'].epscal == 0.71")
    run("assert pmx.model.materials['TestSteel'].get_properties()[0].get_values()['c_hard'] == 0.65")
    for invalid in (0, 1, -0.2, 1.1):
        endpoint.failing_python(f"pmx.create.plastic([[250,0,0]], hardening='Combined', c_hard={invalid})")
    endpoint.failing_python("pmx.create.plastic([[250,0,0]], rtcl=True, epscal=0)")
    run("assert pmx.jobs['Shear'].epscal == 0.8 and pmx.model.steps['TestStep'].get_value('output_mode') == 'TimeInterval'")
    run("""
mild = pmx.model.materials.add_shear('MildSteel_RTCL')
assert mild.rtcl and mild.epscal == 0.8 and mild.property_count == 3
hard = pmx.model.materials.add_shear('HardenSteel')
assert not hard.rtcl and hard.property_count == 2
""")
    endpoint.failing_python("pmx.model.materials.add_shear('HardenSteel')")
    endpoint.failing_python("pmx.model.materials.add_shear('UnknownSteel')")
    test_project = Path(session.directory) / "Dynamic.pmxsh"
    run(f"pmx.save({str(test_project)!r})")
    run(f"pmx.open({str(test_project)!r}, discard_changes=True)")
    run("assert pmx.model.materials['MildSteel_RTCL'].epscal == 0.8 and pmx.model.materials['HardenSteel'].property_count == 2")
    run("s = pmx.model.steps['TestStep']\nassert s.get_value('open_radioss') and s.get_value('output_time_interval') == 0.02")
    run("assert s.get_value('target_step') == 2e-6 and s.get_value('step_factor') == 0.75")
    endpoint.failing_python("pmx.model.steps.replace_dynamic('TestStep', step_factor=1.1)")
    endpoint.failing_python("pmx.model.steps.replace_dynamic('TestStep', target_step=-1)")
    print("OpenRadioss step round trip, MCP settings, discovery, validation and journal replay passed.")

    fixture = ROOT / "ref/mrs15_ori/SHEAR_SIM.pmx"
    deck = Path(session.directory) / "Short_0000.rad"
    run(f"pmx.open({str(fixture)!r}, discard_changes=True)")
    run(f"assert pmx.project_mode == 'PMX'\npmx.save({str(plain.with_suffix(''))!r})")
    with plain.open("rb") as stream:
        assert stream.read(4) == b"PMX2"
    run(f"pmx.open({str(plain)!r}, discard_changes=True)")
    run("assert pmx.project_mode == 'PMX' and not list(pmx.pmx_blockers())")
    run(f"""
pmx.model.steps.replace_dynamic('Step-1', time_period=0.0002, output_intervals=3)
props = pmx.model.materials['S185'].get_properties()
for i, prop in enumerate(props):
    if prop.property_type == 'plastic':
        values = prop.get_values()
        props[i] = pmx.create.plastic(values['stress_strain'], hardening='Combined', c_hard=0.6, rtcl=True, epscal=0.78)
        assert props[i].get_values()['rtcl']
pmx.model.materials.replace('S185', properties=props)
job = pmx.jobs.add('Short', fem_solver='OpenRadioss', work_directory={session.directory!r},
                   target_step=1e-5, rigid_body='Rigid_Body-1',
                   components='FX,FY,MZ', number_of_cpus=4)
job.export_rad({str(deck)!r})
""")
    project = Path(session.directory) / "Shear test.pmxsh"
    original = project.with_suffix(".pmx")
    original.write_bytes(b"protected")
    endpoint.failing_python(f"pmx.save({str(original)!r})")
    assert original.read_bytes() == b"protected"
    run(f"pmx.save({str(project.with_suffix(''))!r})")
    with project.open("rb") as stream:
        header = stream.read(64)
    assert header[:8] == b"PMXO\x01\0\0\0" and header[8:40].startswith(b"PrePoMax v")
    assert header[56:62] == b"\x00\x00\x02\x00\x00\x00"
    legacy = project.with_name("Legacy.PMX")
    legacy.write_bytes(project.read_bytes())
    with legacy.open("r+b") as stream:
        stream.write(b"PMX2")
        stream.seek(56)
        stream.write(bytes(8))
    run(f"pmx.open({str(legacy)!r}, discard_changes=True)")
    endpoint.failing_python(f"pmx.save({str(legacy)!r})")
    run(f"pmx.open({str(project)!r}, discard_changes=True)")
    run("assert pmx.model.materials['S185'].rtcl and pmx.model.materials['S185'].epscal == 0.78")
    run(f"pmx.save({str(project)!r})")
    run("job = pmx.jobs['Short']")
    print("PMXSH save, reopen, overwrite and legacy PMX protection passed.")
    assert float(deck.read_text().split("/FAIL/RTCL/")[1].split()[1]) == 0.78
    assert "/ANIM/DT" in deck.with_name("Short_0001.rad").read_text()
    endpoint.failing_python(f"job.export_rad({str(deck)!r})")
    output = project.parent / "Shear test-Short_output"
    output.mkdir()
    (output / "ShortA999").touch()
    (output / "notes.txt").write_text("keep")
    endpoint.json_tool("run_job", {"name": "Short"})
    for _ in range(180):
        job = endpoint.json_tool("get_job", {"name": "Short"})["value"]
        if job["status"] not in ("Running", "InQueue", "None"):
            break
        time.sleep(0.5)
    assert job["status"] == "OK" and job["fem_solver"] == "OpenRadioss", job
    assert Path(job["radioss_directory"]) == output, job
    assert not (output / "ShortA999").exists()
    assert (output / "notes.txt").read_text() == "keep"
    assert (Path(job["radioss_directory"]) / "Short_0001.out").is_file()
    listing = (Path(job["radioss_directory"]) / "Short_0000.out").read_text(errors="replace")
    factor = float(listing.split("ISO-KINEMATIC HARDENING FACTOR")[1].split("=")[1].split()[0])
    assert math.isclose(factor, 0.6, rel_tol=1e-6), factor
    print("MCP RAD export, overwrite protection, Starter and Engine passed.")
    run("""
pmx.jobs.open_results('Short')
v=pmx.result_views
original=v.list()['active']
assert original and pmx.results.get_names(), v.list()
assert v.duplicate('test')['active'].endswith('-test')
assert v.rename('second')['active'].endswith('-second')
assert not v.synchronize_time(False)['sync_time']
pmx.view.set_result_increment(1,1)
assert v.select(original)['active']==original
""")
    model = endpoint.json_tool("read_model")
    state = model["result_views"]
    assert len(state["views"][state["file"]]) == 2
    endpoint.failing_python("v.rename('second')")
    run("v.delete()\nassert v.synchronize_time(True)['sync_time']")
    endpoint.failing_python("v.delete()")
    frame = Path(job["radioss_directory"]) / "ShortA001"
    run(f"pmx.results.open({str(frame)!r})\ns=v.list()\nassert s['views'][s['file']][s['active']]['increment']==1,s")
    print("MCP job results, direct frames and result views passed.")
    run("""
pmx.view.current = 'femodel'
bcs = list(pmx.model.steps['Step-1'].bcs.get_names())
assert len(bcs) >= 2, bcs
pmx.model.steps.add_dynamic('Speed', open_radioss=True, copy_bcs_and_loads=False,
    time_period=0.001, target_step=1e-5, output_intervals=3)
copied = pmx.model.steps.copy_items('Step-1','Speed','boundary_conditions',bcs)
assert list(copied)==bcs
pmx.model.steps.deactivate(['Step-1'])
""")
    endpoint.failing_python("pmx.radioss.benchmark('Short', plans='2x2')")
    run("""
t = pmx.radioss.benchmark('Short', plans='1,2x1')
assert t['precision']=='SP' and t['samples']['2x1']['mode']=='MPI'
assert pmx.radioss.apply_benchmark('2x1', job='Short')['estimated_seconds']>0
assert t['samples']['1']['cycles']>0,t
assert pmx.radioss.apply_benchmark('1', job='Short')['estimated_seconds']>0
assert pmx.radioss.estimate('Short')['estimated_seconds']>0
""")
    endpoint.failing_python("pmx.radioss.apply_benchmark('2', job='Short')")
    run("assert pmx.radioss.settings['mode']=='SMP' and pmx.radioss.settings['count']==1")
    print("MCP step copies, benchmark, apply and estimate passed.")


def main():
    build = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / "PrePoMax/bin/x64/Debug"
    with tempfile.TemporaryDirectory() as temp:
        path = Path(temp) / "settings.json"
        settings = json.loads((build / "settings.json").read_text(encoding="utf-8-sig"))
        settings.setdefault("Automation", {}).update(accessToken=secrets.token_urlsafe(32), isReadOnly=False)
        settings.setdefault("General", {})["openLastFile"] = False
        settings.setdefault("Solver", {}).update(radiossSource=1, radiossDoublePrecision=False)
        path.write_text(json.dumps(settings), encoding="utf-8")
        session = ChildSession(executable=str(build / "PrePoMax.com"), settings=path)
        try:
            exercise(session)
        finally:
            session.close()


if __name__ == "__main__":
    main()

