import hashlib
import io
from pathlib import Path
import sys
import tarfile
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import updates


def release(version, deb=False, data=b"fixture"):
    name = f"keyflip_{version}-1_all.deb" if deb else f"KeyFlip-Linux-{version}.tar.gz"
    return dict(tag_name="v"+version, draft=False, prerelease=False, assets=[
        dict(name=name, state="uploaded", size=len(data),
             digest="sha256:"+hashlib.sha256(data).hexdigest())])


class UpdateTests(unittest.TestCase):
    def test_platform_version_and_channel(self):
        items = [release("1.9.9"), release("1.10.0"), release("2.0.0", True),
                 dict(release("3.0.0"), draft=True), dict(release("4.0.0"), prerelease=True),
                 release("5.0.0-rc"), dict(release("6.0.0"), assets=[dict(name="KeyFlip.exe")])]
        self.assertEqual(updates.choose(items, False).version, "1.10.0")
        self.assertEqual(updates.choose(items, True).version, "2.0.0")
        self.assertIsNone(updates.choose([release("1.0.0"), release(updates.VERSION)], False))

    def test_download_verification(self):
        candidate = updates.choose([release("8.0.0")], False)
        candidate.verify(b"fixture")
        for content in [b"fixturE", b"fixture+", b""]:
            with self.assertRaises(updates.UpdateError):
                candidate.verify(content)
        item = release("8.0.0")
        del item["assets"][0]["digest"]
        with self.assertRaises(updates.UpdateError):
            updates.choose([item], False)

    def test_https_redirect_hosts(self):
        self.assertTrue(updates.trusted("https://release-assets.githubusercontent.com/download"))
        for url in ["http://github.com/x", "https://github.com.example.net/",
                    "file:///tmp/archive", "https://example.net:443/"]:
            self.assertFalse(updates.trusted(url))

    def test_bad_tar_member_rejected(self):
        for name, kind in [("../outside", tarfile.REGTYPE), ("keyflip", tarfile.SYMTYPE),
                           ("data/en.txt", tarfile.LNKTYPE), ("extra.py", tarfile.REGTYPE)]:
            data = io.BytesIO()
            with tarfile.open(fileobj=data, mode="w:gz") as archive:
                member = tarfile.TarInfo("KeyFlip-Linux-8.0.0/"+name)
                member.type = kind
                member.linkname = "/tmp/outside"
                archive.addfile(member)
            with tempfile.TemporaryDirectory() as work:
                stage = Path(work)/"stage"
                stage.mkdir()
                with self.assertRaises(updates.UpdateError):
                    updates.unpack(data.getvalue(), "8.0.0", stage)
                self.assertFalse((Path(work)/"outside").exists())

    def test_rollback_on_failed_preflight(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)/"app"
            stage = Path(work)/"incoming"
            for folder, text in [(root, "old"), (stage, "new")]:
                folder.mkdir()
                for name in updates.FILES:
                    path = folder/name
                    path.parent.mkdir(exist_ok=True)
                    path.write_text(text)
            (root/"mine.txt").write_text("private")
            def reject(path):
                self.assertEqual((path/"keyflip.py").read_text(), "new")
                raise updates.UpdateError("simulated failure")
            with self.assertRaises(updates.UpdateError):
                updates.replace_files(root, stage, reject)
            self.assertTrue(all((root/name).read_text()=="old" for name in updates.FILES))
            self.assertEqual((root/"mine.txt").read_text(), "private")


if __name__ == "__main__":
    unittest.main()
