"""Route text assignments through an explicit presentation binding; no data mutation."""
import re,json,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];BASE=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Runtime'
def mask(s):
 out=list(s);i=0
 while i<len(s):
  if s.startswith('//',i):
   end=s.find('\n',i);end=len(s) if end<0 else end
  elif s.startswith('/*',i):
   end=s.find('*/',i+2);end=len(s) if end<0 else end+2
  elif s[i] in '\"\'':
   q=s[i];end=i+1
   while end<len(s):
    if s[end]=='\\':end+=2;continue
    if s[end]==q:end+=1;break
    end+=1
  else:i+=1;continue
  for j in range(i,end):
   if out[j]!='\n':out[j]=' '
  i=end
 return ''.join(out)
def end_expression(s,start):
 masked=mask(s);depth=0
 for i in range(start,len(s)):
  c=masked[i]
  if c in '([{':depth+=1
  elif c in ')]}':
   if depth==0:return i
   depth-=1
  elif depth==0 and c in ';,':return i
 raise ValueError('No end of text assignment')
changes=[]
for p in BASE.rglob('*.cs'):
 if any(t in p.name for t in ('Validation','PlayCheck','Sweep','Check')) or 'Localization' in p.parts or 'Verification' in p.parts:continue
 text=p.read_text();masked=mask(text);edits=[]
 for m in re.finditer(r'(?<![\w.])([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\.text\s*=(?!=|>)',masked):
  end=end_expression(text,m.end());rhs=text[m.end():end].strip()
  edits.append((m.start(),end,'ClubLocaleView.Set('+m.group(1)+','+rhs+')'))
 if not edits:continue
 for a,b,value in reversed(edits):text=text[:a]+value+text[b:]
 p.write_text(text);changes.append(dict(file=str(p.relative_to(ROOT)),assignments=len(edits)))
(ROOT/'Design/LocalizationV28/display-migration.json').write_text(json.dumps(changes,indent=2)+'\n')
print('Bound',sum(c['assignments'] for c in changes),'text assignments in',len(changes),'presentation files')
