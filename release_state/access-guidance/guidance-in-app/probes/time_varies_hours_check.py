"""Compares each "Time varies" section's stored weekly hours with its course's calendar hours code.

Usage: py -3.11 -I hours_check.py <import csv> <out dir>
Fetches UBC's public JSON:API (term 1453, Vancouver) once per subject and caches the pages in <out dir>.
"""
import csv, json, os, re, sys, urllib.parse, urllib.request

CSV_PATH, OUT = sys.argv[1], sys.argv[2]
API = "https://courses.students.ubc.ca/jsonapi/node/section"
TERM = 1453
os.makedirs(OUT, exist_ok=True)

rows = [r for r in csv.DictReader(open(CSV_PATH, encoding="utf-8-sig")) if "Time varies" in r["Tags"]]
subjects = sorted({r["Subject"] for r in rows})


def fetch_subject(subj):
    """Returns (sections, included-by-id) for one subject, cached on disk."""
    cache = os.path.join(OUT, f"{subj}.json")
    if os.path.exists(cache):
        d = json.load(open(cache, encoding="utf-8"))
        return d["data"], d["included"]
    params = {
        "filter[field_course.field_subject.field_subject_code]": f"{subj}_V",
        "filter[field_academic_term.meta.drupal_internal__target_id]": str(TERM),
        "include": "field_course,field_instructional_method",
        "fields[node--section]": "field_section_number,field_days,field_start_time,field_end_time,field_time_varies,field_course,field_instructional_method",
        "fields[node--course]": "title,field_course_code,body",
        "fields[taxonomy_term--instructional_method]": "name",
        "page[limit]": "50",
    }
    url = API + "?" + urllib.parse.urlencode(params)
    data, included = [], {}
    while url:
        req = urllib.request.Request(url, headers={"User-Agent": "schedule-data-check"})
        with urllib.request.urlopen(req, timeout=60) as resp:
            page = json.load(resp)
        data += page.get("data", [])
        for inc in page.get("included", []):
            included[inc["id"]] = inc
        url = page.get("links", {}).get("next", {}).get("href")
    json.dump({"data": data, "included": included}, open(cache, "w", encoding="utf-8"))
    return data, included


def hours_code(body):
    """Returns the hours code text inside [...] of a course description, or None."""
    m = re.search(r"\[\s*(\d[^\]]*)\]", body or "")
    return m.group(1) if m else None


def part_hours(code, part):
    """Weekly hours of one part of a term-1 code ('11-2-1'); an asterisk halves it (every other week)."""
    term1 = [t.strip() for t in re.split(r"[;,]", code) if t.strip()][0]
    parts = term1.split("-")
    if part >= len(parts):
        return None
    p = parts[part].strip()
    num = re.match(r"[\d.]+", p)
    if not num:
        return None
    h = float(num.group())
    return h / 2 if "*" in p else h


def mins(s):
    h, m = s.split(":")
    return int(h) * 60 + int(m)


by_key = {}
for subj in subjects:
    data, inc = fetch_subject(subj)
    for s in data:
        a = s["attributes"]
        course = inc[s["relationships"]["field_course"]["data"]["id"]]["attributes"]
        mref = s["relationships"]["field_instructional_method"]["data"]
        method = inc[mref["id"]]["attributes"]["name"] if mref and mref["id"] in inc else ""
        code = course["field_course_code"].replace("_V", "")
        by_key[(code.replace(" ", ""), a["field_section_number"])] = (course, method, a)

PART_NAME = ["lecture", "lab", "tutorial"]
print(f"{'section':<20}{'type':<12}{'code':<14}{'part':<9}{'calendar':>9}{'stored':>8}  verdict")
for r in rows:
    key = (r["Subject"] + r["Course Number"], r["Section Code"])
    hit = by_key.get(key)
    stored = len(r["Meeting Days"].split(",")) * (mins(r["End"]) - mins(r["Begin"])) / 60 if r["Meeting Days"] else 0
    name = f"{key[0]} {key[1]}"
    if not hit:
        print(f"{name:<20}{'?':<12}{'not in API':<14}")
        continue
    course, method, a = hit
    code = hours_code(course.get("body") and course["body"].get("value"))
    letter = re.sub(r"^[A-Z]_", "", key[1])[0]
    part = (0 if re.fullmatch(r"lecture", method, re.I) else 1 if re.fullmatch(r"laboratory", method, re.I)
            else 2 if re.fullmatch(r"discussion|tutorial", method, re.I) else 1 if letter == "L" else 2 if letter == "T" else 0)
    cal = part_hours(code, part) if code else None
    if cal is None:
        verdict = "no code" if not code else "code has no such part"
    elif abs(cal - stored) < 0.01:
        verdict = "matches"
    else:
        verdict = f"off by {stored - cal:+g} h"
    print(f"{name:<20}{method[:11]:<12}{(code or '-')[:13]:<14}{PART_NAME[part]:<9}{('-' if cal is None else f'{cal:g}'):>9}{stored:>8g}  {verdict}")
