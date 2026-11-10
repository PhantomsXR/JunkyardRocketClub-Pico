"""Read-only economy audit. Run: python3 Design/EconomyAudit20261107/audit.py

Reads preserved pre-V2 Unity configuration and historical validation evidence. This is a
deterministic reward ledger, not a physics simulation or a player-behavior model.
It writes only the adjacent findings.json; it never loads a player save.
"""
import hashlib
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CONTENT = ROOT / "JunkyardRocketClub/Assets/JunkyardRocketClub"
rules_path = Path(__file__).with_name("baseline") / "HeightCareerRules.json"
parts_path = Path(__file__).with_name("baseline") / "HeightParts.json"
rules = json.loads(rules_path.read_text())
parts = json.loads(parts_path.read_text())["parts"]
paid = [p for p in parts if not p["starter"]]
price = lambda p: max(20, p["price"])
gates = {g["id"]: g["goals"] for g in rules["partUnlocks"]}
gift_ids = {r["rewardPart"] for r in rules["research"] if r.get("rewardPart")}
gift_parts = [p for p in paid if p["id"] in gift_ids]


def record_award(delta):
    return math.floor(rules["recordMultiplier"] * math.sqrt(max(0, delta)))


def ledger(heights, validity=None):
    """Mirror SettleHeight with unique flight IDs; exclude research/purchases."""
    best, coins, grant_count = 0, rules["initialCoins"], 0
    claimed, rows = set(), []
    if validity is None:
        validity = [True] * len(heights)
    for index, (height, valid) in enumerate(zip(heights, validity), 1):
        grant = record = milestones = 0
        if grant_count < rules["grantLimit"]:
            grant = rules["launchGrant"]
            grant_count += 1
        if valid:
            record = record_award(height - best)
            best = max(best, height)
            for m in rules["milestones"]:
                if best >= m["height"] and m["height"] not in claimed:
                    claimed.add(m["height"])
                    milestones += m["coins"]
        coins = min(100000, coins + grant + record + milestones)
        rows.append(dict(flight=index, best=best, grant=grant, record=record,
                         milestones=milestones, earned=grant + record + milestones,
                         balance=coins))
    return rows


milestone_total = sum(m["coins"] for m in rules["milestones"])
research_total = sum(r["coins"] for r in rules["research"])
paid_total = sum(map(price, paid))
gift_total = sum(map(price, gift_parts))
remaining_total = paid_total - gift_total
grant_total = rules["launchGrant"] * rules["grantLimit"]
final_height = rules["milestones"][-1]["height"]
direct_total = (rules["initialCoins"] + grant_total + milestone_total
                + research_total + record_award(final_height))
plateau = ledger([9] * 30)
failures = ledger([0] * 30, [False] * 30)
gate_rows = []
for count, milestone in enumerate(rules["milestones"], 1):
    eligible = [p for p in paid if gates.get(p["id"], p["unlockGoal"]) <= count]
    newly = [p for p in paid if gates.get(p["id"], p["unlockGoal"]) == count]
    gate_rows.append(dict(height=milestone["height"], reward=milestone["coins"],
                          newly_purchasable=[p["id"] for p in newly],
                          cumulative_list_price=sum(map(price, eligible))))

history_path = ROOT / "Design/GrowthV22/PC/validation.json"
history = json.loads(history_path.read_text())
career = history["career"]
history_summary = dict(
    warning="Historical archived results; Unity was not rerun during this audit.",
    archived_passed=history["passed"],
    starter_observed_heights=history["heights"],
    career=career,
    all_career_designs_single_bottle=True,
    all_career_designs_single_bottle_basis=(
        "HeightGrowthValidation.ProveCareer installs only bottle/nozzle/fin/nose/tape; "
        "it never installs a connector or any graph nodes."
    ),
)

