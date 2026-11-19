#!/usr/bin/env python3
"""Compile package/player conditionals and the current game against Unity reference DLLs; no build/export."""
from pathlib import Path
import json,os,shutil,subprocess,xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[3];GAME=ROOT/'JunkyardRocketClub';UNITY=Path(os.environ.get('UNITY_EDITOR_ROOT','/Applications/Unity/Hub/Editor/6000.6.5f1'))
work=Path('/private/tmp/jrc-observer-standardization-compile');work.mkdir(exist_ok=True)
dotnet=Path(shutil.which('dotnet') or '/usr/local/share/dotnet/dotnet').resolve();sdk=sorted((dotnet.parent/'sdk').iterdir())[-1]
project=ET.parse(GAME/'Assembly-CSharp.csproj').getroot();defines=set(project.find('.//DefineConstants').text.split(';'))
refs={Path(x.text.replace('\\','/')) for x in project.findall('.//HintPath')};refs={p if p.is_absolute() else GAME/p for p in refs}
refs|={GAME/'Library/ScriptAssemblies'/(Path(x.attrib['Include']).stem+'.dll') for x in project.findall('.//ProjectReference')}
# Unity's generated project includes all BCL facade references explicitly.
refs={p for p in refs if p.exists() and not p.name.startswith('Assembly-CSharp')}
core=GAME/'Packages/com.phantomlab.xr-observer';record=GAME/'Packages/com.phantomlab.xr-observer.recording'
refs={p for p in refs if p.name not in ['XRObserver.Runtime.dll','XRObserver.Recording.dll']}
# Package dependencies that may not yet appear in the main project's generated csproj.
refs|={GAME/'Library/ScriptAssemblies'/name for name in ['Unity.RenderPipelines.Core.Runtime.dll','Unity.Collections.dll']}
refs={p for p in refs if p.exists()}
files={GAME/x.attrib['Include'] for x in project.findall('.//Compile') if (GAME/x.attrib['Include']).exists()}
files|=set((GAME/'Assets/JunkyardRocketClub/Runtime').rglob('*.cs'))
report=[]
for platform in ['Editor','Android','iOS']:
 target=work/platform;target.mkdir(exist_ok=True);symbols={s for s in defines if not s.startswith(('UNITY_EDITOR','UNITY_ANDROID','UNITY_IOS','PLATFORM_ANDROID','PLATFORM_IOS'))}
 if platform=='Editor':symbols|={'UNITY_EDITOR','UNITY_EDITOR_OSX','UNITY_ANDROID','PLATFORM_ANDROID'}
 else:symbols|={'UNITY_ANDROID','PLATFORM_ANDROID'} if platform=='Android' else {'UNITY_IOS','PLATFORM_IOS'}
 options=['-target:library','-langversion:latest','-unsafe+','-nowarn:0436,0618,0649,0169','-define:'+','.join(sorted(symbols))]
 def compile(name,sources,references):
  output=target/(name+'.dll');rsp=target/(name+'.rsp');log=target/(name+'.log')
  rsp.write_text('\n'.join(options+[f'-out:"{output}"']+[f'-r:"{p}"' for p in sorted(references)]+[f'"{p}"' for p in sorted(sources)]))
  r=subprocess.run([str(dotnet),str(sdk/'Roslyn/bincore/csc.dll'),'@'+str(rsp)],cwd=GAME,capture_output=True,text=True);log.write_text(r.stdout+r.stderr)
  errors=[line for line in (r.stdout+r.stderr).splitlines() if 'error ' in line]
  print(platform,name,'PASS' if r.returncode==0 else 'FAIL',len(sources),'sources',flush=True)
  if errors:print('\n'.join(errors[:35]),flush=True)
  report.append({'platform':platform,'assembly':name,'sources':len(sources),'passed':r.returncode==0,'errors':errors,'log':str(log)})
  if r.returncode:raise SystemExit(1)
  return output
 shared=compile('XRObserver.Runtime',set((core/'Runtime').rglob('*.cs')),refs)
 recording=compile('XRObserver.Recording',set((record/'Runtime').glob('*.cs')),refs)
 compile('Assembly-CSharp',files,refs|{shared,recording})
 if platform=='Editor':
  iosSymbols=options[-1]+',UNITY_IOS';old=options[-1];options[-1]=iosSymbols
  compile('XRObserver.Recording.Editor',set((record/'Editor').glob('*.cs')),refs|{recording})
  options[-1]=old
out=ROOT/'Design/XRObserverStandardization/compilation.json';out.write_text(json.dumps(report,indent=2)+'\n')
