import json,hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[2]
codes=['en','zh-Hant','ja','ko','fr','de','es','pt-BR','it','ru','id']
labels=json.loads((root/'Tools/localization/world-labels.json').read_text())
folder=root/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/Extra';folder.mkdir(exist_ok=True)
for code in ['zh-Hans']+codes:
 entries=[dict(key='t_'+hashlib.sha256(source.encode()).hexdigest()[:12],source=source,value=source if code=='zh-Hans' else values[codes.index(code)]) for source,values in labels.items()]
 (folder/(code+'.json')).write_text(json.dumps(dict(code=code,entries=entries),ensure_ascii=False,indent=2)+'\n')
