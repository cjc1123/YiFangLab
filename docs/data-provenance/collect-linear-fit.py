import concurrent.futures
from html import unescape
import json
from pathlib import Path
import re
import sys
import threading
import time
import unicodedata
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

api = "https://ydz.chp.org.cn/front-api/"
path = Path(sys.argv[1])
lock = threading.Lock()
next_start = 0.0
section_pattern = re.compile(
    r"[【〖〔]\s*用法(?:与)?用量\s*[】〗〕]\s*(.*?)(?=[【〖〔][^】〗〕\n]{1,20}[】〗〕]|$)",
    re.S,
)

def get(route):
    global next_start
    for attempt in range(4):
        with lock:
            now = time.monotonic()
            start_at = max(next_start, now)
            next_start = start_at + 0.29
        time.sleep(max(0, start_at - time.monotonic()))
        try:
            request = Request(api + route, headers={"Accept": "application/json"})
            with urlopen(request, timeout=12) as response:
                result = json.load(response)
            if result.get("code") != 200:
                raise RuntimeError((route, result.get("code"), result.get("msg")))
            return result["data"]
        except (HTTPError, URLError, TimeoutError) as error:
            if isinstance(error, HTTPError) and error.code not in (429, 500, 502, 503, 504):
                raise
            if attempt == 3:
                raise
            retry_after = getattr(error, "headers", {}).get("Retry-After") if isinstance(error, HTTPError) else None
            time.sleep(float(retry_after) if (retry_after or "").isdigit() else 2 ** (attempt + 1))

def read_entry(meta):
    entry = get(f"entry/{meta['id']}")
    assert entry["entryId"] == meta["id"] and entry["bookId"] == 1
    assert entry["directoryId"] == 9 and entry["title"] == meta["title"]
    raw = entry.get("htmlContent") or ""
    spaced = re.sub(r"</(?:p|div|li|h[1-6])\s*>|<br\s*/?>", "\n", raw, flags=re.I)
    plain = unicodedata.normalize("NFKC", unescape(re.sub(r"<[^>]+>", "", spaced)))
    sections = [" ".join(value.split()) for value in section_pattern.findall(plain)]
    return dict(id=meta["id"], name=entry["title"], sections=sections)

directory = get("children?bookId=1&directoryId=9")
assert directory["directory"]["title"] == "药材和饮片"
items = directory["children"]
assert len(items) == len({item["id"] for item in items}) == 616

done = set()
if path.exists():
    with path.open(encoding="utf-8") as f:
        done.update(json.loads(line)["id"] for line in f)
print(f"Official directory: {len(items)} entries; {len(done)} collected earlier.", flush=True)
errors = []
with path.open("a", encoding="utf-8") as f, concurrent.futures.ThreadPoolExecutor(max_workers=3) as workers:
    pending = {workers.submit(read_entry, item): item for item in items if item["id"] not in done}
    for future in concurrent.futures.as_completed(pending):
        try:
            entry = future.result()
            f.write(json.dumps(entry, ensure_ascii=False) + "\n")
            f.flush()
            done.add(entry["id"])
            if len(done) % 100 == 0 or len(done) == len(items):
                print(f"{len(done)}/{len(items)} checked", flush=True)
        except Exception as error:
            errors.append((pending[future]["id"], str(error)))
if errors:
    raise SystemExit(f"Unverified entries: {errors}")
