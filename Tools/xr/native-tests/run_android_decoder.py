#!/usr/bin/env python3
"""Run the production decoder under a temporary app_process harness, no APK/AAR/install.
The harness uses a GLES3 pbuffer and the actual plugin's async codec, SurfaceTexture
and pose-texture path. Requires a pre-generated PLR1 fixture from run_metal.py.
"""
from pathlib import Path
import argparse,subprocess,tempfile,json,shlex
root=Path(__file__).resolve().parents[3];android=Path('/Applications/Unity/Hub/Editor/6000.6.5f1/PlaybackEngines/AndroidPlayer')
p=argparse.ArgumentParser();p.add_argument('--serial',default='192.168.31.87:5555');p.add_argument('--fixture',type=Path,required=True);p.add_argument('--report',type=Path);p.add_argument('--build-only',action='store_true');p.add_argument('--preload',type=int,choices=range(1,7),default=1);p.add_argument('--burst',type=int,choices=range(1,5),default=1);p.add_argument('--render-fps',type=int,choices=range(60,121),default=90);p.add_argument('--native-library',type=Path);a=p.parse_args()
work=Path(tempfile.mkdtemp(prefix='phantomlab-android-decoder-'));native=root/'JunkyardRocketClub/Packages/com.phantomlab.remote.native';source=native/'Native~/tests/validate_android_decoder.cpp'
compiler=android/'NDK/toolchains/llvm/prebuilt/darwin-x86_64/bin/aarch64-linux-android32-clang++';harness=work/'libPhantomLabDecoderValidation.so'
subprocess.run([str(compiler),'-std=c++17','-O2','-shared','-fPIC','-static-libstdc++','-Wl,-z,max-page-size=16384',str(source),'-o',str(harness),'-lEGL','-lGLESv3','-landroid','-llog','-ldl'],check=True)
java=android/'OpenJDK/bin/java';javac=java.with_name('javac');jar=android/'SDK/platforms/android-34/android.jar';classes=work/'classes';dex=work/'dex';classes.mkdir();dex.mkdir()
subprocess.run([str(javac),'-source','8','-target','8','-bootclasspath',str(jar),'-d',str(classes),str(Path(__file__).with_name('PhantomLabCodecValidation.java'))],check=True)
subprocess.run([str(java),'-cp',str(android/'SDK/build-tools/36.0.0/lib/d8.jar'),'com.android.tools.r8.D8','--min-api','29','--lib',str(jar),'--output',str(dex),str(classes/'PhantomLabCodecValidation.class')],check=True)
if a.build_only:print(json.dumps({'compiled':True,'appBuilt':False,'artifacts':str(work)}));raise SystemExit()
adb=android/'SDK/platform-tools/adb'
def command(args,timeout=15):return subprocess.run([str(adb)]+args,capture_output=True,text=True,errors='replace',timeout=timeout)
try:
 state=command(['-s',a.serial,'get-state'],4)
 if state.returncode!=0 or state.stdout.strip()!='device':
  command(['-s',a.serial,'reconnect'],4)
  connection=command(['connect',a.serial],6)
  if 'connected to' not in connection.stdout:raise RuntimeError(connection.stdout.strip() or connection.stderr.strip() or 'ADB connection unavailable')
 remote='/data/local/tmp/phantomlab-decoder-validation';result=command(['-s',a.serial,'shell','mkdir','-p',remote]);result.check_returncode()
 artifacts=[(harness,'validation.so'),(a.native_library or native/'Runtime/Plugins/Android/arm64-v8a/libPhantomLabRemoteNative.so','production.so'),(a.fixture.resolve(),'frames.bin'),(dex/'classes.dex','classes.dex')]
 for local,name in artifacts:
  result=command(['-s',a.serial,'push',str(local),remote+'/'+name]);result.check_returncode()
 args=['app_process','-Djava.class.path='+remote+'/classes.dex','/system/bin','PhantomLabCodecValidation',remote+'/validation.so',remote+'/production.so',remote+'/frames.bin',str(a.preload),str(a.burst),str(a.render_fps)]
 result=command(['-s',a.serial,'shell',' '.join(shlex.quote(x) for x in args)],30)
 lines=result.stdout.splitlines();data=next((json.loads(x.split('PLR_DECODER_RESULT ',1)[1]) for x in lines if 'PLR_DECODER_RESULT ' in x),None)
 if data is None:raise RuntimeError((result.stdout+'\n'+result.stderr)[-7000:])
 print(json.dumps(data,indent=2));print(next((x for x in lines if 'PLR_DECODER_CODEC ' in x),''))
 if a.report:a.report.parent.mkdir(parents=True,exist_ok=True);a.report.write_text(json.dumps(data,indent=2)+'\n')
 raise SystemExit(0 if data['passed'] else 1)
except (subprocess.TimeoutExpired,RuntimeError) as e:
 print(json.dumps({'passed':False,'appBuilt':False,'headsetNativeDecoderValidated':False,'error':str(e)}));raise SystemExit(2)
