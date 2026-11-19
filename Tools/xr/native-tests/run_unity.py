#!/usr/bin/env python3
"""Isolated Unity compilation + real Metal RT/TLS/SRTP video smoke test. No player build."""
from pathlib import Path
import argparse,json,shutil,subprocess,tempfile
root=Path(__file__).resolve().parents[3];game=root/'JunkyardRocketClub'
p=argparse.ArgumentParser();p.add_argument('--project',type=Path);p.add_argument('--eye-width',type=int,default=640);p.add_argument('--eye-height',type=int,default=400);p.add_argument('--bitrate',type=int,default=6);a=p.parse_args();project=a.project or Path(tempfile.mkdtemp(prefix='phantomlab-native-unity-'))
for name in ['Assets/Editor','Packages','ProjectSettings']:(project/name).mkdir(parents=True,exist_ok=True)
deps={name:'file:'+str(game/'Packages'/name) for name in ['com.phantomlab.remote','com.phantomlab.remote.native']}
deps['com.unity.xr.interaction.toolkit']='file:'+str(game/'Packages/com.unity.xr.interaction.toolkit')
todo=[]
for name in deps.copy():todo.extend(json.loads((game/'Packages'/name/'package.json').read_text())['dependencies'])
while todo:
 name=todo.pop()
 if name in deps:continue
 if name.startswith('com.unity.modules.'):deps[name]='1.0.0';continue
 cached=next((game/'Library/PackageCache').glob(name+'@*'));deps[name]='file:'+str(cached)
 todo.extend(json.loads((cached/'package.json').read_text()).get('dependencies',{}))
(project/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
shutil.copy(game/'ProjectSettings/ProjectVersion.txt',project/'ProjectSettings/ProjectVersion.txt')
settings=project/'ProjectSettings/ProjectSettings.asset'
if not settings.exists():shutil.copy(game/'ProjectSettings/ProjectSettings.asset',settings)
import re
settings.write_text(re.sub(r'(?m)^  activeInputHandler: \d+','  activeInputHandler: 1',settings.read_text()))

shutil.copy(Path(__file__).with_name('NativeValidation.cs.txt'),project/'Assets/NativeValidation.cs')
shutil.copy(Path(__file__).with_name('NativeDisplayValidation.cs.txt'),project/'Assets/NativeDisplayValidation.cs')
shutil.copy(Path(__file__).with_name('NativeTrackingValidation.cs.txt'),project/'Assets/NativeTrackingValidation.cs')
(project/'Assets/Editor/NativeValidation.cs').unlink(missing_ok=True)
(project/'Assets/Editor/NativeValidationEditor.cs').write_text('using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; public static class NativeValidationEditor {public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);NativeValidation.EyeWidth=EYEWIDTH;NativeValidation.EyeHeight=EYEHEIGHT;NativeValidation.Bitrate=BITRATE;new GameObject("Native validation").AddComponent<NativeValidation>();EditorApplication.isPlaying=true;}}'.replace('EYEWIDTH',str(a.eye_width)).replace('EYEHEIGHT',str(a.eye_height)).replace('BITRATE',str(a.bitrate)))
tls=game/'Packages/com.phantomlab.xr-observer.tls-bouncycastle/Runtime'
shutil.copy(tls/'BouncyCastleObserverCertificate.cs',project/'Assets/BouncyCastleObserverCertificate.cs');shutil.copy(tls/'Plugins/BouncyCastle.Cryptography.dll',project/'Assets/BouncyCastle.Cryptography.dll')
(project/'native-results.json').unlink(missing_ok=True)
(project/'native-test-settings.json').write_text(json.dumps({'eyeWidth':a.eye_width,'eyeHeight':a.eye_height,'bitrateMbps':a.bitrate}))
(project/'Assets/Editor/BouncyCastleObserverCertificate.cs').unlink(missing_ok=True)
print(project,flush=True)
r=subprocess.run(['/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity','-batchmode','-force-metal','-job-worker-count','2','-background-job-worker-count','2','-projectPath',str(project),'-buildTarget','StandaloneOSX','-executeMethod','NativeValidationEditor.Run','-logFile',str(project/'editor.log')],timeout=300)
report=project/'native-results.json'
print(report.read_text() if report.exists() else (project/'editor.log').read_text()[-12000:])
if report.exists() and r.returncode==0:
 result=json.loads(report.read_text());assert result['width']==a.eye_width*2 and result['height']==a.eye_height and result['bitrateMbps']==a.bitrate,'Test configuration did not survive Play Mode reload'
raise SystemExit(r.returncode)
