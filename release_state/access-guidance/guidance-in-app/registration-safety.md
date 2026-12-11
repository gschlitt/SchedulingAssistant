# Registration safety: notes so far

Worked out with Greg on 2026-12-10 and 11, starting from his two drawings ("exact fit and shared"). Item notes:
[NOTES.md](NOTES.md). The brute-force probe that checks the examples:
[probes/registration_safety_probe.py](probes/registration_safety_probe.py). Nothing here is decided yet; it is the
ground for deciding which checks to build.

## Where it stands

Every check below is a true claim when it fires. "Proves safe" checks never fire falsely; "proves a problem" checks
never cry wolf. A watch that none of them settles gets no verdict (a miss, never a false claim).

| Check | What it proves | Cost | Status |
|---|---|---|---|
| Stranded section | No full slate holds it | cheap | built |
| Narrowing, per pair of parts | No fair split, so a problem under both kinds of registration | one max flow per pair | built |
| Exact fit and shared, per pair | Unsafe under unrestricted registration | the same max flow | built |
| Cograph all-clear | Safe under unrestricted registration | linear time on narrowing's together pairs | trial run (as the split) |
| Exact test / worst-case shut-out | Safe or unsafe; at worst how many are shut out, and a bad order as the "Why" | one mixed-integer solve per piece the cograph split leaves (result 1); under 2.2 s per UBC watch | trial run |
| Fair split of whole slates | Whether directed registration can work at all (narrowing only checks pairs) | one LP | trial run (best seating) |

**Not to build:** the pairwise block rule (or the cograph test) as a *problem*. For three or more parts a watch can fail
it and still be safe (result 4), so it would raise false alarms.

