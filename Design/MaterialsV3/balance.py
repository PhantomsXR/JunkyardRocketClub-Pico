"""Cash-flow scenarios using measured flight outcomes, not player predictions.

All strategies get the same 24-coin/two-qualified-flight income for comparison.
This deliberately excludes research gifts and higher recovery commissions.
"""
from collections import Counter
from pathlib import Path
import json
import math

ROOT = Path(__file__).resolve().parents[2]
FOLDER = Path(__file__).parent
parts = {p["id"]: p for p in json.loads((ROOT / "JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/HeightParts.json").read_text())["parts"]}
evidence = json.loads((FOLDER / "flight-validation.json").read_text())
assert evidence["passed"], "Complete actual-flight validation first"
flights = evidence["flights"]


def template(device=None):
    for f in flights:
        if f["design"]["name"] == "B02 / F01 / " + (device or "bare"):
            return f
    raise ValueError(device)


def run(device=None, stress=False, attempts=40):
    cash = 35
    stock = Counter({"B01": 1, "B02": 1, "N01": 1, "F01": 3, "F02": 3, "P01": 1, "P02": 1, "R01": 2})
    if device:
        cash -= parts[device]["price"]
        stock[device] += 1
    ready = template(device)
    burst = next(f for f in flights if f["design"]["name"] == "B04 / F04 / bare" and f["failure"] == "BOTTLE BURST")
    progress = 0
    rows = []
    checks = 0

    def wealth():
        return cash + sum(parts[p]["price"] * n for p, n in stock.items())

    for attempt in range(1, attempts + 1):
        f = burst if stress and attempt % 5 == 0 else ready
        manifest = f["materials"]["items"]
        required = Counter(i["definitionId"] for i in manifest)
        missing = required - stock
        cost = sum(parts[p]["price"] * n for p, n in missing.items())
        if cash < cost + 1:
            return dict(completed=False, attempt=attempt, cash=cash, required_cash=cost + 1, ledger=rows)
        before = wealth()
        cash -= cost + 1
        stock.update(missing)
        stock.subtract(required)
        returned = Counter(i["definitionId"] for i in manifest if i["state"] == 1)
        stock.update(returned)
        loss = sum(parts[i["definitionId"]]["price"] for i in manifest if i["state"] in (2, 3))
        qualified = f["peak"] >= 5 and not f["failure"] and not any(e["kind"] in ("PART_DETACHED", "CONNECTION_FAILED", "TANK_BURST") for e in f["events"])
        income = 0
        if qualified:
            progress += 1
            if progress == 2:
                progress = 0
                income = 24
        cash += income
        assert wealth() == before + income - 1 - loss
        assert cash >= 0 and all(n >= 0 for n in stock.values())
        checks += 2
        rows.append(dict(attempt=attempt, template=f["design"]["name"], refill=cost, operating=1,
                         replacement_value_lost=loss, income=income, cash=cash))
    return dict(completed=True, cash=cash, checks=checks,
                total_refill=sum(r["refill"] for r in rows), total_income=sum(r["income"] for r in rows), ledger=rows)


result = dict(
    assumptions=[
        "Measured outcomes are replayed as ledger scenarios; these are not 40 freshly simulated flights.",
        "Same 24-coin commission every two qualifying flights; actual board selection and player behavior are not modeled.",
        "Research gifts and higher-tier recovery rewards are excluded, so they do not inflate the equipment comparison.",
        "Optional stress sequence deliberately repeats the measured B04 overpressure explosion every fifth attempt; it is not an estimated failure rate.",
        "Starting stock is an explicit gifted physical asset. Retained items do not produce cash refunds.",
    ],
    unit_prices={p:parts[p]["price"] for p in ["B09","B10","F07","J06","J07","J08","R03","U05","U06","U07"]},
    policies={key:run(device,stress) for key,device,stress in [
        ("bare",None,False),("streamer","U06",False),("parachute","U07",False),
        ("bare_with_specified_bursts",None,True),("streamer_with_specified_bursts","U06",True),("parachute_with_specified_bursts","U07",True)]},
)
assert all(p["completed"] for p in result["policies"].values())
assert result["policies"]["streamer"]["cash"] > result["policies"]["bare"]["cash"]
result["passed_checks"] = sum(p["checks"] for p in result["policies"].values()) + 2
FOLDER.joinpath("balance.json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n")
print(json.dumps({"checks":result["passed_checks"],"final_cash":{k:v["cash"] for k,v in result["policies"].items()}},ensure_ascii=False))
