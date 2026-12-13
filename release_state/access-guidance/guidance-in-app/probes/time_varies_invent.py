"""Invents per-day times for UBC's "Time varies" sections (Winter Term 1 demo data) and checks the result.

Usage: py -3.11 -I time_varies_invent.py <original import csv> <new import csv>

The times below were designed by hand (Opus, 2026-12-12) under the rules in the item notes ("Time varies: invented
times"): weekly hours from the calendar hours code (else the stored amount), meetings only on UBC's listed days,
UBC's standard starts, second-year programs as cohorts, third year and up all-fit. Sections not listed keep UBC's
stored time. Every changed section gains the tag "Invented time"; all keep "Time varies".
"""
import csv, collections, itertools, re, sys

SRC, DST = sys.argv[1], sys.argv[2]

# (course, section) -> [(days, begin, end), ...], one tuple per meeting row.
INVENTED = {
    # CHBE-Y2 / CHML-Y2. Matches its code (3-0-0) but its Tuesday ran into a teacher's CHBE362 lab: Tuesday moved.
    ("CHBE201", "103"): [("T", "12:30", "14:00"), ("F", "13:00", "14:30")],
    # MECH-Y4-NAME. Matches its code (3-0-0) but its Monday ran into the teacher's MECH426: Monday moved.
    ("CIVL435", "101"): [("M", "12:30", "14:00"), ("W", "15:30", "17:00")],
    # MECH-Y2, weeks 1-4 only. Code 1-3-3 is per week of a full term; a 4-week course fits its term's 13 lecture
    # hours into its 4 weeks (about 3 a week), on mornings its teachers are free.
    ("MECH220", "101"): [("T,R", "09:30", "11:00")],
    # CHBE-Y3 / CHML-Y3. Code 4-0-2*: 4 lecture hours.
    ("CHBE352", "101"): [("T,R", "12:30", "14:00"), ("M", "12:00", "13:00")],
    # CHBE-Y4 / CHML-Y4 capstones. Code 2-0-4: lecture 2 h, studio 4 h, never overlapping.
    # The two share all six teachers and UBC stores identical times, so they meet together (co-scheduled).
    ("CHBE453", "001"): [("T", "13:00", "14:00"), ("F", "12:00", "13:00")],
    ("CHBE453", "T0A"): [("T", "14:00", "16:00"), ("F", "13:00", "15:00")],
    ("CHBE454", "001"): [("T", "13:00", "14:00"), ("F", "12:00", "13:00")],
    ("CHBE454", "T0A"): [("T", "14:00", "16:00"), ("F", "13:00", "15:00")],
    # CHBE-Y4-TE. Code 2-0-2: 2 lecture hours, away from CHBE411/431.
    ("CHBE476", "101"): [("M", "10:00", "11:00"), ("W", "12:00", "13:00")],
    # CIVL-Y3. Code 2-0-2: tutorial 2 h, away from CIVL315's Friday lecture.
    ("CIVL303", "T1A"): [("T", "12:30", "13:30"), ("F", "12:00", "13:00")],
    # CPEN-Y4-TE. Code 3-0-1: 3 lecture hours, away from CPEN442.
    ("CPEN416", "101"): [("M", "12:00", "13:00"), ("T,R", "11:00", "12:00")],
    # ELEC-Y4-TE. No code: the stored 3 h, away from ELEC451.
    ("ELEC400O", "O_101"): [("T,R", "15:00", "16:00"), ("W", "11:00", "12:00")],
    # ELEC-Y4-BIO. Code 2-6-0: lab 6 h, after ELEC494's lecture and away from ELEC471.
    ("ELEC494", "L1A"): [("T,R", "15:00", "17:00"), ("F", "10:00", "12:00")],
    # ENPH-Y4. Code 1-3-0: 1 lecture hour.
    ("ENPH459", "001"): [("F", "11:00", "12:00")],
    # ENVE-Y4 capstone. Code 2-0-4: lecture 2 h, two studios of 4 h, away from EOSC329.
    ("ENVE401", "001"): [("T", "13:00", "14:00"), ("F", "09:00", "10:00")],
    ("ENVE401", "T0A"): [("T", "08:00", "10:00"), ("F", "13:00", "15:00")],
    ("ENVE401", "T0B"): [("W", "16:00", "18:00"), ("R", "08:00", "10:00")],
    # IGEN-Y2. Code 1-4-0: 1 lecture hour.
    ("IGEN230", "001"): [("W", "11:00", "12:00")],
    # IGEN-Y3. Code 1-4: lecture 1 h, lab 4 h; kept clear of MECH221 (shared instructor).
    ("IGEN330", "001"): [("M", "12:00", "13:00")],
    ("IGEN330", "L0A"): [("M", "13:00", "15:00"), ("T", "12:00", "14:00")],
    # MANU-Y2. Code 2-2-0: 2 lecture hours, moved off MANU261's 13:00 (MANU261 keeps its time).
    ("MANU231", "101"): [("W", "11:00", "12:00"), ("F", "15:00", "16:00")],
    # MANU-Y4. Code 1-4-0: lecture 1 h, two labs of 4 h, away from MECH491.
    ("MANU430", "001"): [("F", "12:00", "13:00")],
    ("MANU430", "L0A"): [("W", "14:00", "16:00"), ("F", "13:00", "15:00")],
    ("MANU430", "L0B"): [("F", "08:00", "12:00")],
    # MECH 2 (weeks 5-15), cohorts A-D. Code 11-2-1. Real and kept: MECH224 101 M,W 11:00; MECH226 T0C M, T0D T,
    # T0A W, T0B R, all 14:00. Cohort X = lab L1X + tutorial T1X + discussion T0X fit; labs and tutorials sit on other
    # cohorts' days, against their
    # discussion hour or lab, so some mixes clash. All five teachers are listed on every section; one of them teaches
    # MECH360, MECH224 and MECH260 on M,W 9:30-14:30 and another ELEC205 L1C on W 12:00 (odd weeks), so MECH221
    # keeps clear of those.
    ("MECH221", "101"): [("T", "09:00", "12:00"), ("R,F", "08:00", "12:00")],
    ("MECH221", "L1A"): [("M", "15:00", "17:00")],
    ("MECH221", "L1B"): [("T", "14:00", "16:00")],
    ("MECH221", "L1C"): [("W", "15:00", "17:00")],
    ("MECH221", "L1D"): [("R", "14:00", "16:00")],
    ("MECH221", "T1A"): [("R", "13:00", "14:00")],
    ("MECH221", "T1B"): [("M", "15:00", "16:00")],
    ("MECH221", "T1C"): [("R", "14:00", "15:00")],
    ("MECH221", "T1D"): [("W", "15:00", "16:00")],
    # MECH-Y4-TE. No code: the stored 3 h, away from MECH456/477 and MECH431.
    ("MECH410Q", "Q_101"): [("T", "16:00", "17:00"), ("W", "09:00", "10:00"), ("R", "13:00", "14:00")],
    # MECH-Y4-TE. Code 3-0-1: 3 lecture hours, away from MECH410D/436/477 and MECH431.
    ("MECH460", "101"): [("T,R", "08:00", "09:00"), ("F", "11:00", "12:00")],
    # MINE-Y4 capstone. Code 2-2-0: 2 lecture hours, away from MINE402/432.
    ("MINE491", "001"): [("M", "11:00", "12:00"), ("F", "11:00", "12:00")],
}
# Calendar weekly hours each changed section should have (stored amount where the course has no code).
EXPECTED_HOURS = {
    ("CHBE352", "101"): 4, ("CHBE201", "103"): 3, ("CIVL435", "101"): 3, ("MECH220", "101"): 3, ("CHBE453", "001"): 2, ("CHBE453", "T0A"): 4, ("CHBE454", "001"): 2,
    ("CHBE454", "T0A"): 4, ("CHBE476", "101"): 2, ("CIVL303", "T1A"): 2, ("CPEN416", "101"): 3,
    ("ELEC400O", "O_101"): 3, ("ELEC494", "L1A"): 6, ("ENPH459", "001"): 1, ("ENVE401", "001"): 2,
    ("ENVE401", "T0A"): 4, ("ENVE401", "T0B"): 4, ("IGEN230", "001"): 1, ("IGEN330", "001"): 1,
    ("IGEN330", "L0A"): 4, ("MANU231", "101"): 2, ("MANU430", "001"): 1, ("MANU430", "L0A"): 4,
    ("MANU430", "L0B"): 4, ("MECH221", "101"): 11, ("MECH410Q", "Q_101"): 3, ("MECH460", "101"): 3,
    ("MINE491", "001"): 2,
    **{("MECH221", s): 2 for s in ("L1A", "L1B", "L1C", "L1D")},
    **{("MECH221", s): 1 for s in ("T1A", "T1B", "T1C", "T1D")},
}
NEW_TAG = "Invented time"
SECOND_YEAR = re.compile(r"-Y2$")

