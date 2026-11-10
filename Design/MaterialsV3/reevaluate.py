"""Economy design audit, not production rules or a playtest.

Compare identical losses/income across accounting models. Never infer player
success rates, observed damage, or measured parachute performance from this file.
Run: python3 Design/MaterialsV3/reevaluate.py
"""
import json
import math
import random
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RESOURCES = ROOT / "JunkyardRocketClub/Assets/JunkyardRocketClub/Resources"
parts = {p["id"]: p for p in json.loads((RESOURCES / "HeightParts.json").read_text())["parts"]}
rules = json.loads((Path(__file__).parent / "baseline/ClubEconomyRules.json").read_text())
career = json.loads((RESOURCES / "HeightCareerRules.json").read_text())
checks = []


def check(value, title):
    assert value, title
    checks.append(title)


starter = {"B02": 1, "P01": 1, "N01": 1, "F01": 3}
current_build_cost = sum(parts[p]["buildCost"] * n for p, n in starter.items())
check(current_build_cost == 34, "Common B02/P01/N01/three-F01 build costs 34 budget points")
initial = career["initialCoins"]
# Hypothetical 50% recovery under a naive build-cost-as-cash conversion.
after_hard_landing = initial - current_build_cost + current_build_cost // 2 + rules["flightCoins"]
check(after_hard_landing < current_build_cost, "Naive full-prepayment can block a second launch after one hard landing")

# Draft physical-item prices. Existing price values buy permanent rights, while
# buildCost values limit competitive builds. Neither is automatically a unit price.
draft_prices = {p: max(1, math.ceil(d["buildCost"] * .3)) for p, d in parts.items()}
draft_prices.update({"B09": 16, "B10": 8, "F07": 2, "J06": 8, "J07": 12,
                     "J08": 15, "R03": 1, "U05": 8, "U06": 5, "U07": 18})
starter_value = sum(draft_prices[p] * n for p, n in starter.items())
check(starter_value == 11, "Draft physical starter kit costs 11 coins, independently of 34 build-budget points")
check(all(v >= 1 for v in draft_prices.values()), "Every purchasable physical instance has a positive replacement value")

# Property accounting: cash plus retained physical assets must agree. Prepayment
# is compared fairly by liquidating the initially supplied kit before the first
# launch. Its extra issue is liquidity, not different long-run loss arithmetic.
rng = random.Random(20261107)
for case in range(1000):
    value = rng.randint(1, 200)
    wallet = 10000
    cash_recover = wallet + value  # same initial wealth, kit sold at face value
    cash_inventory = wallet
    for flight in range(50):
        loss = rng.randint(0, value)
        income = rng.choice([0, 0, 12, 18])
        operating = 1
        cash_recover -= value + operating
        cash_recover += value - loss + income
        cash_inventory += income - operating - loss  # repair to full kit
        check_delta = cash_recover - (cash_inventory + value)
        assert check_delta == 0
check(True, "50,000 ledger steps conserve total wealth across equal-loss prepayment and retained-inventory models")


def threshold(value, contract_reward=24, fuel=1, grant=0):
    # All-or-nothing damage stress case; two qualifying flights per commission.
    return (value + fuel) / (value + contract_reward / 2 + grant)


def expected(value, reward, outcomes, hard_loss, partial_loss, device_price=0, conversion=0):
    # Independent scenario assumptions: devices move hard landings to safe
    # landings only. They do not cure explosions, unstable ascent or structural loss.
    safe, hard, partial, total = outcomes
    check(abs(sum(outcomes) - 1) < 1e-9, "Scenario outcome probabilities sum to one")
    qualified = safe + hard
    remaining_hard = hard * (1 - conversion)
    income = qualified * reward / 2
    expense = 1 + remaining_hard * hard_loss + partial * partial_loss + total * (value + device_price)
    saved = hard * conversion * hard_loss - total * device_price
    return dict(qualification_probability=qualified, income=round(income, 4),
                expense=round(expense, 4), net=round(income-expense, 4),
                marginal_saving_from_device=round(saved, 4),
                device_payback_flights=None if saved <= 0 or not device_price else round(device_price / saved, 2))


scenarios = []
for title, value, reward, probs, hard, partial in [
    ("learning_light", 11, 24, (.25, .45, .20, .10), 4, 1),
    ("structurally_reliable_light", 11, 24, (.25, .65, .08, .02), 4, 1),
    ("structurally_reliable_expensive", 60, 40, (.25, .65, .08, .02), 20, 8),
]:
    row = dict(name=title, material_value=value, commission_reward=reward,
               assumptions=dict(safe=probs[0], hard=probs[1], partial=probs[2], total=probs[3],
                                hard_loss=hard, partial_loss=partial, fuel=1), options={})
    for label, price, conversion in [("none", 0, 0), ("streamer", 5, .5), ("parachute", 18, .9)]:
        row["options"][label] = expected(value, reward, probs, hard, partial, price, conversion)
    scenarios.append(row)
check(scenarios[0]["options"]["parachute"]["marginal_saving_from_device"] < 0,
      "A parachute can be uneconomic for a cheap rocket that still explodes often; it is not universally best")
check(scenarios[2]["options"]["parachute"]["marginal_saving_from_device"] > 0,
      "Reliable expensive rockets can justify recovery equipment by avoided losses")

# Cheap, bounded comeback: no loan balance, no owned advanced parts may enter the
# supplied rocket, and its earnings cannot stack with normal commissions.
loan_reward, return_target = 4, starter_value + 1
cash = 0
successes = 0
while cash < return_target:
    cash += loan_reward
    successes += 1
