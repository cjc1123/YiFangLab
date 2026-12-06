import json
import math
from pathlib import Path
import re
import statistics
import sys

source = Path("docs/data-provenance/linear-fit-official-extract.jsonl")
rows = sorted(
    (json.loads(line) for line in source.read_text(encoding="utf-8").splitlines()),
    key=lambda row: row["id"],
)
if len({row["id"] for row in rows}) != 616:
    raise SystemExit(f"Collected {len(rows)} of 616 entries")

interval = re.compile(
    r"(?<![\d.])(\d+(?:\.\d+)?)\s*[~～—–−－-]\s*(\d+(?:\.\d+)?)\s*(?:g(?![a-z])|克)",
    re.I,
)
licorice = next(row for row in rows if row["name"] == "甘草")
samples = []
excluded = []
multi = []
for row in rows:
    # The official 炙甘草 entry explicitly refers to 甘草 for dosage.
    section = next(iter((licorice if row["name"] == "炙甘草" else row)["sections"]), "")
    ranges = list(interval.finditer(section))
    if not ranges:
        excluded.append(row)
        continue
    if len(ranges) > 1:
        multi.append((row["id"], row["name"], section))
    lower, upper = map(float, ranges[0].groups())
    assert 0 < lower < upper and math.isfinite(lower) and math.isfinite(upper)
    samples.append(dict(entryId=row["id"], name=row["name"], lower=lower, upper=upper))

x = [sample["lower"] for sample in samples]
y = [sample["upper"] for sample in samples]
slope, intercept = statistics.linear_regression(x, y)
r = statistics.correlation(x, y)
mse = statistics.fmean((upper - slope * lower - intercept) ** 2 for lower, upper in zip(x, y))
print(f"n={len(samples)}, r={r:.9f}, R²={r**2:.9f}, slope={slope:.9f}, intercept={intercept:.9f}, MSE={mse:.9f}, max(x)={max(x)}, max(y)={max(y)}")
print(f"Excluded {len(excluded)}; multiple ranges in first section {len(multi)}")
for row in excluded:
    print("Excluded", row["id"], row["name"], " | ".join(row["sections"]))
for sample_id, name, section in multi:
    print("Multiple ranges", sample_id, name, section)
for name, bounds in {"黄连": (2, 5), "黄芪": (9, 30), "石膏": (15, 60), "炙甘草": (2, 10)}.items():
    sample = next(sample for sample in samples if sample["name"] == name)
    assert (sample["lower"], sample["upper"]) == bounds
assert len({sample["name"] for sample in samples}) == len(samples)

if "--write" in sys.argv:
    assert len(samples) == 599
    assert len(excluded) == 17
    assert round(slope, 3) == 1.927 and round(intercept, 3) == 1.405
    assert round(r**2, 4) == .7812
    dataset_path = Path("Data/Labs/linear-fit-pharmacopoeia-2020.json")
    dataset_path.parent.mkdir(parents=True, exist_ok=True)
    details = {
        "scope": "依据《中医药线性关系挖掘报告》主案例 A，从国家药典委员会在线版「药材和饮片」逐条提取。取首个内服克数区间，炙甘草按条目说明采用甘草的区间。重合的记录共享一个散点，拟合时仍逐条计入。",
        "samples": samples,
    }
    lines = ["{", f'  "scope": {json.dumps(details["scope"], ensure_ascii=False)},', '  "samples": [']
    for index, sample in enumerate(samples):
        suffix = "," if index < len(samples) - 1 else ""
        lines.append("    " + json.dumps(sample, ensure_ascii=False) + suffix)
    lines.extend(["  ]", "}"])
    dataset_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    assert json.loads(dataset_path.read_text(encoding="utf-8")) == details
