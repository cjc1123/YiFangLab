#!/usr/bin/env python3
"""Rebuild the 「辛味 vs 非辛味」 (E) dataset from the online Chinese Pharmacopoeia.

Input : Data/Labs/linear-fit-pharmacopoeia-2020.json  (599 main-analysis entries)
Source: https://ydz.chp.org.cn/front-api/entry/{entryId}  (《中国药典》2020 年版一部)
Output: Data/Labs/pungency-tree-591.json

The API responses are cached as JSON under the system temporary directory
(%TEMP%/yifanglab-chp-2020-entry-cache by default) and are never written into
the repository.  Re-running the script reuses the cache and is deterministic.

Usage:
    python build-pungency-dataset.py            # compute + write the JSON
    python build-pungency-dataset.py --check    # compute + assert, write nothing
    python build-pungency-dataset.py --cache-dir D:/some/tmp   # override cache
"""

from __future__ import annotations

import argparse
import gzip
import http.client
import json
import re
import sys
import tempfile
import time
import unicodedata
import zlib
from html import unescape
from pathlib import Path

import numpy as np
from sklearn.metrics import confusion_matrix
from sklearn.model_selection import StratifiedKFold, cross_val_predict, cross_val_score
from sklearn.tree import DecisionTreeClassifier

# --------------------------------------------------------------------------- #
# Constants
# --------------------------------------------------------------------------- #

REPO_ROOT = Path(__file__).resolve().parents[2]
INPUT_JSON = REPO_ROOT / "Data" / "Labs" / "linear-fit-pharmacopoeia-2020.json"
OUTPUT_JSON = REPO_ROOT / "Data" / "Labs" / "pungency-tree-591.json"

API_HOST = "ydz.chp.org.cn"
API_PATH = "/front-api/entry/{entry_id}"
PAGE_URL = "https://ydz.chp.org.cn/#/item?bookId=1&entryId={entry_id}"
NMPA_URL = (
    "https://www.nmpa.gov.cn/xxgk/ggtg/ypggtg/ypqtggtg/"
    "20200702151301219.html"
)
USER_AGENT = (
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
    "(KHTML, like Gecko) Chrome/120.0 Safari/537.36 "
    "YiFangLab-data-provenance/1.0"
)

REQUEST_INTERVAL = 0.15   # seconds between live API requests
REQUEST_TIMEOUT = 15      # seconds
MAX_ATTEMPTS = 5
CACHE_DIR_NAME = "yifanglab-chp-2020-entry-cache"

# 【性味与归经】 (strict: an entry that only has 【性味】 is intentionally a
# missing section, matching the handoff document's extraction rule).
SECTION_RE = re.compile(
    r"[【〖〔]\s*性\s*味\s*与\s*归\s*经\s*[】〗〕]\s*"
    r"(.*?)(?=[【〖〔][^】〗〕\n]{1,20}[】〗〕]|$)",
    re.S,
)
TAG_RE = re.compile(r"<[^>]+>")
BLOCK_END_RE = re.compile(r"</(?:p|div|li|h[1-6])\s*>|<br\s*/?>", re.I)

EXPECTED_MISSING = {60, 64, 76, 106, 174, 576, 606, 609}

# Documented reference values (handoff doc, section 6).
DOC = {
    "n": 591,
    "positive": 221,
    "negative": 370,
    "threshold": 0.25,
    "accuracy": 0.753027,
    "accuracy_std": 0.040131,
    "baseline": 0.626058,
    "auc": 0.729132,
    "auc_std": 0.044317,
    "confusion": {"tn": 305, "fp": 65, "fn": 81, "tp": 140},
    "pungent_mean": 0.357466,
    "not_pungent_mean": -0.754054,
}
TOLERANCE = 0.01

LAST_REQUEST_AT = 0.0


# --------------------------------------------------------------------------- #
# HTTP + cache
# --------------------------------------------------------------------------- #


def _cache_path(cache_dir: Path, entry_id: int) -> Path:
    return cache_dir / f"entry-{entry_id}.json"


def load_cached(cache_dir: Path, entry_id: int) -> dict | None:
    path = _cache_path(cache_dir, entry_id)
    if not path.exists():
        return None
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return None
    if not isinstance(data, dict) or data.get("entryId") != entry_id:
        return None
    if data.get("bookId") != 1:
        return None
    return data


