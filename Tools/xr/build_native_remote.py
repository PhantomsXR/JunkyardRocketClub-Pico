#!/usr/bin/env python3
"""Compile Remote native plug-ins only. Does not build or install a Unity player."""
import argparse, hashlib, json, os, shutil, subprocess, tarfile, tempfile, urllib.request
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
PACKAGE=ROOT/'JunkyardRocketClub/Packages/com.phantomlab.remote.native'
p=argparse.ArgumentParser();p.add_argument('--unity-root',type=Path,default=Path('/Applications/Unity/Hub/Editor/6000.6.5f1'))
p.add_argument('--platform',choices=['mac','android','all'],default='all');p.add_argument('--work',type=Path,default=Path(tempfile.gettempdir())/'phantomlab-native-build');p.add_argument('--srtp',type=Path)
a=p.parse_args();a.work.mkdir(parents=True,exist_ok=True)
url='https://codeload.github.com/cisco/libsrtp/tar.gz/refs/tags/v2.8.0'
sha='d123dcff5c56d4f1a9006f2b311ea99a85016cbf3bb24b1007885d422237db85'
if a.srtp:
    srtp=a.srtp.resolve()
else:
    archive=a.work/'libsrtp-2.8.0.tgz'
    if not archive.exists(): urllib.request.urlretrieve(url,archive)
    if hashlib.sha256(archive.read_bytes()).hexdigest()!=sha: raise SystemExit('libSRTP archive SHA-256 mismatch')
    srtp=a.work/'libsrtp-2.8.0'
    if not srtp.exists():
        with tarfile.open(archive) as t:
            for m in t.getmembers():
                target=(a.work/m.name).resolve()
                if a.work.resolve() not in target.parents or m.issym() or m.islnk(): raise SystemExit('Unsafe source archive member')
            t.extractall(a.work)
android=a.unity_root/'PlaybackEngines/AndroidPlayer'
cmake=android/'SDK/cmake/3.22.1/bin/cmake';ninja=cmake.parent/'ninja'
headers=a.unity_root/'Unity.app/Contents/Resources/PluginAPI'
for platform in (['mac','android'] if a.platform=='all' else [a.platform]):
    build=a.work/platform
    cmd=[str(cmake),'-S',str(PACKAGE/'Native~'),'-B',str(build),'-G','Ninja','-DCMAKE_BUILD_TYPE=Release','-DCMAKE_MAKE_PROGRAM='+str(ninja),'-DSRTP_SOURCE='+str(srtp),'-DUNITY_HEADERS='+str(headers)]
    if platform=='android': cmd += ['-DCMAKE_TOOLCHAIN_FILE='+str(android/'NDK/build/cmake/android.toolchain.cmake'),'-DANDROID_ABI=arm64-v8a','-DANDROID_PLATFORM=android-32','-DANDROID_STL=c++_static']
    else: cmd += ['-DCMAKE_OSX_DEPLOYMENT_TARGET=12.0','-DCMAKE_OSX_ARCHITECTURES=arm64']
    subprocess.run(cmd,check=True);subprocess.run([str(cmake),'--build',str(build),'-j6'],check=True)
    name='libPhantomLabRemoteNative.'+('dylib' if platform=='mac' else 'so')
    dest=PACKAGE/'Runtime/Plugins'/('macOS' if platform=='mac' else 'Android/arm64-v8a')/name
    dest.parent.mkdir(parents=True,exist_ok=True);temporary=dest.with_name("."+name+".tmp");shutil.copy2(build/name,temporary);os.replace(temporary,dest)
    print(json.dumps({'platform':platform,'artifact':str(dest),'sha256':hashlib.sha256(dest.read_bytes()).hexdigest()}),flush=True)
license_dir=PACKAGE/'Third Party Notices'
license_dir.mkdir(exist_ok=True);shutil.copy2(srtp/'LICENSE',license_dir/'libSRTP-LICENSE.txt')
(license_dir/'libSRTP-SOURCE.json').write_text(json.dumps({'version':'2.8.0','url':url,'sha256':sha,'configuration':'internal crypto; static; AES128-CM / HMAC-SHA1-80'},indent=2)+'\n')
