"""Check both platform versions before building and select the release channel."""
import os
from pathlib import Path
import plistlib
import re
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[2]


def app_version():
    mac = plistlib.loads((ROOT / "platforms/macos/Info.plist").read_bytes())
    version = mac["CFBundleShortVersionString"]
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version):
        raise SystemExit("Expected a version like 4.1.0 in Info.plist")

    windows = ROOT / "platforms/windows/src"
    program = (windows / "Program.cs").read_text(encoding="utf-8-sig")
    manifest = ElementTree.parse(windows / "app.manifest")
    versions = [manifest.find("{urn:schemas-microsoft-com:asm.v1}assemblyIdentity").get("version")]
    for key in ("AssemblyVersion", "AssemblyFileVersion"):
        match = re.search(r'^\s*\[assembly:\s*' + key + r'\("([^"]+)"\)\]', program, re.MULTILINE)
        versions.append(match.group(1) if match else None)
    if any(value != version + ".0" for value in versions):
        raise SystemExit(f"Windows versions {versions} must match macOS {version}.")
    return version


def channel(event, ref, version, publish, previews):
    if event == "push" and ref.startswith("refs/tags/"):
        if ref != f"refs/tags/v{version}":
            raise SystemExit(f"The release tag must be v{version}.")
        return "stable"
    if event == "workflow_dispatch" and publish:
        if ref != "refs/heads/main":
            raise SystemExit("Select main to publish a release.")
        return "stable"
    if event == "push" and ref == "refs/heads/main" and previews:
        return "preview"
    return "build"


if __name__ == "__main__":
    version = app_version()
    selected = channel(
        os.getenv("GITHUB_EVENT_NAME"), os.getenv("GITHUB_REF", ""), version,
        os.getenv("PUBLISH") == "true", os.getenv("PUBLISH_PREVIEWS") == "true",
    )
    print(f"version={version}")
    print(f"channel={selected}")