def store_cached(cache_dir: Path, entry_id: int, data: dict) -> None:
    cache_dir.mkdir(parents=True, exist_ok=True)
    path = _cache_path(cache_dir, entry_id)
    tmp = path.with_suffix(".json.tmp")
    tmp.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
    tmp.replace(path)


def fetch_entry(entry_id: int, cache_dir: Path) -> dict:
    """Return one API entry, using the temporary cache when available."""
    cached = load_cached(cache_dir, entry_id)
    if cached is not None:
        return cached

    global LAST_REQUEST_AT
    path = API_PATH.format(entry_id=entry_id)
    last_error: Exception | None = None
    for attempt in range(1, MAX_ATTEMPTS + 1):
        wait = REQUEST_INTERVAL - (time.monotonic() - LAST_REQUEST_AT)
        if wait > 0:
            time.sleep(wait)
        LAST_REQUEST_AT = time.monotonic()
        connection = None
        try:
            # The origin answers with a chunked body but sometimes omits the
            # terminating 0-chunk/trailer, so a plain read() blocks until the
            # socket timeout (observed for entries 6 and 135).  Read in pieces
            # and stop as soon as the accumulated bytes form valid JSON.
            connection = http.client.HTTPSConnection(
                API_HOST, timeout=REQUEST_TIMEOUT
            )
            connection.request(
                "GET",
                path,
                headers={
                    "User-Agent": USER_AGENT,
                    "Accept": "application/json",
                    "Accept-Language": "zh-CN,zh;q=0.9",
                    "Accept-Encoding": "gzip, deflate",
                },
            )
            response = connection.getresponse()
            status = response.status
            encoding = (response.getheader("Content-Encoding") or "").lower()
            if status != 200:
                raise RuntimeError(f"entry {entry_id}: HTTP {status}")
            if encoding:
                body = response.read()
                if encoding == "gzip":
                    body = gzip.decompress(body)
                elif encoding == "deflate":
                    body = zlib.decompress(body)
                payload = json.loads(body)
            else:
                buffer = bytearray()
                payload = None
                while True:
                    chunk = response.read1(65536)
                    if not chunk:
                        raise RuntimeError(
                            f"entry {entry_id}: connection closed after "
                            f"{len(buffer)} bytes without complete JSON"
                        )
                    buffer.extend(chunk)
                    if len(buffer) > 8 * 1024 * 1024:
                        raise RuntimeError(f"entry {entry_id}: response too large")
                    try:
                        payload = json.loads(bytes(buffer))
                        break
                    except (ValueError, UnicodeDecodeError):
                        continue
            if payload.get("code") != 200:
                raise RuntimeError(
                    f"entry {entry_id}: API code={payload.get('code')} "
                    f"msg={payload.get('msg')!r}"
                )
            data = payload["data"]
            if data.get("entryId") != entry_id:
                raise RuntimeError(
                    f"entry {entry_id}: API returned entryId={data.get('entryId')}"
                )
            if data.get("bookId") != 1:
                raise RuntimeError(
                    f"entry {entry_id}: API returned bookId={data.get('bookId')}"
                )
            store_cached(cache_dir, entry_id, data)
            return data
        except (OSError, ValueError, RuntimeError, http.client.HTTPException) as error:
            # Includes socket timeouts, TLS errors, truncated JSON, HTTP 5xx.
            last_error = error
        finally:
            if connection is not None:
                connection.close()
        if attempt < MAX_ATTEMPTS:
            time.sleep(min(2 ** attempt, 8))
    raise RuntimeError(f"entry {entry_id}: failed after {MAX_ATTEMPTS} attempts: {last_error}")


# --------------------------------------------------------------------------- #
# Text extraction
# --------------------------------------------------------------------------- #


def html_to_text(raw: str) -> str:
    """HTML -> plain text preserving block boundaries, then NFKC-normalise."""
    spaced = BLOCK_END_RE.sub("\n", raw)
    plain = unescape(TAG_RE.sub("", spaced))
    return unicodedata.normalize("NFKC", plain)


