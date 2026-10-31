"""Offline compiler: reviewed friends UI terms, existing locale phrases, then English fallback.
No text, code or player data is sent to a service. Untranslated long copy is explicitly reported.
"""
import hashlib,json,re,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];TOOLS=ROOT/'Tools/localization';RES=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization'
CODES=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
english=json.loads((TOOLS/'friends-v38-english.json').read_text());reviewed=json.loads((TOOLS/'friends-v38-reviewed.json').read_text());out=RES/'Friends';out.mkdir(exist_ok=True)
report={'method':'offline reviewed terms + existing translations + English fallback','runtimeNetworkCalls':False,'providerAttempt':'Authorized Google Translate request returned HTTP 429; no service dependency added','sourceCount':len(english),'languages':{},'errors':[]}
for code in ['zh-Hans']+CODES:
 existing={}
 for path in [RES/(code+'.json'),RES/'Extra'/(code+'.json')]:
  existing.update({e['source']:e['value'] for e in json.loads(path.read_text())['entries']})
 entries=[];fallback=[]
 for source,en in english.items():
  # Do not add incomplete concatenation fragments to the shared global phrase trie.
  if source!=source.strip():continue
  if code=='zh-Hans':value=source
  elif code=='en':value=en
  elif source in reviewed:value=reviewed[source].split('|')[CODES.index(code)]
  elif source in existing:value=existing[source]
  else:value=en;fallback.append(source)
  if sorted(re.findall(r'\{\d+\}',source))!=sorted(re.findall(r'\{\d+\}',value)):report['errors'].append(code+': '+source)
  entries.append({'key':'friends_'+hashlib.sha256(source.encode()).hexdigest()[:12],'source':source,'value':value})
 path=out/(code+'.json');path.write_text(json.dumps({'code':code,'entries':entries},ensure_ascii=False,indent=2)+'\n')
 if not Path(str(path)+'.meta').exists():Path(str(path)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
 report['languages'][code]={'entries':len(entries),'englishFallback':fallback}
folderMeta=Path(str(out)+'.meta')
if not folderMeta.exists():folderMeta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
(ROOT/'Design/MultiplayerV38/localization.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print(json.dumps({'sources':len(english),'languages':len(CODES)+1,'errors':report['errors'],'englishFallback':{k:len(v['englishFallback']) for k,v in report['languages'].items()}}))
assert not report['errors']
