import json
import re
import struct
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

meta = json.loads(Path('manifest.json').read_text())
assert len(meta['description']) <= 250
assert struct.unpack('>II', Path('icon.png').read_bytes()[16:24]) == (256, 256)
target = f"{meta['name']}-{meta['version_number']}.zip"
base = meta['website_url'] + '/blob/main/'
def readme(lang):
    text = Path(lang).read_text()
    return re.sub(r'\]\((README(?:\.ru)?\.md|BUILD\.md)\)', r'](' + base + r'\1)', text)
with ZipFile(target, 'w', ZIP_DEFLATED) as out:
    out.write('icon.png')
    out.write('manifest.json')
    out.writestr('README.md', readme('README.md') + '\n---\n\n' + readme('README.ru.md'))
    for name in ['plugins/KnucklePanel.dll', 'patchers/KnucklePreloader.dll']:
        out.write(Path('dist') / name, name)
with ZipFile(target) as package:
    assert package.testzip() is None
    print(target, package.namelist())
