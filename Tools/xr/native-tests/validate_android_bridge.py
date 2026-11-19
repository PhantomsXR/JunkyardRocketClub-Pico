#!/usr/bin/env python3
"""Compile the actual androidlib Gradle source set and DEX its bridge; no APK/AAR build."""
import argparse, json, os, shutil, subprocess, tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
UNITY=Path('/Applications/Unity/Hub/Editor/6000.6.5f1/PlaybackEngines/AndroidPlayer')
parser=argparse.ArgumentParser();parser.add_argument('--report',type=Path);args=parser.parse_args()
work=Path(tempfile.mkdtemp(prefix='phantomlab-android-bridge-'))
module=ROOT/'JunkyardRocketClub/Packages/com.phantomlab.remote.native/Runtime/Plugins/Android/PhantomLabNative.androidlib'
shutil.copytree(module,work/'bridge',ignore=shutil.ignore_patterns('*.meta'))
(work/'settings.gradle').write_text("pluginManagement { repositories { google(); mavenCentral(); gradlePluginPortal() } }\ndependencyResolutionManagement { repositories { google(); mavenCentral() } }\nrootProject.name='PhantomLabBridgeValidation'\ninclude ':bridge'\n")
(work/'build.gradle').write_text("plugins { id 'com.android.library' version '9.1.1' apply false }\n")
(work/'gradle.properties').write_text('\n'.join(['unity.compileSdkVersion=36','unity.buildToolsVersion=36.0.0','unity.minSdkVersion=32','unity.targetSdkVersion=36','unity.javaCompatabilityVersion=VERSION_17','android.useAndroidX=true','android.builtInKotlin=false','org.gradle.jvmargs=-Xmx1024M','org.gradle.daemon=false'])+'\n')
(work/'local.properties').write_text('sdk.dir='+str(UNITY/'SDK')+'\n')
java=UNITY/'OpenJDK/bin/java';env=dict(os.environ,JAVA_HOME=str(UNITY/'OpenJDK'))
cmd=[str(java),'-classpath',str(UNITY/'Tools/gradle/lib/gradle-launcher-9.3.1.jar'),'org.gradle.launcher.GradleMain','--offline','--no-daemon','--console=plain','--max-workers=2','-p',str(work),':bridge:compileDebugJavaWithJavac',':bridge:compileReleaseJavaWithJavac']
print('Validating actual androidlib source set:',work,flush=True)
r=subprocess.run(cmd,env=env,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=180)
(work/'gradle.log').write_text(r.stdout)
if r.returncode:print(r.stdout[-8000:]);raise SystemExit(r.returncode)
outputs={}
for variant in ['debug','release']:
 classes=list((work/'bridge/build/intermediates/javac'/variant).rglob('NativeVideo.class'))
 if len(classes)!=1:raise SystemExit('NativeVideo absent from Gradle '+variant+' compilation')
 output=work/('dex-'+variant);output.mkdir()
 subprocess.run([str(java),'-cp',str(UNITY/'SDK/build-tools/36.0.0/lib/d8.jar'),'com.android.tools.r8.D8','--min-api','32','--output',str(output),str(classes[0])],check=True,env=env)
 dex=output/'classes.dex';assert b'Lcom/phantomlab/remote/NativeVideo;' in dex.read_bytes()
 outputs[variant]={'classGenerated':True,'classPresentInDex':True}
report={'passed':True,'sourceSetFromPackage':True,'variants':outputs,'appBuilt':False,'appInstalled':False,'headsetFixValidated':False,'work':str(work)}
if args.report:args.report.parent.mkdir(parents=True,exist_ok=True);args.report.write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
