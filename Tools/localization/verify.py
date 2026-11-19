"""Offline catalog integrity; never changes gameplay assets or invokes a translator."""
import hashlib
import json
import re
import argparse
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RESOURCES = ROOT / 'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources'
CODES = ['zh-Hans', 'zh-Hant', 'en', 'ja', 'ko', 'fr', 'de', 'es', 'pt-BR', 'it', 'ru', 'id']
catalog = json.loads((ROOT / 'Tools/localization/catalog.json').read_text())
expected = {e['key']: e['source'] for e in catalog}
checks = []

def check(condition, message):
    if not condition:
        raise AssertionError(message)
    checks.append(message)

def placeholders(text):
    return sorted(re.findall(r'\{\d+\}', text))

for code in CODES:
    table = json.loads((RESOURCES / 'Localization' / (code + '.json')).read_text())
    entries = table['entries']
    check(table['code'] == code, code + ': locale tag')
    check(len(entries) == len(expected) == len({e['key'] for e in entries}), code + ': unique complete keys')
    check({e['key']: e['source'] for e in entries} == expected, code + ': source identity')
    check(all(e['value'].strip() for e in entries), code + ': no empty translation')
    check(all(placeholders(e['source']) == placeholders(e['value']) for e in entries), code + ': format arguments')
    check(all(e['key'] == 't_' + hashlib.sha256(e['source'].encode()).hexdigest()[:12] for e in entries), code + ': stable source hashes')
    check(all('\uE000' not in e['value'] and '\uE001' not in e['value'] for e in entries), code + ': no reserved runtime markers')
    if code == 'zh-Hans':
        check(all(e['source'] == e['value'] for e in entries), 'Original Simplified Chinese copy retained')
    else:
        draft = json.loads((ROOT / 'Tools/localization/drafts' / (code + '.json')).read_text())
        check(set(draft) == set(expected), code + ': draft uses stable keys')
    extra = json.loads((RESOURCES / 'Localization/Extra' / (code + '.json')).read_text())['entries']
    world_labels = json.loads((ROOT / 'Tools/localization/world-labels.json').read_text())
    by_source = {e['source']: e['value'] for e in extra}
    check(len(extra) == len(by_source) == len({e['key'] for e in extra}) and all(e['value'].strip() for e in extra), code + ': unique nonempty additional captions')
    world_codes = ['en', 'zh-Hant', 'ja', 'ko', 'fr', 'de', 'es', 'pt-BR', 'it', 'ru', 'id']
    check(all(by_source.get(source) == (source if code == 'zh-Hans' else values[world_codes.index(code)])
              for source, values in world_labels.items()), code + ': required world captions match authored translations')

# The cloud material pool is a subset. Compare shared fields, not pool limits or ordering.
cloud = json.loads((ROOT / 'Backend/leaderboards/development.json').read_text())
parts = json.loads((RESOURCES / 'HeightParts.json').read_text())['parts']
by_id = {p['id']: p for p in parts}
check(all(all(by_id[p['id']].get(k) == v for k, v in p.items()) for p in cloud['parts']),
      'Original cloud material pool still matches canonical source definitions')
fingerprints = {name: hashlib.sha256((RESOURCES / name).read_bytes()).hexdigest()
                for name in ['HeightParts.json', 'HeightCareerRules.json']}
check(fingerprints['HeightParts.json'] == cloud['catalogHash'], 'Catalog hash matches existing cloud configuration')
check(fingerprints['HeightCareerRules.json'] == cloud['rulesHash'], 'Career rules hash matches existing cloud configuration')
report = dict(passed=True, count=len(checks), checks=checks,
              locales=CODES, entriesPerLocale=len(expected), extraEntriesPerLocale=len(extra),
              gameplayInputFingerprints=fingerprints,
              note='Fingerprints record current files; Unity checks prove switching preserves blueprint, spec and source resources.')
parser = argparse.ArgumentParser()
parser.add_argument('--output', default='Design/LocalizationV28/offline-validation.json')
out = ROOT / parser.parse_args().output
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n')
print(json.dumps({k: v for k, v in report.items() if k not in ('checks',)}, ensure_ascii=False, indent=2))
