"""Verify bundled terrain maps against the original download manifest."""
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parents[1] / 'unity/Assets/ShadowOfTheWatchers/Art/Terrain'
source = json.loads((root / 'SOURCE.json').read_text())
for item in source['maps']:
    path = root / item['file']
    if path.resolve().parent != root.resolve():
        raise SystemExit('Invalid asset path in SOURCE.json')
    if not path.is_file() or path.stat().st_size != item['bytes']:
        raise SystemExit(f'Missing or incomplete asset: {item["file"]}')
    with path.open('rb') as data:
        digest = hashlib.sha256()
        for block in iter(lambda: data.read(1024 * 1024), b''):
            digest.update(block)
        actual = digest.hexdigest()
    if actual != item['sha256']:
        raise SystemExit(f'Asset checksum mismatch: {item["file"]}')
print(f'{len(source["maps"])} bundled terrain maps match their source checksums.')
