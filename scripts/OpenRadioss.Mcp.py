"""Run with uv run scripts/OpenRadioss.Mcp.py after the x64 Debug build and Prepare-PythonRuntime.ps1."""
import json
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
        result = endpoint.python(source)
        assert not result.get("failed") and not result.get("running"), result

    run("""
original = pmx.view.invert_zoom, pmx.view.shift_zoom
pmx.view.set_navigation(invert_zoom=not original[0], shift_zoom=not original[1])
assert pmx.view.invert_zoom != original[0] and pmx.view.shift_zoom != original[1]
pmx.view.set_navigation(*original)
pmx.model.materials.add('TestSteel', [pmx.create.plastic([[250,0,0],[300,0.1,0]], hardening="Combined", c_hard=0.65, rtcl=True, epscal=0.71)])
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
    for path, member in [("pmx.jobs['Shear']", "export_rad"), ("pmx.view", "set_navigation")]:
        api = endpoint.json_tool("describe_api", {"path": path})
        assert member in [x["name"] for x in api["members"]]
    endpoint.failing_python("pmx.jobs.replace('Shear', idel=9)")
    model = endpoint.json_tool("read_model")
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
    test_project = Path(session.directory) / "Dynamic.pmxor"
    run(f"pmx.save({str(test_project)!r})")
    run(f"pmx.open({str(test_project)!r}, discard_changes=True)")
    run("s = pmx.model.steps['TestStep']\nassert s.get_value('open_radioss') and s.get_value('output_time_interval') == 0.02")
    run("assert s.get_value('target_step') == 2e-6 and s.get_value('step_factor') == 0.75")
    endpoint.failing_python("pmx.model.steps.replace_dynamic('TestStep', step_factor=1.1)")
    endpoint.failing_python("pmx.model.steps.replace_dynamic('TestStep', target_step=-1)")
    print("OpenRadioss step round trip, MCP settings, discovery, validation and journal replay passed.")

    fixture = ROOT / "ref/mrs15_ori/SHEAR_SIM.pmx"
    deck = Path(session.directory) / "Short_0000.rad"
    run(f"pmx.open({str(fixture)!r}, discard_changes=True)")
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
    project = Path(session.directory) / "Shear test.pmxor"
    original = project.with_suffix(".pmx")
    original.write_bytes(b"protected")
    endpoint.failing_python(f"pmx.save({str(original)!r})")
    assert original.read_bytes() == b"protected"
    run(f"pmx.save({str(project.with_suffix(''))!r})")
    with project.open("rb") as stream:
        header = stream.read(64)
    assert header[:8] == b"PMXO\x01\0\0\0" and header[8:40].startswith(b"PrePoMax v")
    assert header[56:62] == b"\x00\x00\x01\x00\x00\x00"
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
    print("PMXOR save, reopen, overwrite and legacy PMX protection passed.")
    assert float(deck.read_text().split("/FAIL/RTCL/")[1].split()[1]) == 0.78
    assert "/ANIM/DT" in deck.with_name("Short_0001.rad").read_text()
    endpoint.failing_python(f"job.export_rad({str(deck)!r})")
    endpoint.json_tool("run_job", {"name": "Short"})
    for _ in range(180):
        job = endpoint.json_tool("get_job", {"name": "Short"})["value"]
        if job["status"] not in ("Running", "InQueue", "None"):
            break
        time.sleep(0.5)
    assert job["status"] == "OK" and job["fem_solver"] == "OpenRadioss", job
    assert (Path(job["radioss_directory"]) / "Short_0001.out").is_file()
    listing = (Path(job["radioss_directory"]) / "Short_0000.out").read_text(errors="replace")
    assert float(listing.split("ISO-KINEMATIC HARDENING FACTOR")[1].split("=")[1].split()[0]) == 0.6
    print("MCP RAD export, overwrite protection, Starter and Engine passed.")


def main():
    build = ROOT / "PrePoMax/bin/x64/Debug"
    with tempfile.TemporaryDirectory() as temp:
        path = Path(temp) / "settings.json"
        settings = json.loads((build / "settings.json").read_text(encoding="utf-8-sig"))
        settings["Automation"].update(accessToken=secrets.token_urlsafe(32), isReadOnly=False)
        settings["General"]["openLastFile"] = False
        path.write_text(json.dumps(settings), encoding="utf-8")
        session = ChildSession(executable=str(build / "PrePoMax.com"), settings=path)
        try:
            exercise(session)
        finally:
            session.close()


if __name__ == "__main__":
    main()