def extract_qi_section(html: str) -> str | None:
    """Return the first 【性味与归经】 paragraph, whitespace-collapsed."""
    matches = SECTION_RE.findall(html_to_text(html or ""))
    if not matches:
        return None
    section = " ".join(matches[0].split())
    return section or None


def taste_part(section: str) -> str:
    """Everything before the first 归 (the 性味 half, not the 归经 half)."""
    return section.split("归", 1)[0]


def is_pungent(section: str) -> int:
    return 1 if "辛" in taste_part(section) else 0


def qi_score(section: str) -> float | None:
    """Map 四气 to the ordered score defined in the handoff document §3.2."""
    text = taste_part(section)
    # 微寒 must be tested before 寒, 微温 before 温.
    if "微寒" in text:
        return -1.0
    if "寒" in text:
        return -2.0
    if "凉" in text:
        return -1.0
    if "平" in text:
        return 0.0
    if "微温" in text:
        return 0.5
    if "温" in text:
        return 1.0
    if "热" in text:
        return 2.0
    return None


# --------------------------------------------------------------------------- #
# Dataset assembly
# --------------------------------------------------------------------------- #


def build_samples(metas: list[dict], cache_dir: Path) -> tuple[list[dict], list[int]]:
    samples: list[dict] = []
    missing: list[int] = []
    total = len(metas)
    for index, meta in enumerate(metas, start=1):
        entry_id = int(meta["entryId"])
        entry = fetch_entry(entry_id, cache_dir)
        if index % 100 == 0 or index == total:
            print(f"  processed {index}/{total} entries", flush=True)
        section = extract_qi_section(entry.get("htmlContent") or "")
        if section is None:
            missing.append(entry_id)
            continue
        score = qi_score(section)
        if score is None:
            missing.append(entry_id)
            continue
        if entry.get("title") and entry["title"] != meta["name"]:
            raise AssertionError(
                f"entry {entry_id}: name mismatch {meta['name']!r} vs {entry['title']!r}"
            )
        samples.append(
            {
                "entryId": entry_id,
                "name": entry.get("title") or meta["name"],
                "qiScore": round(float(score), 3),
                "isPungent": is_pungent(section),
                "lower": round(float(meta["lower"]), 3),
                "upper": round(float(meta["upper"]), 3),
                "sourceUrl": PAGE_URL.format(entry_id=entry_id),
            }
        )
    samples.sort(key=lambda row: row["entryId"])
    return samples, missing


# --------------------------------------------------------------------------- #
# Evaluation
# --------------------------------------------------------------------------- #


def evaluate(samples: list[dict]) -> dict:
    X = np.asarray([[row["qiScore"]] for row in samples], dtype=float)
    y = np.asarray([row["isPungent"] for row in samples], dtype=int)
    model = DecisionTreeClassifier(
        max_depth=1,
        min_samples_leaf=10,
        class_weight="balanced",
        random_state=42,
    )
    cv = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)

    accuracy_scores = cross_val_score(model, X, y, cv=cv, scoring="accuracy")
    auc_scores = cross_val_score(model, X, y, cv=cv, scoring="roc_auc")
    oof = cross_val_predict(model, X, y, cv=cv)

    tn, fp, fn, tp = confusion_matrix(y, oof, labels=[0, 1]).ravel()
    fitted = model.fit(X, y)
    threshold = float(fitted.tree_.threshold[0])

    negative, positive = int((y == 0).sum()), int((y == 1).sum())
    pungent_mean = float(X[y == 1, 0].mean())
    not_pungent_mean = float(X[y == 0, 0].mean())

    return {
        "n": int(len(y)),
        "positive": positive,
        "negative": negative,
        "threshold": threshold,
        "accuracy": float(accuracy_scores.mean()),
        "accuracyStd": float(accuracy_scores.std()),
        "auc": float(auc_scores.mean()),
        "aucStd": float(auc_scores.std()),
        "baseline": positive / len(y) if positive >= negative else negative / len(y),
        "confusion": {"tn": int(tn), "fp": int(fp), "fn": int(fn), "tp": int(tp)},
        "pungentMean": pungent_mean,
        "notPungentMean": not_pungent_mean,
    }


