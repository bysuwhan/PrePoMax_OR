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
step = pmx.model.steps.add_dynamic('TestStep', solution_procedure='ExplicitExplicit', output_intervals=8)
assert step.get_value('output_mode') == 'EqualIntervals'
step = pmx.model.steps.replace_dynamic('TestStep', output_time_interval=0.02)
assert step.get_value('output_mode') == 'TimeInterval' and step.get_value('output_time_interval') == 0.02
job = pmx.jobs.add('Shear', fem_solver='OpenRadioss', failure_material='S185', epscal=0.75,
                   idel=1, target_step=1e-5, step_factor=0.9, rigid_body='Rigid_Body-1',
                   components='FX,FY,MZ', history_interval=0.0001, history_name='Force1', deletion_time=False)
job = pmx.jobs.replace('Shear', epscal=0.8, idel=2)
assert job.epscal == 0.8 and job.idel == 2 and job.history_name == 'Force1' and not job.deletion_time
""")
    for path, member in [("pmx.jobs['Shear']", "export_rad"), ("pmx.view", "set_navigation")]:
        api = endpoint.json_tool("describe_api", {"path": path})
        assert member in [x["name"] for x in api["members"]]
    endpoint.failing_python("pmx.jobs.replace('Shear', idel=9)")
    model = endpoint.json_tool("read_model")
    assert model["jobs"][0]["epscal"] == 0.8 and model["jobs"][0]["idel"] == 2
    assert model["steps_detail"][0]["output_mode"] == "TimeInterval"
    journal = endpoint.json_tool("get_history", {"include_journal": True})["journal"]
    assert not journal["refusals"]
    run("pmx.jobs.remove(['Shear'])\npmx.model.steps.remove(['TestStep'])")
    run(journal["source"])
    run("assert pmx.jobs['Shear'].epscal == 0.8 and pmx.model.steps['TestStep'].get_value('output_mode') == 'TimeInterval'")
    print("MCP settings, discovery, validation and journal replay passed.")

    fixture = ROOT / "ref/mrs15_ori/SHEAR_SIM.pmx"
    deck = Path(session.directory) / "Short_0000.rad"
    run(f"pmx.open({str(fixture)!r}, discard_changes=True)")
    run(f"""
pmx.model.steps.replace_dynamic('Step-1', time_period=0.0002, output_intervals=3)
job = pmx.jobs.add('Short', fem_solver='OpenRadioss', work_directory={session.directory!r},
                   failure_material='S185', target_step=1e-5, rigid_body='Rigid_Body-1',
                   history_interval=0.0001, components='FX,FY,MZ', number_of_cpus=4)
job.export_rad({str(deck)!r})
""")
    assert "/FAIL/RTCL/" in deck.read_text()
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