with open(SRC, encoding="utf-8-sig", newline="") as fh:
    reader = csv.DictReader(fh)
    header = reader.fieldnames
    rows = list(reader)


def key(r):
    return (r["Subject"] + r["Course Number"], r["Section Code"])


def tags(r):
    return [t.strip() for t in r["Tags"].split(";") if t.strip()]


# ── Write the new file ────────────────────────────────────────────────────────
missing = set(INVENTED) - {key(r) for r in rows}
assert not missing, f"not in the file: {missing}"
out = []
for r in rows:
    k = key(r)
    if k not in INVENTED:
        out.append(r)
        continue
    assert "Time varies" in tags(r), f"{k} is not a Time varies section"
    listed = set(r["Meeting Days"].split(","))
    for i, (days, begin, end) in enumerate(INVENTED[k]):
        assert set(days.split(",")) <= listed, f"{k}: {days} not within UBC's days {r['Meeting Days']}"
        row = dict(r) if i == 0 else {h: "" for h in header}
        for h in ("Academic Year", "Term", "Subject", "Course Number", "Section Code"):
            row[h] = r[h]
        row.update({"Meeting Days": days, "Begin": begin, "End": end, "Frequency": r["Frequency"]})
        if i == 0:
            row["Tags"] = ";".join(tags(r) + [NEW_TAG])
        out.append(row)