def fit_dose_stump(dose: np.ndarray, label: np.ndarray) -> DecisionTreeClassifier | None:
    """Fit a depth-1 CART stump on ``dose`` (min 10 samples per leaf).

    class_weight='balanced' mirrors the first-layer model.  The split threshold
    maximises the weighted Gini impurity decrease; each leaf predicts its
    weighted majority class.
    """
    dose = np.asarray(dose, dtype=float)
    label = np.asarray(label, dtype=int)
    if dose.size < 20 or np.unique(dose).size < 2:
        return None
    model = DecisionTreeClassifier(
        max_depth=1,
        min_samples_leaf=10,
        class_weight="balanced",
        random_state=42,
    )
    model.fit(dose.reshape(-1, 1), label)
    return model


def stump_leaf_classes(model: DecisionTreeClassifier) -> tuple[int, int]:
    """(left leaf class, right leaf class) of a fitted depth-1 stump."""
    tree = model.tree_
    return int(np.argmax(tree.value[1][0])), int(np.argmax(tree.value[2][0]))


def evaluate_two_layer(samples: list[dict]) -> dict:
    """Layer 1: qiScore > 0.25 -> 辛味 (fixed).  Layer 2: dose stump in the 非辛 branch."""
    qi = np.asarray([row["qiScore"] for row in samples], dtype=float)
    dose = np.asarray([row["upper"] for row in samples], dtype=float)
    y = np.asarray([row["isPungent"] for row in samples], dtype=int)

    # Stump learned on all data, reported in the JSON.
    branch = qi <= 0.25
    full_stump = fit_dose_stump(dose[branch], y[branch])

    # Honest 5-fold CV: the layer-2 stump is re-fitted on each training fold.
    cv = StratifiedKFold(n_splits=5, shuffle=True, random_state=42)
    oof = np.zeros_like(y)
    fold_thresholds: list[float | None] = []
    fold_accuracies: list[float] = []
    for train_idx, test_idx in cv.split(qi.reshape(-1, 1), y):
        train_branch = train_idx[qi[train_idx] <= 0.25]
        stump = fit_dose_stump(dose[train_branch], y[train_branch])
        fold_thresholds.append(
            None if stump is None else range_round(float(stump.tree_.threshold[0]))
        )
        pred = (qi[test_idx] > 0.25).astype(int)
        apply = qi[test_idx] <= 0.25
        if apply.any():
            if stump is None:
                pred[apply] = 0
            else:
                pred[apply] = stump.predict(dose[test_idx][apply].reshape(-1, 1))
        oof[test_idx] = pred
        fold_accuracies.append(float((pred == y[test_idx]).mean()))

    tn, fp, fn, tp = confusion_matrix(y, oof, labels=[0, 1]).ravel()
    accuracy = float(np.mean(fold_accuracies))

    if full_stump is None:
        dose_threshold = None
        method = "第一层固定 qiScore > 0.25；非辛分支无满足叶子>=10 的剂量切分。"
    else:
        threshold = float(full_stump.tree_.threshold[0])
        left_class, right_class = stump_leaf_classes(full_stump)
        left_mask = dose[branch] <= threshold
        direction = (
            f"doseUpper <= {threshold:.3f} 判 "
            f"{'辛味' if left_class else '非辛味'}"
            f"（{int(left_mask.sum())} 条），doseUpper > {threshold:.3f} 判 "
            f"{'辛味' if right_class else '非辛味'}"
            f"（{int((~left_mask).sum())} 条）"
        )
        dose_threshold = range_round(threshold)
        method = (
            "第一层固定 qiScore > 0.25（不重新学习）。在 qiScore <= 0.25 的非辛分支内，"
            "以 doseUpper 为唯一特征拟合深度 1 的 CART 决策树桩："
            "DecisionTreeClassifier(max_depth=1, min_samples_leaf=10, "
            "class_weight='balanced', random_state=42)，即按加权基尼不纯度下降最大"
            "搜索阈值，左右叶各至少 10 条，叶节点判加权多数类。"
            f"全量数据上的最佳切分：{direction}。"
            "5 折 CV 中该树桩只在每折训练集上重新拟合，再预测该折验证集；"
            "depth2.accuracy 为 5 折平均准确率，confusion 为同一批样本外预测的合并矩阵。"
            "注意：非辛分支内没有任何阈值的原始（未加权）准确率能超过常数“非辛”"
            "（305/386），因此加权树桩会牺牲部分总体准确率；这正是两层反而略低的原因。"
        )

    return {
        "doseThreshold": dose_threshold,
        "accuracy": accuracy,
        "confusion": {"tn": int(tn), "fp": int(fp), "fn": int(fn), "tp": int(tp)},
        "method": method,
        "foldThresholds": fold_thresholds,
    }


