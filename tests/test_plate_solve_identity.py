"""Exercise the actual embedded Python helper without starting the desktop UI."""
import io
from pathlib import Path
import re
import sys
from types import ModuleType

import pytest


def run_helper(monkeypatch, tmp_path, solver, module):
    """Run the helper with module in place of EXOTIC's plate_solution, and return what it prints."""
    source = (Path(__file__).resolve().parents[1] / "Services" / "PlateSolveService.cs").read_text(encoding="utf-8-sig")
    script = re.search(r'private const string PythonScript = """\r?\n(.*?)\r?\n""";', source, re.DOTALL).group(1)
    api = ModuleType("exotic.api")
    api.plate_solution = module
    package = ModuleType("exotic")
    package.api = api
    for name, value in (("exotic", package), ("exotic.api", api), ("exotic.api.plate_solution", module)):
        monkeypatch.setitem(sys.modules, name, value)
    monkeypatch.setattr(sys, "argv", ["helper.py", solver, "image.fits", str(tmp_path), "123.4", "-25.6", "1.25", "9.8.7"])
    stdout = io.StringIO()
    monkeypatch.setattr(sys, "stdout", stdout)
    monkeypatch.setattr(sys, "stderr", io.StringIO())
    exec(compile(script, "TransitLab online plate-solve helper", "exec"), {})
    return stdout.getvalue().strip()


@pytest.mark.parametrize("solver", ["nextastro", "astrometrynet"])
def test_online_solver_helper_preserves_hints_and_identifies_transitlab(tmp_path, monkeypatch, solver):
    calls = []
    result = tmp_path / "solved.wcs.fits"
    result.write_bytes(b"test-result")

    class Solver:
        def __init__(self, **kwargs):
            calls.append(kwargs)

        def plate_solution(self):
            return result

    module = ModuleType("exotic.api.plate_solution")
    module.NextAstroPlateSolution = Solver
    module.PlateSolution = Solver

    assert run_helper(monkeypatch, tmp_path, solver, module) == str(result)
    assert calls[0]["file"] == "image.fits"
    if solver == "nextastro":
        assert calls[0]["client_name"] == "transitlab"
        assert calls[0]["client_api_key"] == "nextastro-transitlab-astrometry-v1"
        assert calls[0]["software_name"] == "TransitLab/9.8.7"
        assert calls[0]["origin"] == "transitlab"
        assert calls[0]["ra"] == 123.4
        assert calls[0]["dec"] == -25.6
        assert calls[0]["pixel_scale"] == 1.25
    else:
        assert calls[0] == {"file": "image.fits", "directory": str(tmp_path)}


@pytest.mark.parametrize("step, expected", [
    ("Source extraction for NextAstro astrometry server", "FAILED: no stars were found in this frame."),
    ("NextAstro solve status", "FAILED: plate solver returned no file (NextAstro solve status)"),
    (None, "FAILED: plate solver returned no file"),            # EXOTIC 4.3.1 keeps no reason
])
def test_a_failed_solve_says_why_when_exotic_knows(tmp_path, monkeypatch, step, expected):
    class Solver:
        def __init__(self, **kwargs):
            if step is not None:
                self.last_error_type = step

        def plate_solution(self):
            return False

    module = ModuleType("exotic.api.plate_solution")
    module.NextAstroPlateSolution = Solver

    printed = run_helper(monkeypatch, tmp_path, "nextastro", module)
    assert printed.startswith(expected) if "stars" in expected else printed == expected


def test_nextastro_solution_is_saved_when_the_reply_lists_the_image_size_after_wcsaxes(tmp_path, monkeypatch):
    fits = pytest.importorskip("astropy.io.fits")
    np = pytest.importorskip("numpy")
    result = tmp_path / "wcs.fits"

    class Solver:
        """Saves the reply the way EXOTIC 4.3.2 does; its order is that of NextAstro's replies in December 2026."""
        def __init__(self, **kwargs):
            pass

        def plate_solution(self):
            reply = {"WCSAXES": 2, "NAXIS1": 4, "NAXIS2": 3, "CTYPE1": "RA---TAN", "CTYPE2": "DEC--TAN", "CRVAL1": 123.4, "CRVAL2": -25.6}
            fits.PrimaryHDU(data=np.zeros((3, 4)), header=module.Header(reply)).writeto(result)
            return result

    module = ModuleType("exotic.api.plate_solution")
    module.NextAstroPlateSolution = Solver
    module.Header = fits.Header

    assert run_helper(monkeypatch, tmp_path, "nextastro", module) == str(result)
    header = fits.getheader(result)
    assert (header["NAXIS1"], header["NAXIS2"], header["CRVAL1"]) == (4, 3, 123.4)
