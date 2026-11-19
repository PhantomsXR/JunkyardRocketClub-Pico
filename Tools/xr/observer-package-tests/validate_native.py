#!/usr/bin/env python3
"""Compile native recording sources and exercise the iOS link helper. No app/export build."""
from pathlib import Path
import json,os,shutil,subprocess,tempfile
ROOT=Path(__file__).resolve().parents[3];GAME=ROOT/'JunkyardRocketClub';HERE=Path(__file__).resolve().parent;UNITY=Path(os.environ.get('UNITY_EDITOR_ROOT','/Applications/Unity/Hub/Editor/6000.6.5f1'));PKG=GAME/'Packages/com.phantomlab.xr-observer.recording';work=Path('/private/tmp/jrc-observer-standardization-native');work.mkdir(exist_ok=True)
report=[]
def run(label,args):
 r=subprocess.run([str(x) for x in args],capture_output=True,text=True);(work/(label+'.log')).write_text(r.stdout+r.stderr);print(label,'PASS' if r.returncode==0 else 'FAIL',flush=True);report.append({'check':label,'passed':r.returncode==0,'log':str(work/(label+'.log'))})
 if r.returncode:print(r.stdout+r.stderr);raise SystemExit(1)
android=UNITY/'PlaybackEngines/AndroidPlayer';classes=work/'classes';classes.mkdir(exist_ok=True)
run('android-java',[android/'OpenJDK/bin/javac','-source','8','-target','8','-classpath',android/'SDK/platforms/android-36/android.jar','-d',classes,*list((PKG/'Runtime/Plugins/Android').rglob('*.java'))])
dev=Path(os.environ.get('DEVELOPER_DIR','/Applications/Xcode.app/Contents/Developer'));clang=dev/'Toolchains/XcodeDefault.xctoolchain/usr/bin/clang++';sdk=sorted((dev/'Platforms/iPhoneOS.platform/Developer/SDKs').glob('iPhoneOS*.sdk'))[-1]
for source in [*(PKG/'Runtime/Plugins/iOS').glob('*.mm'),GAME/'Assets/Plugins/iOS/HeightHighlightVideo.mm']:
 run(source.stem,[clang,'-fsyntax-only','-fobjc-arc','-target','arm64-apple-ios14.0','-isysroot',sdk,'-Wno-deprecated-declarations','-Wno-incompatible-pointer-types',source])
dotnet=Path(shutil.which('dotnet') or '/usr/local/share/dotnet/dotnet').resolve();sdk=sorted((dotnet.parent/'sdk').iterdir())[-1];refs=sorted((dotnet.parent/'packs/Microsoft.NETCore.App.Ref').iterdir())[-1];runtime=sorted((dotnet.parent/'shared/Microsoft.NETCore.App').iterdir())[-1].name
xcode=UNITY/'PlaybackEngines/iOSSupport/UnityEditor.iOS.Extensions.Xcode.dll';shutil.copy2(xcode,work/xcode.name)
output=work/'IOSLinkTests.dll';options=['-target:exe','-langversion:latest','-define:UNITY_EDITOR,UNITY_IOS',f'-out:"{output}"',f'-r:"{xcode}"']+[f'-r:"{p}"' for p in (refs/'ref'/('net'+runtime.split('.')[0]+'.0')).glob('*.dll')]+[f'"{HERE / "IOSLinkTests.cs.txt"}"',f'"{PKG / "Editor/ObserverRecordingIOSLink.cs"}"']
rsp=work/'IOSLinkTests.rsp';rsp.write_text('\n'.join(options));output.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net'+runtime.split('.')[0]+'.0','framework':{'name':'Microsoft.NETCore.App','version':runtime}}}))
run('ios-link-compile',[dotnet,sdk/'Roslyn/bincore/csc.dll','@'+str(rsp)])
run('ios-link-behavior',[dotnet,output,work/'synthetic-project'])
(ROOT/'Design/XRObserverStandardization/native-validation.json').write_text(json.dumps(report,indent=2)+'\n')