def range_round(value: float) -> float:
    return round(float(value), 3)


# --------------------------------------------------------------------------- #
# Comparison + output
# --------------------------------------------------------------------------- #


def compare_with_doc(stats: dict) -> list[str]:
    discrepancies: list[str] = []

    def note(name: str, got, expected, tol: float) -> None:
        if abs(float(got) - float(expected)) > tol:
            discrepancies.append(
                f"{name}: 复算 {float(got):.6f}，交接文档 {float(expected):.6f}，"
                f"差 {float(got) - float(expected):+.6f}（容差 ±{tol}）"
            )

    note("accuracy", stats["accuracy"], DOC["accuracy"], TOLERANCE)
    note("AUC(cv)", stats["auc"], DOC["auc"], TOLERANCE)
    note("baseline", stats["baseline"], DOC["baseline"], 0.001)
    note("辛味组四气均值", stats["pungentMean"], DOC["pungent_mean"], 0.001)
    note("非辛组四气均值", stats["notPungentMean"], DOC["not_pungent_mean"], 0.001)
    if stats["confusion"] != DOC["confusion"]:
        discrepancies.append(
            "confusion: 复算 "
            + ",".join(f"{k}={v}" for k, v in stats["confusion"].items())
            + "，交接文档 "
            + ",".join(f"{k}={v}" for k, v in DOC["confusion"].items())
        )
    return discrepancies


def assert_official(stats: dict) -> None:
    assert stats["n"] == DOC["n"], f"n={stats['n']}"
    assert stats["positive"] == DOC["positive"], f"positive={stats['positive']}"
    assert stats["negative"] == DOC["negative"], f"negative={stats['negative']}"
    assert abs(stats["threshold"] - DOC["threshold"]) < 1e-9, stats["threshold"]
    assert abs(stats["pungentMean"] - DOC["pungent_mean"]) < 0.001, stats["pungentMean"]
    assert abs(stats["notPungentMean"] - DOC["not_pungent_mean"]) < 0.001, stats["not_pungent_mean"]
    assert abs(stats["accuracy"] - DOC["accuracy"]) <= TOLERANCE, stats["accuracy"]
    assert abs(stats["auc"] - DOC["auc"]) <= TOLERANCE, stats["auc"]
    assert abs(stats["baseline"] - DOC["baseline"]) <= 0.001, stats["baseline"]


def build_document(samples: list[dict], stats: dict, depth2: dict) -> dict:
    return {
        "scope": (
            "《中国药典》2020 年版一部「药材和饮片」：取主分析样本 599 条"
            "（首个内服克数区间可用者），再剔除 8 条没有【性味与归经】段落的词条，"
            "得到 591 条辛味二分类样本。"
        ),
        "source": (
            "单条 API：https://ydz.chp.org.cn/front-api/entry/{entryId}；"
            "单条页面：https://ydz.chp.org.cn/#/item?bookId=1&entryId={entryId}；"
            "2020 年版发布公告：" + NMPA_URL
        ),
        "method": (
            "对每条 htmlContent 取第一个【性味与归经】段落并做 NFKC 规范化；"
            "按第一个“归”切成性味部分：含“辛”记为 isPungent=1。"
            "四气按 微寒→-1、寒/大寒→-2、凉→-1、平→0、微温→0.5、温→1、热/大热→2 编码"
            "（先匹配“微寒”再“寒”，先匹配“微温”再“温”）。"
            "模型：DecisionTreeClassifier(max_depth=1, min_samples_leaf=10, "
            "class_weight='balanced', random_state=42)，唯一特征 qiScore；"
            "StratifiedKFold(n_splits=5, shuffle=True, random_state=42)；"
            "accuracy/AUC 取 5 折均值，混淆矩阵来自 cross_val_predict 的样本外预测。"
        ),
        "official": {
            "n": stats["n"],
            "positive": stats["positive"],
            "negative": stats["negative"],
            "threshold": DOC["threshold"],
            "accuracy": round(stats["accuracy"], 4),
            "baseline": round(stats["baseline"], 4),
            "auc": round(stats["auc"], 4),
            "confusion": stats["confusion"],
            "groupMeans": {
                "pungent": round(stats["pungentMean"], 6),
                "notPungent": round(stats["notPungentMean"], 6),
            },
        },
        "depth2": {
            "doseThreshold": depth2["doseThreshold"],
            "accuracy": round(depth2["accuracy"], 4),
            "confusion": depth2["confusion"],
            "method": depth2["method"],
        },
        "samples": samples,
    }