# Candidate numbers are an explicit design hypothesis, not production settings.
# Current 9 gift designs + a proposed J01 research gift leave 995 in shop costs.
candidate_milestones = [20, 30, 40, 50, 70, 90, 110, 130, 160]
candidate_shop = remaining_total - price(next(p for p in paid if p["id"] == "J01"))
candidate_record_total = 2 * math.floor(final_height / 5)
candidate_income = (rules["initialCoins"] + grant_total + research_total
                    + sum(candidate_milestones) + candidate_record_total)

findings = dict(
    scope="Archived pre-V2 HeightEconomy baseline; superseded by ClubEconomyRules.json",
    limitations=[
        "Static source/config audit plus deterministic ledger calculations.",
        "No current Unity playthrough, user telemetry, or measured session timing.",
        "Python double precision; integer examples avoid Unity float boundary ambiguity.",
        "Full-content totals assume completing all research and eventual eligibility.",
    ],
    inputs={str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in [rules_path, parts_path, history_path]},
    totals=dict(parts=len(parts), starter=len(parts) - len(paid), paid=len(paid),
                paid_list_price=paid_total, research_gift_count=len(gift_parts),
                research_gift_list_price=gift_total, remaining_shop_cost=remaining_total,
                initial_coins=rules["initialCoins"], lifetime_launch_grants=grant_total,
                milestone_income=milestone_total, research_income=research_total,
                illustrative_direct_record_income_at_final_height=record_award(final_height),
                full_content_income_excluding_records=direct_total - record_award(final_height),
                full_content_income_direct_record_path=direct_total,
                full_content_surplus_gifts_before_purchases=direct_total - remaining_total,
                last_three_milestone_income=sum(m["coins"] for m in rules["milestones"][-3:])),
    gifts=[dict(id=p["id"], title=p["title"], list_price=price(p)) for p in gift_parts],
    gates=gate_rows,
    record_path_comparison=[
        dict(final_height=100, steps=1, delta_per_step=100, record_coins=record_award(100)),
        dict(final_height=100, steps=10, delta_per_step=10, record_coins=10 * record_award(10)),
        dict(final_height=100, steps=100, delta_per_step=1, record_coins=100 * record_award(1)),
    ],
    plateau_9m=dict(rows=plateau, research_possible=False, nonstarter_purchases_possible=False),
    repeated_invalid_launches=failures,
    research_gate_semantics=(
        "unlockGoals affects automatic recommendations, but not HeightResearch.Meets "
        "or RewardHeightResearch; do not count it as a hard reward prerequisite."
    ),
    historical_evidence=history_summary,
    candidate_budget=dict(
        status="Hypothesis only; requires branch-by-branch progression and human playtests",
        milestone_rewards=candidate_milestones,
        milestone_total=sum(candidate_milestones), research_total=research_total,
        record_formula="F(newBest)-F(oldBest), F(h)=2*floor(max(0,h)/5)",
        record_total_at_130m=candidate_record_total,
        gift_policy="Existing 9 research gifts plus J01 for an accessible experiment path",
        onboarding_total=grant_total,
        onboarding_policy="Pay for distinct introductory observations, not failed launch count",
        permanent_shop_cost=candidate_shop, complete_content_income=candidate_income,
        complete_content_surplus=candidate_income - candidate_shop,
        migration_compensation_included=False,
    ),
)

assert paid_total == 1525 and remaining_total == 1040
assert milestone_total == 1400 and research_total == 490
assert direct_total == 2034 and direct_total - remaining_total == 994
assert plateau[5]["balance"] == plateau[-1]["balance"] == 77
assert all(row["earned"] == 0 for row in plateau[6:])
assert failures[5]["balance"] == 53 and failures[-1]["balance"] == 53
assert candidate_income == 1295 and candidate_shop == 995

output_path = Path(__file__).with_name("findings.json")
output_path.write_text(json.dumps(findings, ensure_ascii=False, indent=2) + "\n")
print(json.dumps({"totals": findings["totals"],
                  "candidate_budget": findings["candidate_budget"],
                  "output": str(output_path)}, ensure_ascii=False, indent=2))
