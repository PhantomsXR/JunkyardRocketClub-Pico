"""Extract display vocabulary without modifying gameplay data or physics hashes."""
import hashlib,html,json,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
ASSETS=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub'
DEST=ASSETS/'Resources/Localization'
CJK=re.compile(r'[\u3400-\u9fff]')
sources={}
def add(text,origin):
    if not isinstance(text,str) or not CJK.search(text):return
    if len(text)>1200:return
    sources.setdefault(text,[]).append(origin)
for path in (ASSETS/'Runtime').rglob('*.cs'):
    if any(token in path.name for token in ('Validation','PlayCheck','Sweep','Check','Locale')):continue
    for match in re.finditer(r'"(?:\\.|[^"\\])*"',path.read_text()):
        try:text=json.loads(match.group())
        except (ValueError,json.JSONDecodeError):continue
        add(text,str(path.relative_to(ASSETS)))
for path in (ASSETS/'Resources').glob('*.json'):
    def visit(value):
        if isinstance(value,str):add(value,str(path.relative_to(ASSETS)))
        elif isinstance(value,list):
            for item in value:visit(item)
        elif isinstance(value,dict):
            for item in value.values():visit(item)
    visit(json.loads(path.read_text()))
for path in (ASSETS/'Resources').glob('*.uxml'):
    for match in re.finditer(r'(?:text|tooltip)="([^"]*)"',path.read_text()):add(html.unescape(match.group(1)),str(path.relative_to(ASSETS)))
for text in ['语言','跟随系统','选择界面语言。无需重新启动。','起飞质量 {0} g','起飞质量 {0} g   ·   {1} 构筑成本','起飞 {0} g','气压 {0} 格','水量 {0}%','压力 {0} 格','距离纪录 {0} m','当前快速槽：{0}','✓ 已保存到 {0}','研究员 {0}']:
    add(text,'Localization')
entries=[dict(key='t_'+hashlib.sha256(text.encode()).hexdigest()[:12],source=text,origins=sorted(set(origins))) for text,origins in sorted(sources.items())]
DEST.mkdir(parents=True,exist_ok=True)
(DEST/'zh-Hans.json').write_text(json.dumps(dict(code='zh-Hans',entries=[dict(key=e['key'],source=e['source'],value=e['source']) for e in entries]),ensure_ascii=False,indent=2)+'\n')
(ROOT/'Tools/localization/catalog.json').write_text(json.dumps(entries,ensure_ascii=False,indent=2)+'\n')
# Bracketed numeric IDs make translated batches auditable and resumable.
batches=[];batch=[];length=0
for i,e in enumerate(entries):
    line=f"[S{i:04d}] "+e['source'].strip().replace('\n',' ↵ ')
    if length+len(line)+1>3600 and batch:batches.append(batch);batch=[];length=0
    batch.append(dict(index=i,key=e['key'],line=line));length+=len(line)+1
if batch:batches.append(batch)
(ROOT/'Tools/localization/batches.json').write_text(json.dumps(batches,ensure_ascii=False,indent=2)+'\n')
print(f'{len(entries)} entries; {sum(len(e["source"]) for e in entries)} source characters; {len(batches)} browser batches per language')