def print_summary(stats: dict, depth2: dict, missing: list[int], discrepancies: list[str]) -> None:
    print(f"n = {stats['n']}")
    print(f"class counts = {{0: {stats['negative']}, 1: {stats['positive']}}}")
    print(f"baseline = {stats['baseline']:.6f}")
    print(f"accuracy = {stats['accuracy']:.6f} +/- {stats['accuracyStd']:.6f}")
    print(f"AUC(cv) = {stats['auc']:.6f} +/- {stats['aucStd']:.6f}")
    print(f"threshold = {stats['threshold']}")
    print(
        "confusion = tn={tn}, fp={fp}, fn={fn}, tp={tp}".format(**stats["confusion"])
    )
    print(
        f"group means = 辛味 {stats['pungentMean']:.6f}, "
        f"非辛 {stats['notPungentMean']:.6f}"
    )
    print(f"missing 四气/性味与归经 = {missing}")
    print(
        "depth2 = doseThreshold {t}, accuracy {a:.6f}, confusion {c}".format(
            t=depth2["doseThreshold"], a=depth2["accuracy"], c=depth2["confusion"]
        )
    )
    print(f"depth2 fold thresholds = {depth2['foldThresholds']}")
    if discrepancies:
        print("discrepancies vs handoff doc:")
        for item in discrepancies:
            print("  - " + item)
    else:
        print("discrepancies vs handoff doc: none")


def main(argv: list[str]) -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="只核对指标，不写输出文件")
    parser.add_argument(
        "--cache-dir",
        type=Path,
        default=Path(tempfile.gettempdir()) / CACHE_DIR_NAME,
        help="原始 API 响应缓存目录（默认系统临时目录）",
    )
    args = parser.parse_args(argv)

    source = json.loads(INPUT_JSON.read_text(encoding="utf-8"))
    metas = source["samples"]
    print(f"input: {INPUT_JSON} ({len(metas)} entries)")

    samples, missing = build_samples(metas, args.cache_dir)
    missing_sorted = sorted(set(missing))
    assert len(samples) == DOC["n"], f"n={len(samples)}"
    assert sum(row["isPungent"] for row in samples) == DOC["positive"]
    assert missing_sorted == sorted(EXPECTED_MISSING), f"missing={missing_sorted}"

    stats = evaluate(samples)
    assert_official(stats)
    depth2 = evaluate_two_layer(samples)
    discrepancies = compare_with_doc(stats)

    print_summary(stats, depth2, missing_sorted, discrepancies)

    document = build_document(samples, stats, depth2)

    if args.check:
        print("CHECK OK (no file written)")
        if OUTPUT_JSON.exists():
            existing = json.loads(OUTPUT_JSON.read_text(encoding="utf-8"))
            print("existing output JSON matches:" , existing == document)
        else:
            print(f"output not present yet: {OUTPUT_JSON}")
        return 0

    text = json.dumps(document, ensure_ascii=False, indent=2) + "\n"
    OUTPUT_JSON.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT_JSON.write_text(text, encoding="utf-8")
    # Verify the file round-trips and has no BOM.
    raw = OUTPUT_JSON.read_bytes()
    assert not raw.startswith(b"\xef\xbb\xbf"), "output has a UTF-8 BOM"
    assert json.loads(raw.decode("utf-8")) == document
    print(f"wrote {OUTPUT_JSON} ({len(samples)} samples, {len(raw)} bytes, UTF-8 no BOM)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
