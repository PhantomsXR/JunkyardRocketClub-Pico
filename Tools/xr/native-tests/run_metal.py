#!/usr/bin/env python3
"""Compile and run production Metal/VideoToolbox path; no Unity player build."""
from pathlib import Path
import json,subprocess,tempfile,argparse
p=argparse.ArgumentParser();p.add_argument('--report',type=Path);p.add_argument('--width',type=int,default=1280);p.add_argument('--height',type=int,default=800);p.add_argument('--bitrate',type=int,default=15000000);p.add_argument('--dump',type=Path);a=p.parse_args();root=Path(__file__).resolve().parents[3]
source=root/'JunkyardRocketClub/Packages/com.phantomlab.remote.native/Native~/tests/validate_metal.mm';binary=Path(tempfile.mkdtemp(prefix='phantomlab-native-metal-'))/'validate'
cmd=['/usr/bin/clang++','-std=c++17','-fobjc-arc','-O2','-mmacosx-version-min=12.0','-I','/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/Resources/PluginAPI',str(source)]
for f in ['Foundation','Metal','VideoToolbox','CoreVideo','CoreMedia']:cmd+=['-framework',f]
subprocess.run(cmd+['-o',str(binary)],check=True)
r=subprocess.run([str(binary),str(a.width),str(a.height),str(a.bitrate)]+([str(a.dump.resolve())] if a.dump else []),text=True,stdout=subprocess.PIPE,stderr=subprocess.PIPE);print(r.stdout,end='');print(r.stderr,end='')
if a.report and r.returncode==0:a.report.parent.mkdir(parents=True,exist_ok=True);a.report.write_text(json.dumps(json.loads(r.stdout),indent=2)+'\n')
raise SystemExit(r.returncode)