with open(DST, "w", encoding="utf-8", newline="") as fh:
    w = csv.DictWriter(fh, fieldnames=header, lineterminator="\n")
    w.writeheader()
    w.writerows(out)


# ── Model: sections with their meetings ──────────────────────────────────────
def mins(s):
    h, m = s.split(":")
    return int(h) * 60 + int(m)


def weeks(f):
    if not f:
        return frozenset(range(1, 16))
    if f in ("odd", "even"):
        return frozenset(range(1 if f == "odd" else 2, 16, 2))
    a, b = f.split("-")
    return frozenset(range(int(a), int(b) + 1))


def model(rowlist):
    """Section key -> dict(info, meetings[(day, start, end, weeks)])."""
    secs = {}
    for r in rowlist:
        k = key(r)
        if k not in secs:
            secs[k] = {"type": r["Section Type"], "tags": tags(r), "instr": [p.strip() for p in r["Instructor(s)"].split(";") if p.strip()], "m": []}
        if r["Meeting Days"]:
            for d in r["Meeting Days"].split(","):
                secs[k]["m"].append((d, mins(r["Begin"]), mins(r["End"]), weeks(r["Frequency"])))
    return secs


def clash(a, b):
    return any(da == db and wa & wb and sa < eb and sb < ea for da, sa, ea, wa in a["m"] for db, sb, eb, wb in b["m"])


