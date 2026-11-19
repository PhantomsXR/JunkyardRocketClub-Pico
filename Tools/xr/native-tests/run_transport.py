#!/usr/bin/env python3
"""Exercise real managed RTP + native libSRTP + localhost UDP, without Unity app build."""
from pathlib import Path
import json,shutil,subprocess,tempfile,os,argparse
p=argparse.ArgumentParser();p.add_argument("--report",type=Path);a=p.parse_args()
root=Path(__file__).resolve().parents[3];game=root/'JunkyardRocketClub';native=game/'Packages/com.phantomlab.remote.native'
work=Path(tempfile.mkdtemp(prefix='phantomlab-native-transport-'))
for f in ['NativeApi.cs','EncoderTiming.cs','DecoderStatistics.cs','NativeVideoFeed.cs','NativeTransport.cs','RtpH264.cs','TrackingPackets.cs']:shutil.copy(native/'Runtime'/f,work/f)
shutil.copy(game/'Packages/com.phantomlab.remote/Runtime/RemoteProtocol.cs',work/'RemoteProtocol.cs')
shutil.copy(Path(__file__).with_name('TransportTests.cs'),work/'Program.cs')
core='/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll'
(work/'Transport.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>disable</Nullable></PropertyGroup><ItemGroup><Reference Include="UnityEngine.CoreModule"><HintPath>'+core+'</HintPath></Reference></ItemGroup></Project>')
env=dict(os.environ,DYLD_LIBRARY_PATH=str(native/'Runtime/Plugins/macOS'),DOTNET_CLI_HOME=str(work),DOTNET_NOLOGO='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')
r=subprocess.run(['dotnet','run','--project',str(work/'Transport.csproj'),'-c','Release'],env=env,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT);print(r.stdout);print('Artifacts:',work)
if a.report and r.returncode==0:
    report=next(line for line in r.stdout.splitlines() if line.startswith('{'));a.report.parent.mkdir(parents=True,exist_ok=True);a.report.write_text(json.dumps(json.loads(report),indent=2)+'\n')
raise SystemExit(r.returncode)