**Decided (Greg, 2026-12-11; the charter's "How students get their sections"):** each watch says whether its students
choose their own sections. Unticked (managed enrolment, the default): stranded, no full slate, and a stretch measure
(how much bigger some sections must be for a placement to seat everyone; one LP, not in the table yet). Ticked: also
exact fit and the students-lost measure (the exact test). Results of the trial run are in [NOTES.md](NOTES.md).

## The setting

**Two kinds of registration.**
- **Directed:** the department places students. It only needs a fair split to exist.
- **Unrestricted:** students register themselves, in any order, each taking any full slate that still has room. It
  needs that no order of free choices leaves anyone without a full slate. Call that **safe**.

**The model.**
- **Parts:** one per component of each course in the watch (CIVL 311 lectures, CIVL 311 labs, CIVL 311 tutorials,
  MATH 201 lectures, …).
- **Compatibility graph G:** vertices are sections. Two sections in different parts are joined when they fit together
  (time, weeks, permits, the campus rule).
- **Slate:** a transversal clique of G: one section of every part, all pairwise joined.
- **Together graph H:** vertex set V, the sections that lie in some slate; x ~ y when some slate holds both. H is a
  subgraph of G, the slates are exactly the transversal cliques of H, and every part is an independent set in H.
  Narrowing already builds H, one pair of parts at a time (`Narrowing.Find`, the `together` matrix, for parts of two
  or more sections).
- **Shares:** c(v) = 1/|P| for a section v in part P, its fair share of the watch's students. Every part totals 1.
  For a set S of sections, c(S) is the sum. H[S] is the subgraph of H induced by S (vertices S, every edge of H with
  both ends in S).
- **Seating:** an amount xₛ ≥ 0 on each slate s, with load(v) = Σ xₛ over the slates holding v, at most c(v). Each
  slate holds one section of every part, so every part's total load is the same: Σ xₛ, the students seated.
- **Fair split:** a seating with load(v) = c(v) for every v (everyone seated).
- **Dead end:** a seating in which every slate holds a full section. Free registration always ends in one, and any
  dead end is reached by some order of choices.
- **Safe:** every dead end is a fair split.
- 𝟙ₛ is the vector that is 1 on slate s's sections and 0 elsewhere.

**Assumption: equal shares within a part.** No sizes are needed: every test depends only on how many sections each
part has, and scaling the cohort changes nothing. The worst-case shut-out comes out as a share ("up to 1 in 10
students"); a head count would need a cohort size. The verdicts are true under the assumption only: if tutorial 4
really has more seats than lab 4's students need, the exact fit isn't exact. The wording should say so ("if each lab
takes an equal share of students"). The math works with any shares whose parts total the same, so section capacities
could be used where known, but a section's capacity is not this watch's share of it (other programs use it too).

## Results

### 1. The exact test (proven)

**Theorem.** A watch is safe exactly when both hold:
- **(F)** a fair split exists, and
- **(N)** no nonzero vector w ≥ 0 of the form w = Σ λₛ𝟙ₛ (the λₛ any real numbers, either sign) has its nonzero
  sections containing no slate.

w is a pattern of empty seats that a dead end could leave.

**Proof, "if".** Take a dead end x and a fair split x*. Its empty seats are
r = c − load(x) = load(x*) − load(x) = Σ (x*ₛ − xₛ)𝟙ₛ, a vector of the form in (N). r ≥ 0, and the sections with room
contain no slate because x is a dead end. By (N), r = 0: everyone is seated.

**Proof, "only if".** Assume the watch is safe.
1. Seat students until no slate has room. That is a dead end, so it is a fair split: (F) holds.
2. Every slate s is in some fair split: seat a few students on s and continue to a dead end. Averaging these over all
   slates gives a fair split x* with every x*ₛ > 0.
3. If w broke (N), let x = x* − δλ with δ small enough that x ≥ 0. Its empty seats are δw, and those sections contain
   no slate, so x is a dead end with empty seats: not safe. So (N) holds. ∎

**Computing it.** A dead end is fixed by which sections end up full: a set Z that touches every slate. For each
minimal such Z, one LP gives the fewest students who can fill Z (load = c on Z, at most c elsewhere). The smallest
over all Z is the worst case; the watch is safe exactly when that is everyone. The LP's seating is the bad order, for
the "Why". The number of sets Z can grow fast; the cost on real watches is unmeasured.

**As one solver run instead** (Opus, 2026-12-11; a mixed-integer program, so no listing of the sets Z). A continuous
xₛ ≥ 0 per slate and a yes/no f(v) per section of V ("v ends up full"):
- minimise Σ xₛ (students seated),
- load(v) ≤ c(v) for every v, and load(v) ≥ c(v)·f(v) (a section marked full is full),
- Σ f(v) over v in s ≥ 1 for every slate s (every slate holds a full section: a dead end).

Every dead end is a solution (mark its full sections) and every solution is a dead end, so the minimum m* is the fewest
students any dead end seats. The watch is safe exactly when m* = 1 (with no fair split every seating is below 1, so (F)
is covered too); the worst-case shut-out is 1 − m*; the xₛ are the bad seating. How stranded sections count in the
shares is to settle when built. Size: one yes/no per section, one row per slate, and slates can number in the
thousands or more on a big watch, so split first.

**Split first** (result 3's splitting, now used to cut the work). For a join of X and Y, both with a fair split, the
worst case is the worse side's: any dead end of H gives a dead end on one side (result 3's proof), and a bad dead end
x_X of X with m seated lifts to one of H with m seated, x(t ∪ u) = x_X(t)·y*(u) for a fair split y* of Y (Y's loads
become m·c, every slate is blocked on its X side). For a balanced disjoint union, the components' seatings add up. So
only the pieces that won't split need the solver.

### 2. Two parts (proven)

With two parts A and B, the slates are the edges of H. Call a connected component of H a **block**. The watch is safe
exactly when every block is **complete bipartite** (every A-section in it joined to every B-section in it) and
**balanced** (m/|A| = n/|B| for a block with m A-sections and n B-sections).

**Proof.**
- *Unbalanced block:* its A-sections and B-sections can't fill each other, so no fair split: (F) fails.
- *Incomplete block:* take a in A and d in B in the same block, not joined, and a path a = u₀, u₁, …, u₂ₗ₊₁ = d in H.
  Adding and subtracting its edges in turn (+, −, +, …, +) gives w = 𝟙ₐ + 𝟙_d: every inner section is added once and
  subtracted once. {a, d} holds no slate (no edge), so (N) fails.
- *Balanced complete blocks:* safe by result 3 (a complete bipartite block is a join of its A-sections and its
  B-sections; the blocks are a balanced disjoint union). ∎

Greg's first drawing (labs 1 to 3 with tutorials 1 to 3, lab 4 with tutorial 4) is two balanced complete blocks: safe.
His second (labs 1 and 2 also fit tutorial 4) is one block, incomplete (lab 4 doesn't fit tutorial 1): unsafe.

### 3. The cograph all-clear (proven to be enough, any number of parts)

**Definitions.**
- **Join:** V splits into non-empty X and Y with every vertex of X joined to every vertex of Y; H is the join of H[X]
  and H[Y]. Each part, being independent, lies wholly in X or in Y, and the slates are exactly the unions of a slate
  of H[X] with a slate of H[Y]. In words: choices in one set of parts never limit choices in the other.
- **Disjoint union:** H has components H₁, …, Hᵣ (r ≥ 2), with vertex sets V₁, …, Vᵣ. Every slate lies inside one.
  **Balanced:** for each component, c(Vᵢ ∩ P) / c(V ∩ P) is the same for every part P. In words: groups that never mix,
  each holding the same share of every part.
- **Induced path on four vertices:** sections a, b, c, d with a ~ b, b ~ c, c ~ d, and none of a ~ c, b ~ d, a ~ d.
- **Cograph:** a graph with no induced path on four vertices. Equivalently, one built from single vertices by joins
  and disjoint unions; the decomposition is unique.

**Statement.** The watch is safe if (a) every section lies in some slate, (b) H is a cograph, and (c) every disjoint
union in H's decomposition is balanced.

**Proof** (by induction on the decomposition; each piece is a smaller watch with the shares it inherits).
- *Single part:* every section is its own slate, so a dead end fills every section.
- *Join:* take a dead end x of H and add it up onto each side (x_X(t) = Σ x(t ∪ u) over the slates u of H[Y], and
  the same for Y). Both are seatings, and loads on each side are unchanged. If neither side's seating were a dead end,
  some slate t of H[X] and some slate u of H[Y] would both have room, and so would the slate t ∪ u. So one side is a
  dead end, and by induction it seats everyone.
- *Balanced disjoint union:* a dead end of H is a dead end on each component (slates and loads stay inside
  components). Balance means each component's parts total the same, so it is a smaller watch; by induction each
  component is filled. ∎

**Computing it.** For each piece H[S], starting from H: if it is disconnected, split it into components (and check
their shares); else if its complement is disconnected, the complement's components give the X and Y of a join; else
stop: that piece is where H fails to be a cograph, and it contains an induced path on four vertices. Done simply this is
about n³ for n sections; linear-time methods exist. A part with one section (a lone lecture) is joined to everything
and splits off at once. When the test fails, the pieces that won't split show where to look: a hint, never a claim.

### 4. For three or more parts the cograph test is not needed for safety (proven by example)

Three parts of three sections, each an equal share (1 seat each, scaled): P1 = {a, e, d}, P2 = {b1, b2, b′},
P3 = {c1, c2, c′}. The eight slates:
- a–b1–c′ and a–b2–c′;
- e with either of b1, b2 and either of c1, c2 (four slates);
- d–b′–c1 and d–b′–c2.

**Not a cograph:** a–b1–c1–d is an induced path (a is never together with c1 or d; b1 never with d).

**Safe.** In any dead end:
1. *a fills.* a and c′ always hold the same students. If a had room, its slates would be blocked only by b1 and b2
   both full; but only a and e use them, so that needs a and e both full. So a fills.
2. *d fills,* the same way with c1 and c2, which only e and d use.
3. *e fills.* If e had room, each pair (bᵢ, cⱼ) would need one member full, so b1 and b2 both full or c1 and c2 both
   full; either forces e full.
4. a, e and d full is all of P1 full: everyone is seated. ∎

The probe confirms it: with 1, 2 and 3 seats per section, every order seats everyone.

**Pairs on their own aren't decisive either.** P2 and P3 alone contain b′–c1–b1–c′; as a two-part watch it gets stuck
(b1 with c1 and b2 with c2 fill, which shuts out b′ and c′). In the whole watch that can't happen: both pairings need e,
which has room for only one of them.

### 5. Every pair can pass while the watch is unsafe (example)

Four sections in each of three parts, each an equal share:

L1-B1-T1, L1-B2-T3, L2-B1-T2, L2-B2-T4, L3-B3-T1, L3-B4-T3, L4-B3-T2, L4-B4-T4

- Every pair's together graph is two balanced complete blocks of two and two.
- A fair split exists (an eighth of the students on each slate), so narrowing is silent.
- A quarter on L1-B1-T1 and a quarter on L4-B4-T4 is a dead end: every other slate needs a full section, and half the
  students are shut out.
- It fails the cograph test (L1–B2–T4–L4 is an induced path) and no pairing is unused by every fair split, so the
  checks that can be built cheaply give no verdict. Only the exact test finds it.

### 6. Every pair can pass while no fair split exists (example)

L1, L2 / B1, B2 / T1, T2 with the slates L1-B1-T1, L1-B2-T2, L2-B1-T2, L1-B1-T2. L2's only slate and B2's only slate
both use T2, which can't hold both halves. Every pair has a fair split, so narrowing is silent; only a whole-slate
fair-split LP finds it. This is narrowing's stated limit ("pairs of parts only"). Exact fit and shared does fire here
(L2 fits only B1 and B2 only L1, so no fair split of that pair uses L1 with B1): a true claim for unrestricted
registration, though the real problem is worse.

### 7. Exact fit and shared (a true claim)

**What it is.** A pairing of sections from two parts that some full slate holds, but that no fair split of that pair
uses. In Greg's second drawing: lab 4 fits only tutorial 4, which has exactly lab 4's share of seats, so every fair
split puts all of lab 4 there; lab 1 with tutorial 4 and lab 2 with tutorial 4 are in none. In general: a group of
sections whose options have exactly enough seats for them, where an outsider can also take one of those options.

**Why it is true.** A fair split of whole slates gives a fair split of every pair (add up the slates holding each
pairing). So a slate holding the trapped pairing is in no fair split, and by step 2 of result 1's proof the watch is not
safe: one student seated there makes a full seating impossible. With directed registration it is no issue.

**Method.** On a pair that narrowing finds not narrowed, narrowing's max flow is a fair split. A pairing x → y with no
flow is trapped when y can't get back to x in the leftover network (Dulmage–Mendelsohn); the trapped group is what y
can still reach. Pairings with flow are used.

**Repairs:** move tutorial 4 so labs 1 and 2 no longer fit it; better, give lab 4 a second tutorial (choice breaks
the exact fit); or restrict tutorial 4 to lab 4 students (outside TermPoint).

## A measure for judging changes

Real watches will rarely be perfect, so a yes or no can't rank a proposed move. Suggested (Opus, not decided):
**worst-case shut-out**, the share of students a worst order of free choices leaves without a full slate (result 1's
computation). 0 means safe; result 5's example gives a half. A move is harm when it raises the number and an
improvement when it lowers it, which fits the spot verdicts as one more kind of harm. Its witness is the bad order, for
the "Why". Caveat: the worst case may be alarmist, since students don't coordinate. The alternative is the typical
shut-out over many random orders: more realistic, but an estimate, too noisy for small changes. Start with the worst
case and look at real numbers. With directed registration, narrowing (and a whole-slate fair split) is what matters.

## Open

- Is there a cheap exact test for three or more parts? Result 1 is exact but needs LPs; the cograph test is cheap but
  only one way. Nothing better is known yet.
- How often real watches land in the undecided zone, and what the exact test costs on them (the real-data step).
- A solver library for the desktop build, if the exact test is wanted (Greg, 2026-12-11: desktop first, WASM can wait).
  Most ship native code, which adds to the Store package and to macOS signing; the WASM build must still compile
  without it.
- Note or problem; how TermPoint learns a department's registration kind; wording (Greg approves).

## The probe

`py -3.11 -I release_state/access-guidance/guidance-in-app/probes/registration_safety_probe.py` (about a second). It
lists each example's slates and induced four-section paths, and tries every order of registration with 1 to 3 seats
per section. Output on 2026-12-11: result 4's watch SAFE at 1, 2 and 3 seats; its P2 and P3 alone UNSAFE; result 5's
watch UNSAFE.
