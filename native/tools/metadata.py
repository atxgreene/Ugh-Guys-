"""Create stable metadata for source assets, or validate it with --check."""
import hashlib
import pathlib
import sys

root = pathlib.Path(__file__).resolve().parents[1] / 'unity' / 'Assets'
check = '--check' in sys.argv
guids = set()
errors = []
for path in sorted(root.rglob('*')):
    if path.suffix == '.meta':
        continue
    meta = pathlib.Path(str(path) + '.meta')
    if not meta.exists():
        if check:
            errors.append(f'Missing metadata: {path.relative_to(root)}')
            continue
        guid = hashlib.md5(('watchers/native/' + path.relative_to(root).as_posix()).encode()).hexdigest()
        prefix = f'fileFormatVersion: 2\nguid: {guid}\n'
        if path.is_dir():
            body = 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.cs':
            body = 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.asmdef':
            body = 'AssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.json':
            body = 'TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix.lower() in ('.png', '.jpg', '.jpeg'):
            body = 'TextureImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        else:
            body = 'DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        meta.write_text('\n'.join(line.rstrip() for line in (prefix + body).splitlines()) + '\n')
    guid = next((line.split(': ', 1)[1] for line in meta.read_text().splitlines() if line.startswith('guid: ')), None)
    if not guid or guid in guids:
        errors.append(f'Missing or duplicate GUID: {meta}')
    guids.add(guid)
for meta in root.rglob('*.meta'):
    if not pathlib.Path(str(meta)[:-5]).exists():
        errors.append(f'Orphan metadata: {meta}')
if errors:
    raise SystemExit('\n'.join(errors))
print(f'{len(guids)} Unity asset GUIDs verified.')