def hours(s):
    return sum(e - b for _, b, e, _ in s["m"]) / 60


old, new = model(rows), model(out)
say = print

say("== Changed sections: weekly hours (listed) against the calendar")
for k in INVENTED:
    h = hours(new[k])
    flag = "" if abs(h - EXPECTED_HOURS[k]) < 0.01 else f"   <-- expected {EXPECTED_HOURS[k]}"
    say(f"  {k[0]} {k[1]:<6} {h:g} h{flag}")


def programs(secs):
    p = collections.defaultdict(list)
    for k, s in secs.items():
        for t in s["tags"]:
            if t not in ("Time varies", NEW_TAG):
                p[t].append(k)
    return p


def full_slates(secs, members, cap=2_000_000):
    """Counts choices of one section per (course, type) with no clash; stops at cap."""
    comps = collections.defaultdict(list)
    for k in members:
        comps[(k[0], secs[k]["type"])].append(k)
    order = sorted(comps.values(), key=len)
    count = 0

    def go(i, chosen):
        nonlocal count
        if count >= cap:
            return
        if i == len(order):
            count += 1
            return
        for k in order[i]:
            if all(not clash(secs[k], secs[c]) for c in chosen):
                go(i + 1, chosen + [k])

    go(0, [])
    return count


progs_old, progs_new = programs(old), programs(new)
affected = sorted(t for t, ks in progs_new.items() if any("Time varies" in new[k]["tags"] for k in ks))
say("\n== Program tags with a Time varies section: full slates before -> after (TE tags list electives, not a slate)")
for t in affected:
    b, a = full_slates(old, progs_old[t]), full_slates(new, progs_new[t])
    say(f"  {t:<14} {b:>9,} -> {a:>9,}")

say("\n== Clashes inside a program tag that involve a changed section")
for t in affected:
    ks = progs_new[t]
    for k1, k2 in itertools.combinations(ks, 2):
        if (k1 in INVENTED or k2 in INVENTED) and not (k1[0] == k2[0] and new[k1]["type"] == new[k2]["type"]) and clash(new[k1], new[k2]):
            note = "  (second year: cohort design)" if SECOND_YEAR.search(t) else ""
            say(f"  {t:<14} {k1[0]} {k1[1]} x {k2[0]} {k2[1]}{note}")

say("\n== MECH 2 cohorts: lab x tutorial x discussion, with the lecture and MECH224 101")
fixed = [("MECH221", "101"), ("MECH224", "101")]
fits = []
for L, T, D in itertools.product("ABCD", repeat=3):
    pick = fixed + [("MECH221", f"L1{L}"), ("MECH221", f"T1{T}"), ("MECH226", f"T0{D}")]
    ok = all(not clash(new[x], new[y]) for x, y in itertools.combinations(pick, 2))
    fits.append((L, T, D, ok))
say(f"  {sum(ok for *_, ok in fits)} of 64 combinations fit; same-letter cohorts: " +
    ", ".join(f"{L}{'ok' if ok else ' CLASH'}" for L, T, D, ok in fits if L == T == D))

say("\n== Instructor overlaps involving a Time varies section (other courses; team-taught sections of one course "
    "skipped; identical meetings = co-scheduled)")
seen = set()
for k, s1 in new.items():
    if "Time varies" not in s1["tags"]:
        continue
    for k2, s2 in new.items():
        if k2[0] == k[0] or (k2, k) in seen:
            continue
        shared = set(s1["instr"]) & set(s2["instr"])
        if shared and clash(s1, s2):
            seen.add((k, k2))
            kind = "co-scheduled" if sorted(s1["m"]) == sorted(s2["m"]) else "OVERLAP"
            where = "changed" if k in INVENTED else "UBC time"
            say(f"  {kind:<12} {k[0]} {k[1]} ({where}) x {k2[0]} {k2[1]}: {len(shared)} shared")  # no names: public repo
say("\nWrote " + DST)
