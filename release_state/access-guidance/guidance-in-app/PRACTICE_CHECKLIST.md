# Practice database: registration risk

Written by `PracticeDatabaseTests.WriteTheFiles` from `PracticeWatches`, like the database: change those, not this file.

**Before you start:** Configuration, Scheduling must have no "Default section capacity" (it would give the "No capacities" watches one), and the
Access tab's over-capacity box must be 0. Drags save: undo each one, or the next line may read differently.

**Drags:** drag the section, hold it over the place and wait until the small line under the rows is gone. Starting with "I need to move this" gives the same line.

## 01 Box unticked

Registration Goal 78, "Students choose their own sections" unticked. The same sections as 05, where the box is ticked.

- [ ] Page: no problem listed.

## 02 No risk

Registration Goal 78, "Students choose their own sections" ticked.

- [ ] Page: no problem listed.
- [ ] Drag CHEM102 A01 to Tuesday 08:30: red dot, "Registration risk: about 3 of 78 students could be left without a full slate (was 0)"

## 03 No goal

Registration Goal empty, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk not checked: set a Registration Goal."
- [ ] Drag CHEM103 A01 to Wednesday 08:30: grey dot, "Registration risk not checked: set a Registration Goal"

## 04 Goal does not fit

Registration Goal 100, "Students choose their own sections" ticked. The same sections as 05: too few seats is said, not a risk.

- [ ] Page: "Seats for 80 of 100 students: there aren't enough seats in the CHEM104 sections and ENGR104 sections to meet the Registration Goal. No move adds seats."

## 05 Sections: one needs one

Registration Goal 78, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 5 of 78 students could be left without a full slate. CHEM105 A01 students can register only in ENGR105 A01. CHEM105 A02 students can also register in that section, in addition to other options. If too many ENGR105 seats go to A02 students, A01 students will be left without an ENGR105 section."
- [ ] Drag CHEM105 A01 to Thursday 08:30: green dot, "No registration risk now (was about 5 of 78 students)"
- [ ] Drag ENGR105 A01 to Thursday 08:30: yellow dot, "No change"

## 06 Sections: two need two

Registration Goal 156, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 10 of 156 students could be left without a full slate. CHEM106 A03 and A04 students can register only in CHEM106 B03 or B04. CHEM106 A01 and A02 students can also register in those sections, in addition to other options. If too many CHEM106 seats go to A01 and A02 students, A03 and A04 students will be left without a CHEM106 lab."

## 07 Sections: one needs three

Registration Goal 156, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 37 of 156 students could be left without a full slate. PHYS107 A04 students can register only in PHYS107 B02, B03 or B04. PHYS107 A01, A02 and A03 students can also register in those sections, in addition to other options. If too many PHYS107 seats go to A01, A02 and A03 students, A04 students will be left without a PHYS107 lab."

## 08 Sections: one needs four of five

Registration Goal 190, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 38 of 190 students could be left without a full slate. BIOL108 A05 students can register only in 4 of the BIOL108 labs. Students in 4 other BIOL108 lectures can also register in those sections, in addition to other options. If too many BIOL108 seats go to them, A05 students will be left without a BIOL108 lab."

## 09 Sections: four left over

Registration Goal 163, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 5 of 163 students could be left without a full slate. Students in 4 COMP109 lectures can register only in COMP109 B05 or B06. COMP109 A01, A02 and A03 students can also register in those sections, in addition to other options. If too many COMP109 seats go to A01, A02 and A03 students, the first group will be left without a COMP109 lab."

## 10a Pair, seats clash

Registration Goal 80, "Students choose their own sections" ticked. ENGR110 A02 and A03 and MATH110 A01 and A02 meet at the same times, so the last words can be seen on the grid.

- [ ] Page: "Fewer seats: this watch can hold 80 of the 90 students it could hold if every section could be filled, still enough for its goal of 80."
- [ ] Page: "Registration risk: about 5 of 80 students could be left without a full slate. The main cause is how ENGR110 sections and MATH110 sections fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other."

## 10b Pair, through a third part

Registration Goal 50, "Students choose their own sections" ticked. Compare the last words with the grid: no PHYS110 lab overlaps a BIOL110 section. They exclude each other through the lectures.

- [ ] Page: "Registration risk: about 14 of 50 students could be left without a full slate. The main cause is how BIOL110 sections and PHYS110 labs fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other."
- [ ] Drag PHYS110 A02 to Tuesday 08:30: green dot, "Registration risk: about 6 of 50 students could be left without a full slate (was 14)"

## 11 Tight part, none to spare

