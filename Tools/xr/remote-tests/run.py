#!/usr/bin/env python3
"""Compile and exercise real XR Remote TLS/WebRTC/Metal in an isolated Editor.

No app build, headset installation or changes to the game's saved scenes.
--webrtc accepts an extracted official com.unity.webrtc 3.0.0 package.
Without it Unity resolves the pinned registry dependency.
"""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
parser = argparse.ArgumentParser()
parser.add_argument('--unity', default='/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity')
parser.add_argument('--webrtc', type=Path)
parser.add_argument('--project', type=Path)
parser.add_argument('--urp', action='store_true')
parser.add_argument('--all-extensions', action='store_true', help='Compile all four portable PhantomLab packages without game assemblies')
parser.add_argument('--eye-size', type=int, default=512)
parser.add_argument('--duration', type=int, default=2)
args = parser.parse_args()
project = args.project or Path(tempfile.mkdtemp(prefix='phantomlab-xr-remote-tests-'))
project.mkdir(parents=True, exist_ok=True)
assets = project / 'Assets'
(assets / 'Editor').mkdir(parents=True, exist_ok=True)
(project / 'Packages').mkdir(exist_ok=True)
(project / 'ProjectSettings').mkdir(exist_ok=True)
game = ROOT / 'JunkyardRocketClub'
deps = {'com.phantomlab.remote': 'file:' + str(game / 'Packages/com.phantomlab.remote')}
deps['com.phantomlab.remote.webrtc'] = 'file:' + str(ROOT / 'Extensions/com.phantomlab.remote.webrtc')
deps['com.phantomlab.remote.native'] = 'file:' + str(game / 'Packages/com.phantomlab.remote.native')
deps['com.unity.modules.imageconversion'] = '1.0.0'
todo = ['com.unity.webrtc', 'com.unity.editorcoroutines', 'com.unity.inputsystem', 'com.unity.xr.hands', 'com.unity.ugui', 'com.unity.render-pipelines.universal']
if args.all_extensions:
    for name in ('com.phantomlab.xr-observer', 'com.phantomlab.xr-observer.tls-bouncycastle', 'com.phantomlab.xr-observer.arfoundation'):
        package = game / 'Packages' / name
        deps[name] = 'file:' + str(package)
        for key, version in json.loads((package / 'package.json').read_text()).get('dependencies', {}).items():
            if key.startswith('com.unity.modules.'):
                deps[key] = version
            elif key.startswith('com.unity.'):
                todo.append(key)
if args.webrtc: deps['com.unity.webrtc'] = 'file:' + str(args.webrtc.resolve())
while todo:
    name = todo.pop()
    if name in deps:
        continue
    matches = list((game / 'Library/PackageCache').glob(name + '@*'))
    if not matches:
        raise SystemExit('Missing cached dependency: ' + name)
    deps[name] = 'file:' + str(matches[0])
    for key, version in json.loads((matches[0] / 'package.json').read_text()).get('dependencies', {}).items():
        if key.startswith('com.unity.modules.'):
            deps[key] = version
        elif key not in deps:
            todo.append(key)
if args.webrtc:
    deps['com.unity.webrtc'] = 'file:' + str(args.webrtc.resolve())
(project / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
shutil.copy(game / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
settings = project / 'ProjectSettings/ProjectSettings.asset'
if not settings.exists():
    shutil.copy(game / 'ProjectSettings/ProjectSettings.asset', settings)
content = settings.read_text()
import re
content = re.sub(r'(?m)^  activeInputHandler: \d+', '  activeInputHandler: 1', content)
settings.write_text(content)
shutil.copy(HERE / 'RemoteValidation.cs.txt', assets / 'RemoteValidation.cs')
shutil.copy(HERE / 'RemoteValidationEditor.cs.txt', assets / 'Editor/RemoteValidationEditor.cs')
adapter = game / 'Assets/JunkyardRocketClub/Runtime/XR/RemoteAdapter'
for name in ('JrcRokidRemoteClient.cs',):
    if args.all_extensions:
        (assets / name).unlink(missing_ok=True)
    else:
        shutil.copy(adapter / name, assets / name)
# Only the existing certificate generator and its licensed DLL, not Observer networking.
tls = game / 'Packages/com.phantomlab.xr-observer.tls-bouncycastle/Runtime'
if args.all_extensions:
    (assets / 'BouncyCastleObserverCertificate.cs').unlink(missing_ok=True)
    (assets / 'BouncyCastle.Cryptography.dll').unlink(missing_ok=True)
else:
    shutil.copy(tls / 'BouncyCastleObserverCertificate.cs', assets / 'BouncyCastleObserverCertificate.cs')
    shutil.copy(tls / 'Plugins/BouncyCastle.Cryptography.dll', assets / 'BouncyCastle.Cryptography.dll')
print(project, flush=True)
(project / 'results.json').unlink(missing_ok=True)
result = subprocess.run([args.unity, '-batchmode', '-projectPath', str(project), '-buildTarget', 'StandaloneOSX',
                         '-executeMethod', 'RemoteValidationEditor.Run', '-logFile', str(project / 'editor.log'),
                         '-phantomlabRemoteEyeSize', str(args.eye_size), '-phantomlabRemoteDuration', str(args.duration)] + (['-phantomlabRemoteUrp'] if args.urp else []) + (['-phantomlabAllExtensions'] if args.all_extensions else []), timeout=360)
report = project / 'results.json'
if report.exists():
    print(report.read_text())
else:
    print((project / 'editor.log').read_text()[-14000:])
raise SystemExit(result.returncode)
