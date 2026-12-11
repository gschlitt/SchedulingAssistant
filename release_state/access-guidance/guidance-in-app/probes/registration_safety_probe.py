"""Brute-force checks of the registration-safety examples (see ../registration-safety.md).

Safety: every way of seating students one at a time (each takes any full slate with room)
ends with everyone seated. Checked exhaustively over reachable seat-count vectors, with
the same number of seats in every section.

Run from anywhere: py -3.11 -I registration_safety_probe.py
"""
from itertools import combinations, product
from functools import lru_cache


def slates_of(parts, edges):
    """Transversal cliques of the graph: one vertex per part, all pairwise joined."""
    E = {frozenset(e) for e in edges}
    return [s for s in product(*parts)
            if all(frozenset((u, v)) in E for u, v in combinations(s, 2))]


def together_edges(slates):
    return {frozenset((u, v)) for s in slates for u, v in combinations(s, 2)}


def induced_p4s(vertices, E):
    adj = lambda u, v: frozenset((u, v)) in E
    found = []
    for a, b, c, d in product(vertices, repeat=4):
        if len({a, b, c, d}) < 4 or a > d:
            continue
        if adj(a, b) and adj(b, c) and adj(c, d) and not adj(a, c) and not adj(b, d) and not adj(a, d):
            found.append((a, b, c, d))
    return found


def safe(parts, slates, caps):
    """True when every maximal seating is perfect. caps: section -> seats."""
    vs = [v for p in parts for v in p]
    idx = {v: i for i, v in enumerate(vs)}
    cap = tuple(caps[v] for v in vs)
    S = [tuple(idx[v] for v in s) for s in slates]
    bad = []

    @lru_cache(maxsize=None)
    def walk(load):
        moved = False
        for s in S:
            if all(load[i] < cap[i] for i in s):
                moved = True
                nxt = list(load)
                for i in s:
                    nxt[i] += 1
                if not walk(tuple(nxt)):
                    return False
        if not moved and load != cap:
            bad.append({vs[i]: load[i] for i in range(len(vs))})
            return False
        return True

    ok = walk(tuple(0 for _ in vs))
    return ok, (bad[0] if bad else None)


def report(name, parts, edges=None, slates=None, cap_per_part=None):
    if slates is None:
        slates = slates_of(parts, edges)
    E = together_edges(slates)
    vs = [v for p in parts for v in p]
    p4 = induced_p4s(vs, E)
    print(f"== {name}: {len(slates)} slates")
    for s in slates:
        print("   ", "-".join(s))
    print("   induced P4s in together graph:", len(p4), (p4[:3] if p4 else ""))
    for m in cap_per_part:
        caps = {v: m for p in parts for v in p}
        ok, witness = safe(parts, slates, caps)
        print(f"   {m} seats per section: {'SAFE' if ok else 'UNSAFE'}", "" if ok else f"stuck at {witness}")


# Result 4: P1 = {a, e, d}, P2 = {b1, b2, bp}, P3 = {c1, c2, cp}.
P1, P2, P3 = ["a", "e", "d"], ["b1", "b2", "bp"], ["c1", "c2", "cp"]
edges = [("a", "b1"), ("a", "b2"), ("a", "cp"), ("b1", "cp"), ("b2", "cp"),
         ("e", "b1"), ("e", "b2"), ("e", "c1"), ("e", "c2"),
         ("b1", "c1"), ("b1", "c2"), ("b2", "c1"), ("b2", "c2"),
         ("d", "bp"), ("d", "c1"), ("d", "c2"), ("bp", "c1"), ("bp", "c2")]
report("result 4: safe, not a cograph", [P1, P2, P3], edges=edges, cap_per_part=[1, 2, 3])

# Its pair (P2, P3) on its own: the together edges between those two parts, as 2-part slates.
whole = slates_of([P1, P2, P3], edges)
pair = sorted({(s[1], s[2]) for s in whole})
report("result 4, parts P2 and P3 alone", [P2, P3], slates=pair, cap_per_part=[1, 2, 3])

# Result 5: passes every pair but is unsafe.
L, B, T = ["L1", "L2", "L3", "L4"], ["B1", "B2", "B3", "B4"], ["T1", "T2", "T3", "T4"]
eight = [("L1", "B1", "T1"), ("L1", "B2", "T3"), ("L2", "B1", "T2"), ("L2", "B2", "T4"),
         ("L3", "B3", "T1"), ("L3", "B4", "T3"), ("L4", "B3", "T2"), ("L4", "B4", "T4")]
eight_edges = [tuple(e) for e in together_edges(eight)]
report("result 5: every pair passes", [L, B, T], edges=eight_edges, cap_per_part=[1, 2])
