"""Build archives from local Release binaries. Does not deploy any files."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from hashlib import sha256
from time import perf_counter
import sys, json

start = perf_counter()
root = Path(__file__).resolve().parent
out = Path(sys.argv[1]).resolve()
out.mkdir(exist_ok=True, parents=True)
info = json.loads((root/'Info.json').read_text('utf8'))
name, version = info['Id'], info['Version']
stem = name + '-' + version
binary = root/'bin/Release/net481'/info['AssemblyName']
runtime = out/(stem+'.zip')
source = out/(stem+'-source.zip')
guide = root/'使用说明.md'

def archive(path, entries):
    with ZipFile(path,'w',compression=ZIP_DEFLATED,compresslevel=9) as z:
        for file, target in entries:
            z.write(file,target)
    with ZipFile(path) as z:
        assert z.testzip() is None and len(z.namelist())==len(entries)
        for file, target in entries:
            assert z.read(target)==file.read_bytes()
    print(path.name, path.stat().st_size, sha256(path.read_bytes()).hexdigest())

archive(runtime,[(file,name+'/'+file.name) for file in (root/'Info.json',binary,guide)])
files = [root/'Info.json', root/'WotRServiceBar.csproj', root/'README.md', root/'README_EN.md', root/'CHANGELOG.md', guide, Path(__file__).resolve()]
files += sorted(p for p in (root/'docs').iterdir() if p.suffix in ('.md','.svg'))
files += sorted(p for d in ('src','tests','examples') for p in (root/d).iterdir() if p.suffix in ('.cs','.csproj'))
archive(source,[(p,name+'/'+p.relative_to(root).as_posix()) for p in files])
print('Checked archives in %.3fs'%(perf_counter()-start))
