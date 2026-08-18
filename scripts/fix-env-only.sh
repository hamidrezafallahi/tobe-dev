#!/usr/bin/env bash
set -euo pipefail
export BRAND_B64="${BRAND_B64:?}"

python3 <<'PY'
from pathlib import Path
import base64, os, re

path = Path("/opt/institute/.env")
raw = path.read_bytes()
# drop BOM
if raw.startswith(b"\xef\xbb\xbf"):
    raw = raw[3:]
text = raw.decode("utf-8", errors="replace")
keys_drop = {
    "NEXT_PUBLIC_SITE_NAME",
    "Smtp__FromName",
    "Institute__DisplayName",
}
clean = []
for ln in text.splitlines():
    s = ln.strip("\ufeff")
    if not s or s.startswith("#"):
        clean.append(s)
        continue
    if "=" not in s:
        # skip garbage
        continue
    key = s.split("=", 1)[0]
    # only keep ASCII keys
    if not re.fullmatch(r"[A-Za-z0-9_.]+", key):
        print("drop_bad_key", repr(key))
        continue
    if key in keys_drop:
        continue
    clean.append(s)

brand = base64.b64decode(os.environ["BRAND_B64"]).decode("utf-8")
out = "\n".join(clean).rstrip() + "\n" + brand
path.write_bytes(out.encode("utf-8"))
print("wrote", path)
print(brand)
# show brand lines with codepoints
for ln in brand.splitlines():
    if "=" in ln:
        k,v = ln.split("=",1)
        print("key", k, "val_cp", [hex(ord(c)) for c in v[:20]])
PY

cd /opt/institute
docker compose -p institute -f docker-compose.prod.yml config >/tmp/compose-config-check.txt
echo compose_env_ok