check(successes == 3 and cash == 12, "Three qualifying support flights fund one starter kit and one operating charge from zero")
check(loan_reward < min(c["coins"] / c["flights"] for c in rules["contracts"]),
      "Support work pays less per qualifying flight than ordinary commissions")

# Ideal terminal-speed check, not the live PhysX model: CdA values are currently
# prototype configuration. Inflation, trajectory and remaining water matter too.
ideal = {}
for device in ["U06", "U07"]:
    area = parts[device]["recoveryCdArea"]
    ideal[device] = {
        "ideal_terminal_speed_at_100g": round(math.sqrt(2 * .1 * 9.81 / (1.225 * area)), 3),
        "ideal_terminal_speed_at_400g": round(math.sqrt(2 * .4 * 9.81 / (1.225 * area)), 3),
        "ideal_max_mass_at_4m_s": round(.5 * 1.225 * area * 4**2 / 9.81, 4),
        "ideal_max_mass_at_6m_s": round(.5 * 1.225 * area * 6**2 / 9.81, 4),
    }
check(ideal["U06"]["ideal_terminal_speed_at_100g"] < 6 < ideal["U06"]["ideal_terminal_speed_at_400g"],
      "Prototype streamer has a light-rocket niche in the ideal drag calculation")
check(ideal["U07"]["ideal_terminal_speed_at_400g"] > 4,
      "Prototype small parachute cannot promise 4 m/s landings for every heavy design")

result = dict(
    status="design-evaluation-complete-production-not-accepted",
    assumptions=[
        "This is a reproducible ledger and sensitivity audit, not Unity physics or observed player behavior.",
        "All probabilities, loss amounts, draft unit prices, and recovery conversions are design scenarios, not measured rates.",
        "Ordinary height commissions may count a qualifying ascent followed by hard landing; safe-recovery commissions additionally require intact recovery.",
        "Only retained parts preserve value; there is no free recovery payout on top of kept inventory.",
        "Fuel costs 1 in this candidate. Unconditional +2 flight income is removed from the candidate, not from production code.",
        "Construction budget points and consumable shop prices must be separate, explicitly labeled values.",
        "Initial ready-to-use materials are an explicit starter asset, not invisible money creation.",
    ],
    recommendation="physical_inventory_and_actual_loss_replacement",
    comparison=[
        dict(model="permanent_free_supply", strength="fast creative iteration", problem="no general economic value for recovery or loss prevention"),
        dict(model="damage_repair_with_retained_inventory", strength="pay for lost/damaged material; intact parts remain usable", problem="requires credible per-part damage and return accounting"),
        dict(model="full_launch_prepayment_and_cash_recovery", strength="clear at-risk budget", problem="same underlying loss economics but greater cash liquidity requirements"),
    ],
    current_liquidity_example=dict(initial_coins=initial, build_points_misused_as_coins=current_build_cost,
                                   hypothetical_recovery_rate=.5, baseline_grant=rules["flightCoins"],
                                   cash_after_first_hard_landing=after_hard_landing, second_launch_affordable=False),
    candidate=dict(initial_coins=35, initial_kit=starter, initial_kit_value=starter_value, fuel_per_flight=1,
                   per_part_unit_prices=draft_prices, new_ten_prices={p:draft_prices[p] for p in ["B09","B10","F07","J06","J07","J08","R03","U05","U06","U07"]},
                   current_commissions="24-36 per two qualifying flights", advanced_commissions="40+ per two qualifying flights; fixed tiers, never scaled from player spending",
                   loan_reward_per_qualifying_flight=loan_reward, loan_eligibility_cash_below=return_target,
                   support_successes_from_zero=successes),
    break_even_all_or_nothing=[dict(value=v, reward=r, qualifying_success_rate=round(threshold(v,r),4)) for v,r in [(34,24),(11,24),(60,24),(60,40)]],
    recovery_scenarios=scenarios,
    ideal_drag_limits=ideal,
    production_blockers=[
        "No complete per-instance stock, condition, replacement, and return ledger exists.",
        "Current live collision reports landing speed but does not determine or present per-part impact damage.",
        "Detached modules and intentional stages need independent recovery outcomes; intended separation is not automatically destruction.",
        "Water contact is currently a blanket failure for prototype recovery goals; economically, an intact floating bottle may still be recoverable.",
        "Recovery goals were added as prototypes but their economy qualification switch is not integrated; do not claim these commissions work yet.",
        "Migration must preserve old coins, blueprints and research, and provide currently assembled counts without invented cash refunds.",
        "Prices, commissions and recovery thresholds need paired actual-flight tests before production acceptance.",
    ],
    sources=[
        dict(url="https://store.steampowered.com/news/posts/?appids=220200&enddate=1406238974&feed=steam_community_announcements", supports="KSP uses launch costs, contracts, failure consequences and vessel recovery; does not prove a universal optimum."),
        dict(url="https://unity.com/how-to/design-balanced-in-game-economy-guide-part-3", supports="Budget the early experience and test initial funds, reward and progression costs; parameters are not validated by a paper model alone."),
        dict(url="https://www.sciencebuddies.org/science-fair-projects/project-ideas/SpaceEx_p062/space-exploration/model-rocket-recovery", supports="Recovery methods trade descent speed against drift; different rocket sizes require different choices."),
    ],
    passed_checks=checks,
)
Path(__file__).with_suffix(".json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n")
print(json.dumps(dict(checks=len(checks),starter_value=starter_value,
                     naive_prepayment_after_landing=after_hard_landing,
                     thresholds=result["break_even_all_or_nothing"],
                     scenarios=[dict(name=r["name"],net={k:v["net"] for k,v in r["options"].items()}) for r in scenarios]),ensure_ascii=False))