Registration Goal 70, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 14 of 70 students could be left without a full slate. The main cause is that MATH111 tutorials have no seats to spare: 70 seats for 70 students. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open."

## 12 Tight part, one to spare

Registration Goal 70, "Students choose their own sections" ticked.

- [ ] Page: "Fewer seats: this watch can hold 70 of the 71 students it could hold if every section could be filled, still enough for its goal of 70."
- [ ] Page: "Registration risk: about 14 of 70 students could be left without a full slate. The main cause is that MATH112 tutorials have only 1 seat to spare: 71 seats for 70 students. Everyone gets a full slate only if nearly every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open."

## 13 Tight part, a few to spare

Registration Goal 70, "Students choose their own sections" ticked.

- [ ] Page: "Fewer seats: this watch can hold 72 of the 74 students it could hold if every section could be filled, still enough for its goal of 70."
- [ ] Page: "Registration risk: about 12 of 70 students could be left without a full slate. The main cause is that MATH113 tutorials have only 4 seats to spare: 74 seats for 70 students. Everyone gets a full slate only if nearly every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open."

## 14 Tight course without components

Registration Goal 70, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 12 of 70 students could be left without a full slate. The main cause is that MATH114 sections have no seats to spare: 70 seats for 70 students. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the seats left no longer fit with the other sections still open."

## 15a Tight part, two watches

Registration Goal 70, "Students choose their own sections" ticked.

- [ ] Page: "Fewer seats: this watch can hold 80 of the 90 students it could hold if every section could be filled, still enough for its goal of 70."
- [ ] Page: "Registration risk: about 11 of 70 students could be left without a full slate. The main cause is that MATH115 sections have no seats to spare: 90 seats for the 90 students of 2 watches. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the seats left no longer fit with the other sections still open."

## 15b The other watch

Registration Goal 20, "Students choose their own sections" ticked. It takes MATH115 seats that 15a needs.

- [ ] Page: no problem listed.

## 16 No cause found

Registration Goal 100, "Students choose their own sections" ticked.

- [ ] Page: "Fewer seats: this watch can hold 100 of the 130 students it could hold if every section could be filled, still enough for its goal of 100."
- [ ] Page: "Registration risk: about 24 of 100 students could be left without a full slate. Simulated registrations showed this risk, but no single cause stood out."
- [ ] Drag ENGR116 A02 to Monday 10:00: red dot, "Registration risk: about 26 of 100 students could be left without a full slate (was 24)"

## 17 No capacities, no cause

Registration Goal empty, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 1 in 7 students could be left without a full slate. Simulated registrations showed this risk, but no single cause stood out."

## 18 No capacities, sections

Registration Goal 76, "Students choose their own sections" ticked.

- [ ] Page: "Registration risk: about 1 in 5 students could be left without a full slate. CHEM118 A01 students can register only in ENGR118 A01. CHEM118 A02 students can also register in that section, in addition to other options. If too many ENGR118 seats go to A02 students, A01 students will be left without an ENGR118 section."

## 19 No capacities, pair

Registration Goal empty, "Students choose their own sections" ticked. As in 10b, the two courses named never overlap.

- [ ] Page: "Registration risk: about 1 in 4 students could be left without a full slate. The main cause is how ENGR119 sections and MATH119 sections fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other."
- [ ] Drag ENGR119 A02 to Tuesday 08:30: red dot, "Registration risk: about 31% of students could be left without a full slate (was 25%); room for about 75% of the students it could hold (was 100%)"
- [ ] Drag ENGR119 A02 to Thursday 08:30: green dot, "Registration risk: about 19% of students could be left without a full slate (was 25%)"
- [ ] Drag ENGR119 A01 to Monday 08:30: green dot, "No registration risk now (was about 25% of students)"

## 20 No capacities, large share

Registration Goal empty, "Students choose their own sections" ticked. The first two lines are different problems.

- [ ] Page: "ENGR120 A02 and A03 are a bottleneck: their students can take only 1 of the 4 CHEM120 sections."
- [ ] Page: "Fewer seats: this watch has room for about 3 in 5 of the students it could hold if every section could be filled."
- [ ] Page: "Registration risk: about 5 in 10 students could be left without a full slate. ENGR120 A02 and A03 students can register only in CHEM120 A04. ENGR120 A01 students can also register in that section, in addition to other options. If too many CHEM120 seats go to A01 students, A02 and A03 students will be left without a CHEM120 section."

## 21 No capacities, no risk

Registration Goal empty, "Students choose their own sections" ticked.

- [ ] Page: no problem listed.
- [ ] Drag CHEM121 A01 to Tuesday 08:30: red dot, "Registration risk: about 19% of students could be left without a full slate (was 0%)"
