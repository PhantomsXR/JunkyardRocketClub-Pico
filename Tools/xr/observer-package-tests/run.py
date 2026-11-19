#!/usr/bin/env python3
"""Run current local Observer packages in an isolated Unity project; never build a player/archive."""
from pathlib import Path
import argparse,json,os,subprocess,xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[3]
GAME=ROOT/'JunkyardRocketClub'
p=argparse.ArgumentParser();p.add_argument('--platform',choices=['EditMode','PlayMode'],default='EditMode');p.add_argument('--project',type=Path,default=Path('/private/tmp/jrc-observer-standardization-tests'));p.add_argument('--recording',action='store_true');p.add_argument('--ar',action='store_true');a=p.parse_args()
project=a.project
for folder in ['Assets','Packages','ProjectSettings']:(project/folder).mkdir(parents=True,exist_ok=True)
names=['com.phantomlab.xr-observer','com.phantomlab.xr-observer.tls-bouncycastle']
if a.recording:names.append('com.phantomlab.xr-observer.recording')
if a.ar:names.append('com.phantomlab.xr-observer.arfoundation')
deps={};todo=names+['com.unity.test-framework'];seen=set()
while todo:
 name=todo.pop()
 if name in seen:continue
 seen.add(name)
 if name.startswith('com.unity.modules.'):deps[name]='1.0.0';continue
 local=GAME/'Packages'/name
 if not (local/'package.json').exists():local=next((GAME/'Library/PackageCache').glob(name+'@*'))
 deps[name]='file:'+str(local)
 todo.extend(json.loads((local/'package.json').read_text()).get('dependencies',{}))
(project/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps,'testables':names},indent=2))
(project/'ProjectSettings/ProjectVersion.txt').write_text((GAME/'ProjectSettings/ProjectVersion.txt').read_text())
settings=project/'ProjectSettings/ProjectSettings.asset'
if not settings.exists():settings.write_text('''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!129 &1
PlayerSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 28
  companyName: PhantomLab
  productName: Observer Package Tests
  activeInputHandler: 1
''')
output=ROOT/'Design/XRObserverStandardization';output.mkdir(parents=True,exist_ok=True)
result=output/(a.platform.lower()+'-tests.xml');result.unlink(missing_ok=True)
log=output/(a.platform.lower()+'-editor.log')
editor=Path(os.environ.get('UNITY_EDITOR_ROOT','/Applications/Unity/Hub/Editor/6000.6.5f1'))/'Unity.app/Contents/MacOS/Unity'
cmd=[str(editor),'-batchmode','-nographics','-projectPath',str(project),'-runTests','-testPlatform',a.platform,'-testResults',str(result),'-logFile',str(log),'-job-worker-count','2','-background-job-worker-count','2']
print(' '.join(cmd),flush=True)
r=subprocess.run(cmd,timeout=480)
if result.exists():
 root=ET.parse(result).getroot();print(json.dumps(root.attrib,indent=2));
 for failure in root.findall('.//test-case[@result="Failed"]'):print(ET.tostring(failure,encoding='unicode'))
 if int(root.attrib.get('failed','0')):raise SystemExit(1)
else:
 print(log.read_text()[-15000:] if log.exists() else 'No Unity log');raise SystemExit(r.returncode or 1)
raise SystemExit(r.returncode)
