#!/usr/bin/env python3
"""Run the real presence/avatar code in an isolated Unity Editor project (no build)."""
import argparse
import json
import pathlib
import shutil
import subprocess
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
XR = ROOT / 'JunkyardRocketClub/Assets/JunkyardRocketClub/Runtime/XR'
p = argparse.ArgumentParser()
p.add_argument('--presence', type=pathlib.Path, default=XR / 'XRTabletopPresence.cs')
p.add_argument('--unity', default='/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity')
args = p.parse_args()
project = pathlib.Path(tempfile.mkdtemp(prefix='jrc-avatar-isolation-'))
assets = project / 'Assets'
(assets / 'Editor').mkdir(parents=True)
(project / 'Packages').mkdir()
(project / 'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.xr":"1.0.0"}}')
(project / 'ProjectSettings').mkdir()
shutil.copy(ROOT / 'JunkyardRocketClub/ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
for name in ('XRTabletopAvatar.cs', 'XRAvatarTrackingVisibility.cs', 'XRSharedPoseFrame.cs'):
    shutil.copy(XR / name, assets / name)
shutil.copy(XR.parent / 'Multiplayer/HeightLanTabletopPose.cs', assets / 'HeightLanTabletopPose.cs')
presence = args.presence.read_text()
if 'WithSpatialFrame(' not in presence:
    # Baseline runs retain the old rendering/capture logic; only supply the copy
    # helper required to compile the new observer adapter exercised by this suite.
    helper = '''internal XRTabletopPose WithSpatialFrame(XRSharedPoseFrame frame)
        {var copy=(XRTabletopPose)MemberwiseClone();copy.space=frame;return copy;}
        '''
    presence = presence.replace('public int sequence;', helper + 'public int sequence;', 1)
(assets / 'XRTabletopPresence.cs').write_text(presence)
# Copy the actual hand codec verbatim, excluding native XR Hands hardware access.
tracking = (XR / 'XRAvatarTracking.cs').read_text().split('    public interface IXRAvatarPoseSource')[0]
tracking = tracking.replace('using UnityEngine.XR.Hands;', '')
(assets / 'XRAvatarHandCodec.cs').write_text(tracking + '\n}\n')
# Exercise the actual observer payload adapter without importing the game's entire scene graph.
observation = (XR / 'ObserverAdapter/JrcWorkshopObservation.cs').read_text()
start = observation.index('        XRTabletopPose CapturePhysicalPose(')
end = observation.index('        void AddAvatar(', start)
stubs = (HERE / 'Dependencies.cs.txt').read_text().replace('// OBSERVER_PAYLOAD_ADAPTER', observation[start:end])
(assets / 'Dependencies.cs').write_text(stubs)
shutil.copy(HERE / 'Validation.cs.txt', assets / 'Editor/AvatarIsolationValidation.cs')
print(project, flush=True)
command = [args.unity, '-batchmode', '-nographics', '-buildTarget', 'StandaloneOSX', '-projectPath', str(project),
           '-executeMethod', 'AvatarIsolationValidation.Run', '-logFile', str(project / 'editor.log')]
result = subprocess.run(command)
report = project / 'results.json'
if report.exists():
    print(report.read_text())
else:
    print((project / 'editor.log').read_text()[-12000:])
raise SystemExit(result.returncode)
