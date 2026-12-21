"""On-demand GitHub updates for KeyFlip on Linux."""
from dataclasses import dataclass
import hashlib
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import tempfile
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler, Request

VERSION = "1.5.0"
REPO = "kasra-hmt/KeyFlip"
ROOT = Path(__file__).resolve().parent
DEBIAN = ROOT == Path("/usr/share/keyflip")
MAX_BYTES = 32 * 1024 * 1024
FILES = ("editor.py", "window.py", "keyflip_core.py", "x11keys.py", "x11paste.py",
         "extra-fa.txt", "extra-en.txt", "data/en.txt", "data/fa.txt", "data/ATTRIBUTION.txt",
         "README.md", "KeyFlip-Sample.txt", "KeyFlip-GNOME.zip", "updates.py", "keyflip.py", "keyflip")


class UpdateError(Exception):
    pass


def trusted(url):
    parsed = urlsplit(url)
    return parsed.scheme == "https" and parsed.netloc in {
        "api.github.com", "github.com", "release-assets.githubusercontent.com",
        "objects.githubusercontent.com"}


class GitHubOnly(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not trusted(newurl):
            raise UpdateError("نشانی دریافت فایل تأیید نشد.")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url, limit):
    if not trusted(url):
        raise UpdateError("نشانی GitHub معتبر نیست.")
    req = Request(url, headers={"User-Agent": "KeyFlip-Linux/" + VERSION, "Cache-Control": "no-cache"})
    with build_opener(GitHubOnly()).open(req, timeout=20) as response:
        data = response.read(limit+1)
        if response.status != 200 or len(data) > limit:
            raise UpdateError("دریافت فایل از GitHub کامل نشد.")
        return data


def number(version):
    return tuple(map(int, version.split(".")))


@dataclass(frozen=True)
class Release:
    version: str
    name: str
    size: int
    digest: str

    def verify(self, data):
        if len(data) != self.size or self.digest != "sha256:"+hashlib.sha256(data).hexdigest():
            raise UpdateError("اندازه یا هش فایل تأیید نشد. نصب متوقف شد.")

    def download(self):
        url = f"https://github.com/{REPO}/releases/download/v{self.version}/{self.name}?download=1"
        data = fetch(url, self.size)
        self.verify(data)
        return data


def choose(releases, deb, current=VERSION):
    if not isinstance(releases, list):
        raise UpdateError("پاسخ GitHub معتبر نیست.")
    best = None
    for row in releases:
        tag = row.get("tag_name", "")
        if (row.get("draft") is not False or row.get("prerelease") is not False
                or not re.fullmatch(r"v[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}", tag)):
            continue
        version = tag[1:]
        if number(version) <= number(best.version if best else current):
            continue
        name = f"keyflip_{version}-1_all.deb" if deb else f"KeyFlip-Linux-{version}.tar.gz"
        for asset in row["assets"]:
            if asset.get("name") == name and asset.get("state") == "uploaded":
                best = Release(version, name, asset.get("size"), asset.get("digest"))
                break
    if best and (type(best.size) is not int or not 0 < best.size <= MAX_BYTES or
                 not re.fullmatch(r"sha256:[a-f0-9]{64}", best.digest or "")):
        raise UpdateError("اطلاعات تأیید فایل در انتشار تازه کامل نیست.")
    return best


def latest():
    url = f"https://api.github.com/repos/{REPO}/releases?per_page=100"
    return choose(json.loads(fetch(url, 4*1024*1024)), DEBIAN)


def unpack(data, version, stage):
    prefix = f"KeyFlip-Linux-{version}"
    expected = set(FILES)
    total = 0
    (stage/"data").mkdir()
    with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
        for entry in archive:
            if entry.isdir() and entry.name in (prefix, prefix+"/data"):
                continue
            name = entry.name.removeprefix(prefix+"/")
            total += entry.size
            if (entry.name != prefix+"/"+name or name not in expected or not entry.isfile()
                    or entry.size < 0 or total > 64*1024*1024):
                raise UpdateError("محتوای بستهٔ لینوکس معتبر نیست.")
            expected.remove(name)
            dest = stage/name
            with archive.extractfile(entry) as source, dest.open("xb") as out:
                shutil.copyfileobj(source, out)
            dest.chmod(0o755 if name == "keyflip" else 0o644)
    if expected:
        raise UpdateError("بستهٔ لینوکس ناقص است.")


def replace_files(root, stage, check):
    # Keep unrelated user files and the path used by desktop shortcuts.
    if (root/"data").is_symlink() or not (root/"data").is_dir():
        raise UpdateError("پوشهٔ داده‌های برنامه معتبر نیست.")
    for name in FILES:
        path = root/name
        if path.is_symlink() or (path.exists() and not path.is_file()):
            raise UpdateError("ساختار پوشهٔ نصب با نسخهٔ قابل‌حمل سازگار نیست.")
    previous = stage/"previous"
    (previous/"data").mkdir(parents=True)
    changed = []
    try:
        for name in FILES:
            dest = root/name
            if dest.exists():
                shutil.copy2(dest, previous/name)
            os.replace(stage/name, dest)
            changed.append(name)
        check(root)
    except Exception:
        for name in reversed(changed):
            backup = previous/name
            if backup.exists():
                os.replace(backup, root/name)
            else:
                (root/name).unlink()
        raise


def check_app(directory, version):
    launcher = directory/"keyflip"
    result = subprocess.run([launcher, "--version"], check=True, stdout=subprocess.PIPE,
                            timeout=10, text=True, encoding="utf-8")
    if result.stdout.strip() != f"KeyFlip {version} • Linux":
        raise UpdateError("شمارهٔ نسخهٔ برنامه تأیید نشد.")
    subprocess.run([launcher, "--self-check"], check=True, timeout=15)


def portable(root, release, data):
    release.verify(data)
    if not (root/"KeyFlip-GNOME.zip").is_file() or not (root/"keyflip").is_file():
        raise UpdateError("در پوشهٔ کد منبع نصب نمی‌شود. از بستهٔ قابل‌حمل استفاده کن.")
    with tempfile.TemporaryDirectory(dir=root, prefix=".keyflip-") as work:
        stage = Path(work)
        unpack(data, release.version, stage)
        check_app(stage, release.version)
        replace_files(root, stage, lambda path: check_app(path, release.version))


def check_package(path, version):
    for key, expected in (("Package", "keyflip"), ("Version", version+"-1"), ("Architecture", "all")):
        result = subprocess.run(["/usr/bin/dpkg-deb", "--field", path, key], check=True,
                                stdout=subprocess.PIPE, timeout=15, text=True)
        if result.stdout.strip() != expected:
            raise UpdateError("مشخصات بستهٔ دبیان با انتشار GitHub یکسان نیست.")


def debian(release, data):
    release.verify(data)
    with tempfile.TemporaryDirectory(prefix="keyflip-") as work:
        path = Path(work)/release.name
        path.write_bytes(data)
        check_package(path, release.version)
        # Authentication belongs to the system agent. Do not collect credentials.
        if not Path("/usr/bin/pkexec").is_file():
            raise UpdateError("ابزار pkexec در دسترس نیست. بستهٔ دبیان را از GitHub با مدیر بسته نصب کن.")
        result = subprocess.run(["/usr/bin/pkexec", "/usr/bin/apt-get", "--no-remove",
                                 "-y", "install", str(path)], cwd="/", stdin=subprocess.DEVNULL)
        if result.returncode:
            raise UpdateError("نصب بسته لغو شد یا مدیر بسته نتوانست به‌روزرسانی را انجام دهد.")
        check_app(Path("/usr/bin"), release.version)
