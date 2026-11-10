"""Deterministic collection-budget model; not a physics or player-time estimate."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RESOURCES = ROOT / 'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources'
rules = json.loads((RESOURCES / 'ClubEconomyRules.json').read_text())
career = json.loads((RESOURCES / 'HeightCareerRules.json').read_text())
parts = json.loads((RESOURCES / 'HeightParts.json').read_text())['parts']
gifts = {x['part'] for x in rules['tools']} | {x['rewardPart'] for x in career['research'] if x.get('rewardPart')}
materials = [(p['id'], max(20, p['price'])) for p in sorted(parts, key=lambda p: p['price']) if not p['starter'] and p['id'] not in gifts]
avatars = [(i['id'], i['price']) for i in rules['shop'] if i['kind'] == 'avatar']
scenes = [(i['id'], i['price']) for i in rules['shop'] if i['kind'] == 'scene']


def trace(items):
    balance = career['initialCoins']
    index = 0
    rows = []
    for commission in range(1, 1001):
        rule = rules['contracts'][(commission - 1) % len(rules['contracts'])]
        balance += rule['coins'] + rule['flights'] * rules['flightCoins']
        while index < len(items) and balance >= items[index][1]:
            item, cost = items[index]
            balance -= cost
            rows.append(dict(item=item, commission=commission, qualifying_flights=2 * commission, balance=balance))
            index += 1
        assert balance >= 0
        if index == len(items):
            break
    return dict(completed=index == len(items), purchases=rows, balance=balance)


model = dict(
    assumptions=[
        'Planning ledger only, not measured player behavior or physics.',
        'Two qualifying flights per commission; failed attempts and their time are not modeled.',
        'Basic research gifts are assumed eventually earned; the totals describe collection costs, not a fresh-save progression simulation.',
        'Unique wardrobe pieces count once. Preset bundles are excluded to avoid double counting.',
        'Research and experiment-variety conditions must be met separately; prices do not bypass them.',
    ],
    totals=dict(materials_after_research=sum(p for _, p in materials), avatar_parts=sum(p for _, p in avatars), scenes=sum(p for _, p in scenes)),
    policies={name: trace(items) for name, items in [('materials_first', materials + avatars + scenes), ('fashion_first', avatars + materials + scenes), ('scenes_first', scenes + materials + avatars)]},
    multiplayer=dict(participation_per_submitted_round=rules['roundCoins'], first_place_bonus=rules['winnerBonus'], repeated_snapshot_reward=0),
    sources=[
        dict(url='https://www.deeprockgalactic.com/season01-faq', lesson='Protect basic gameplay progression from cosmetic spending; include play-based collection goals.'),
        dict(url='https://www.factorio.com/blog/post/fff-376', lesson='Experiments can trigger access to related basic tools.'),
        dict(url='https://unity.com/how-to/design-balanced-in-game-economy-guide-part-3', lesson='Check acquisition paths for different player motivations.'),
    ],
)
model['totals']['complete_collection'] = sum(model['totals'].values())
Path(__file__).with_suffix('.json').write_text(json.dumps(model, ensure_ascii=False, indent=2) + '\n')
print(json.dumps(model['totals']))
