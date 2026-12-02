"""Prepare ignored local credentials without printing their values or changing SDK settings."""
from pathlib import Path
import re
import secrets

ROOT = Path(__file__).resolve().parents[1]
PRIVATE = ROOT / ".local-secrets"
KEY = ROOT / "Assets/Resources/LocalUosEncryptionKey.txt"


def main():
    PRIVATE.mkdir(exist_ok=True)
    if not KEY.exists():
        legacy = PRIVATE / "EncryptKey.original.cs"
        if legacy.exists():
            match = re.search(r'Value\s*\{.*?\}\s*=\s*"([^"]+)"', legacy.read_text(encoding="utf-8-sig"), re.S)
            if not match:
                raise RuntimeError("Cannot migrate the original encryption key; no configuration was overwritten.")
            value = match.group(1)
        else:
            value = secrets.token_hex(32)
        KEY.write_text(value + "\n", encoding="utf-8")
        print("Prepared ignored local UOS key file.")
    signing = PRIVATE / "build-signing.env"
    legacy_build = PRIVATE / "AndroidBuild.original.cs"
    if not signing.exists() and legacy_build.exists():
        source = legacy_build.read_text(encoding="utf-8-sig")
        fields = {
            "EARTHOL_KEYSTORE_PATH": "keystoreName",
            "EARTHOL_KEYSTORE_PASSWORD": "keystorePass",
            "EARTHOL_KEY_ALIAS": "keyaliasName",
            "EARTHOL_KEY_PASSWORD": "keyaliasPass",
        }
        values = {}
        for name, field in fields.items():
            match = re.search(rf'PlayerSettings\.Android\.{field}\s*=\s*"([^"]*)"', source)
            if match:
                values[name] = match.group(1)
        if len(values) != len(fields):
            raise RuntimeError("Cannot migrate the original signing settings; no signing file was written.")
        signing.write_text("".join(f"{name}={value}\n" for name, value in values.items()), encoding="utf-8")
        print("Prepared ignored local signing settings.")
    print("Local credential preparation complete; no secret values were printed.")


if __name__ == "__main__":
    main()
