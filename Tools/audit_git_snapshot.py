"""Check a Git index for credentials and oversized files; never print credential values."""
from pathlib import Path
import json
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
PRIVATE_PATHS = {
    "Assets/Resources/UOSSettings.asset", "Assets/Resources/UOSSettings.asset.meta",
    "Assets/Editor/UOSEnvironments.asset", "Assets/Editor/UOSEnvironments.asset.meta",
    "Assets/Resources/LocalUosEncryptionKey.txt", "Assets/Resources/LocalUosEncryptionKey.txt.meta",
    "Assets/Resources/VuforiaConfiguration.asset", "Assets/Resources/VuforiaConfiguration.asset.meta",
}
TEXT_EXTENSIONS = {".cs", ".asset", ".json", ".xml", ".yaml", ".yml", ".md", ".txt", ".py", ".shader", ".unity"}
SENSITIVE_NAMES = r"(?:[A-Za-z_][A-Za-z0-9_]*?)?(?:app(?:service)?secret|clientsecret|secretkey|privatekey|apikey|licensekey|keystorepass|keyaliaspass|access_token|refresh_token)"
LITERAL = re.compile(rf'''(?im)["']?\b{SENSITIVE_NAMES}\b["']?\s*[:=]\s*["']([^"'\r\n]+)["']''')
YAML_VALUE = re.compile(rf"(?im)^\s*{SENSITIVE_NAMES}\s*:\s*([^\s\r\n]+)")


def known_local_values():
    values = set()
    key = ROOT / "Assets/Resources/LocalUosEncryptionKey.txt"
    if key.exists():
        values.add(key.read_text(encoding="utf-8-sig").strip())
    for name in ("Assets/Resources/UOSSettings.asset", "Assets/Editor/UOSEnvironments.asset", "Assets/Resources/VuforiaConfiguration.asset"):
        path = ROOT / name
        if path.exists():
            content = path.read_text(encoding="utf-8-sig")
            values.update(match.group(1).strip('"\'') for match in YAML_VALUE.finditer(content))
    signing = ROOT / ".local-secrets/build-signing.env"
    if signing.exists():
        for line in signing.read_text(encoding="utf-8-sig").splitlines():
            if "PASSWORD=" in line:
                values.add(line.split("=", 1)[1])
    return [value.encode() for value in values if len(value) >= 8]


def main():
    output = subprocess.check_output(["git", "ls-files", "--stage", "-z"], cwd=ROOT)
    entries = []
    for row in output.split(b"\0"):
        if not row:
            continue
        metadata, path = row.split(b"\t", 1)
        mode, oid, stage = metadata.decode().split()
        if stage != "0":
            raise RuntimeError("Unmerged index entry found.")
        entries.append((oid, path.decode("utf-8")))
    local_values = known_local_values()
    findings = []
    process = subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT, stdin=subprocess.PIPE, stdout=subprocess.PIPE)
    try:
        for oid, path in entries:
            process.stdin.write((oid + "\n").encode()); process.stdin.flush()
            header = process.stdout.readline().decode().split()
            size = int(header[2])
            data = process.stdout.read(size); process.stdout.read(1)
            suffix = Path(path).suffix.lower()
            if path in PRIVATE_PATHS or path.startswith(".local-secrets/") or suffix in {".keystore", ".jks", ".p12", ".pfx", ".pem", ".key", ".apk", ".aab"}:
                findings.append((path, "private/generated file in snapshot"))
            if size > 100 * 1024 * 1024:
                findings.append((path, "file exceeds GitHub's 100 MiB limit"))
            if suffix not in TEXT_EXTENSIONS and not path.endswith(".env.example"):
                continue
            if any(value in data for value in local_values):
                findings.append((path, "known local credential value in snapshot"))
            text = data.decode("utf-8", errors="replace")
            if re.search(r"-----BEGIN (?:RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----", text):
                findings.append((path, "private key material"))
            for match in LITERAL.finditer(text):
                value = match.group(1)
                if len(value) >= 12 and not value.startswith(("YOUR_", "REPLACE_", "<")):
                    findings.append((path, "credential-like literal at line " + str(text.count("\n", 0, match.start()) + 1)))
            for match in YAML_VALUE.finditer(text):
                value = match.group(1).strip('"\'')
                if len(value) >= 12 and not value.startswith(("YOUR_", "REPLACE_", "<")):
                    findings.append((path, "credential-like configuration at line " + str(text.count("\n", 0, match.start()) + 1)))
        process.stdin.close(); process.wait()
    finally:
        if process.poll() is None:
            process.terminate()
    for path, reason in findings:
        print(json.dumps({"path": path, "reason": reason}, ensure_ascii=True))
    if findings:
        print(f"Snapshot audit failed: {len(findings)} finding(s); no values printed.")
        return 1
    print(f"Snapshot audit passed: {len(entries)} files, no known credentials, no oversized files.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
