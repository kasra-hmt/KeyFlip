"""Exercise setup without touching the user's desktop or persistent settings."""
import os
from pathlib import Path
import sys
import unittest
from unittest.mock import patch

os.environ["GSETTINGS_BACKEND"] = "memory"
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import setup_session as setup


class SessionTests(unittest.TestCase):
    def setUp(self):
        self.interface = setup.settings(setup.INTERFACE)
        self.shell = setup.settings(setup.SHELL)
        if not (self.shell and self.interface):
            self.skipTest("GNOME settings schemas are required")
        self.interface.set_boolean("toolkit-accessibility", False)
        self.shell.set_strv("enabled-extensions", ["keep-enabled"])
        self.shell.set_strv("disabled-extensions", [setup.UUID, "keep-disabled"])
        self.shell.set_boolean("disable-user-extensions", False)

    def test_setup_idempotent(self):
        self.shell.set_boolean("disable-user-extensions", True)
        for _ in range(2):
            setup.configure(self.interface, self.shell)
        self.assertEqual(self.shell.get_strv("enabled-extensions"), ["keep-enabled", setup.UUID])
        self.assertEqual(self.shell.get_strv("disabled-extensions"), ["keep-disabled"])
        self.assertTrue(self.shell.get_boolean("disable-user-extensions"))
        self.assertTrue(self.interface.get_boolean("toolkit-accessibility"))

    def report(self, apply, loaded, session="wayland"):
        status = {}
        ext = Path(__file__).resolve().parents[1] / "gnome"
        with patch.object(setup, "EXT_PATH", ext), patch.object(setup, "extension", return_value=loaded), \
                patch.object(setup, "accessibility", return_value=True), \
                patch.object(setup.subprocess, "run") as process, \
                patch.object(setup.shutil, "which", return_value=setup.APP), \
                patch.dict(os.environ, {"DBUS_SESSION_BUS_ADDRESS": "test-only"}):
            process.return_value.returncode = 0
            setup.diagnose(session, True, apply, lambda label, ok, msg: status.update({label: ok}))
            self.assertEqual(process.call_args.args[0], [setup.APP, "--self-check"])
        return status

    def test_read_only(self):
        status = self.report(False, {})
        self.assertFalse(status["KeyFlip enabled"])
        self.assertFalse(status["KeyFlip active"])
        self.assertFalse(self.interface.get_boolean("toolkit-accessibility"))

    def test_pending_login_and_upgrade(self):
        status = self.report(True, {})
        self.assertTrue(status["KeyFlip enabled"])
        self.assertFalse(status["KeyFlip active"])
        status = self.report(True, {"state": 1, "version": 3})
        self.assertFalse(status["Extension version"])
        status = self.report(False, {"state": 1, "version": 4})
        self.assertTrue(status["Extension version"])
        self.assertTrue(status["KeyFlip active"])

    def test_x11_leaves_shell_alone(self):
        self.assertTrue(self.report(True, {}, "x11")["X11"])
        self.assertEqual(self.shell.get_strv("enabled-extensions"), ["keep-enabled"])

    def test_refuse_headless_setup(self):
        with patch.dict(os.environ, {}, clear=True), self.assertRaises(RuntimeError):
            setup.diagnose("wayland", True, True, None)
        self.assertFalse(self.interface.get_boolean("toolkit-accessibility"))


if __name__ == "__main__":
    unittest.main()
