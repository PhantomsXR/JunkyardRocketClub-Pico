#!/usr/bin/env python3
"""Record native same-frame host timing through the existing Unity Pipeline endpoint.
Does not build an app. --ab temporarily toggles measured host optimizations on the
same live connection, then restores both. Keep that connection for two minutes.
"""
from pathlib import Path
import argparse,json,urllib.request
root=Path(__file__).resolve().parents[3]
p=argparse.ArgumentParser();p.add_argument('--project',type=Path,default=root/'JunkyardRocketClub');p.add_argument('--output',type=Path,default=root/'Design/XRRemote/NativeBaseline');p.add_argument('--ab',action='store_true');p.add_argument('--cadence',action='store_true');a=p.parse_args()
a.output=a.output.resolve();a.output.mkdir(parents=True,exist_ok=True)
endpoint=json.loads((a.project/'Library/Pipeline/.unity-pipeline-port').read_text())
source=Path(__file__).with_name('HostCadenceCapture.cs.txt' if a.cadence else 'HostTimingAB.cs.txt' if a.ab else 'HostTimingCapture.cs.txt').read_text().replace('@@OUTPUT@@',json.dumps(str(a.output)))
request=urllib.request.Request('http://127.0.0.1:'+str(endpoint['port'])+'/api/exec',data=json.dumps({'command':'eval','parameters':{'code':source,'timeout':10000}}).encode(),headers={'Authorization':'Bearer '+endpoint['evalToken'],'Content-Type':'application/json'})
with urllib.request.urlopen(request,timeout=30) as response:print(response.read().decode())
