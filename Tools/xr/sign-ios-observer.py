"""Sign a local observer archive with an existing development identity/profile.
No key export, certificate creation, device registration, or upload.
"""
import argparse, datetime, hashlib, json, plistlib, shutil, subprocess
from pathlib import Path

parser=argparse.ArgumentParser()
parser.add_argument('--archive',type=Path,required=True)
parser.add_argument('--profile',type=Path,required=True)
parser.add_argument('--identity',required=True)
parser.add_argument('--output',type=Path,required=True)
args=parser.parse_args()
profile=plistlib.loads(subprocess.run(['security','cms','-D','-i',str(args.profile)],check=True,capture_output=True).stdout)
assert any(hashlib.sha1(c).hexdigest().upper()==args.identity.upper() for c in profile.get('DeveloperCertificates',[])), 'Identity does not match the profile'
assert profile.get('Entitlements',{}).get('get-task-allow') is True, 'Development profile required'
assert profile.get('ProvisionedDevices'), 'Profile has no registered devices'
assert profile['ExpirationDate'].replace(tzinfo=datetime.timezone.utc)>datetime.datetime.now(datetime.timezone.utc), 'Profile expired'
apps=list((args.archive/'Products/Applications').glob('*.app'));assert len(apps)==1, 'Expected one observer app'
info=plistlib.loads((apps[0]/'Info.plist').read_bytes());bundle=info['CFBundleIdentifier'];assert bundle=='club.junkyardrocket.workshop.observer', 'Wrong app; refusing to sign'
pattern=profile['Entitlements']['application-identifier'];prefix=pattern.split('.',1)[0]
assert pattern==prefix+'.'+bundle or pattern==prefix+'.*', 'Profile does not allow this bundle id'
args.output.mkdir(parents=True,exist_ok=True);payload=args.output/'Payload';payload.mkdir(exist_ok=True);app=payload/apps[0].name
if app.exists():raise RuntimeError('Signed staging app already exists: '+str(app))
shutil.copytree(apps[0],app,symlinks=True);shutil.copy2(args.profile,app/'embedded.mobileprovision')
assert not list(app.rglob('*.appex')), 'Extensions need their own explicit signing profiles'
entitlements={'application-identifier':prefix+'.'+bundle,'com.apple.developer.team-identifier':profile['TeamIdentifier'][0],'get-task-allow':True}
if 'keychain-access-groups' in profile['Entitlements']:entitlements['keychain-access-groups']=[v.replace('*',bundle) for v in profile['Entitlements']['keychain-access-groups']]
entitlement_path=args.output/'ObserverDevelopment.entitlements';entitlement_path.write_bytes(plistlib.dumps(entitlements))
for binary in sorted([p for p in app.rglob('*') if p.suffix in ('.framework','.dylib')],key=lambda p:len(p.parts),reverse=True):
 subprocess.run(['codesign','--force','--sign',args.identity,'--timestamp=none','--generate-entitlement-der',str(binary)],check=True)
subprocess.run(['codesign','--force','--sign',args.identity,'--timestamp=none','--generate-entitlement-der','--entitlements',str(entitlement_path),str(app)],check=True)
subprocess.run(['codesign','--verify','--deep','--strict','--verbose=2',str(app)],check=True)
encoded=subprocess.run(['codesign','-d','--entitlements',':-',str(app)],check=True,capture_output=True).stdout
signed=plistlib.loads(encoded);assert signed['application-identifier']==prefix+'.'+bundle
ipa=args.output/'JRC-MR-Observer-iOS-development.ipa'
subprocess.run(['ditto','-c','-k','--keepParent',str(payload),str(ipa)],check=True)
result={'passed':True,'signed':True,'method':'development','bundleIdentifier':bundle,'team':profile['TeamIdentifier'][0],'profileExpires':profile['ExpirationDate'].isoformat()+'Z','registeredDeviceCount':len(profile['ProvisionedDevices']),'ipa':str(ipa.resolve()),'bytes':ipa.stat().st_size,'sha256':hashlib.sha256(ipa.read_bytes()).hexdigest(),'codeSignatureVerified':True,'privateKeysExported':False,'uploaded':False,'installed':False,'deviceValidated':False}
(args.output/'signing-report.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n');print(json.dumps(result,ensure_ascii=False,indent=2))
