#!/usr/bin/env python3
"""Compile Android player branches against Unity references; does not build an APK.

Run after run.py has produced a successful Unity compilation in the given
isolated project. This catches code hidden by UNITY_EDITOR_OSX in the Editor.
Native Android codec/permission behavior still requires a device.
"""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

parser = argparse.ArgumentParser()
parser.add_argument('project', type=Path)
parser.add_argument('--assembly', choices=['PhantomLab.Remote','PhantomLab.Remote.Native','Assembly-CSharp'], default='PhantomLab.Remote')
args = parser.parse_args()
candidates = list((args.project / 'Library/Bee/artifacts').glob('*/' + args.assembly + '.rsp'))
if not candidates:
    raise SystemExit('Run the isolated Unity validation first.')
# Use Editor responses so sibling references reflect the latest Editor compile,
# rather than stale player assemblies from a previous APK build.
editor_candidates=[p for p in candidates if '-define:UNITY_EDITOR\n' in p.read_text() or '-define:UNITY_EDITOR;' in p.read_text()]
response = max(editor_candidates or candidates, key=lambda p: p.stat().st_mtime)
work = Path(tempfile.mkdtemp(prefix='phantomlab-remote-android-compile-'))
lines = []
for line in response.read_text().splitlines():
    if line.startswith('-refout:'):
        continue
    if line.startswith('-define:') and any(part in line for part in ('UNITY_EDITOR', 'UNITY_STANDALONE', 'PLATFORM_STANDALONE')):
        continue
    if line.startswith('-out:'):
        line = '-out:"' + str(work / (args.assembly + '.Android.dll')) + '"'
    if line.lower().startswith(('-analyzer:', '/analyzer:', '/additionalfile:', '-additionalfile:')):
        continue
    lines.append(line)
lines += ['-define:UNITY_ANDROID', '-define:PLATFORM_ANDROID', '-define:UNITY_ARM64']
android_jni = Path('/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.AndroidJNIModule.dll')
if not any('UnityEngine.AndroidJNIModule.dll' in line for line in lines):
    lines.append('-r:"' + str(android_jni) + '"')
(work / 'android.rsp').write_text('\n'.join(lines))
dotnet = Path(shutil.which('dotnet')).resolve()
compiler = sorted((dotnet.parent / 'sdk').glob('*/Roslyn/bincore/csc.dll'))[-1]
result = subprocess.run([str(dotnet), str(compiler), '@' + str(work / 'android.rsp')], cwd=args.project)
print(json.dumps({'passed': result.returncode == 0, 'androidPlayerBranches': True,
                  'assembly': args.assembly, 'nativeDeviceValidated': False, 'buildRun': False, 'compilerOutput': str(work)}))
raise SystemExit(result.returncode)
