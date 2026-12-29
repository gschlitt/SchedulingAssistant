namespace TermPoint.Tests;

/// <summary>The practice watches (<see cref="PracticeDatabase"/>), in the order Greg walks through them. A watch numbered 05 uses courses numbered 105.</summary>
internal static class PracticeWatches
{
    private const string Lec = "Lecture", Lab = "Lab", Tut = "Tutorial";

    /// <summary>Every practice watch.</summary>
    public static readonly IReadOnlyList<PracticeWatch> All =
    [
        new("01 Box unticked", 78, Trap("101"), [], StudentsChoose: false, Note: "The same sections as 05, where the box is ticked."),
        new("02 No risk", 78, [new("ENGR102", null, "a40 b40"), new("CHEM102", null, "c30 d50")], [], Drags:
        [
            new("CHEM102 A01", 'b', "Worse", "Registration risk: about 3 of 78 students could be left without a full slate (was 0)"),
        ]),
        new("03 No goal", null, Trap("103"),
        [
            "Registration risk not checked: set a Registration Goal.",
        ], Drags:
        [
            new("CHEM103 A01", 'c', "Unknown", "Registration risk not checked: set a Registration Goal"),
        ]),
        new("04 Goal does not fit", 100, Trap("104"),
        [
            "Seats for 80 of 100 students: there aren't enough seats in the CHEM104 sections and ENGR104 sections to meet the Registration Goal. No move adds seats.",
        ], Note: "The same sections as 05: too few seats is said, not a risk."),
        new("05 Sections: one needs one", 78, Trap("105"),
        [
            "Registration risk: about 5 of 78 students could be left without a full slate. CHEM105 A01 students can register only in ENGR105 A01. CHEM105 A02 students can also register in that section, in addition to other options. If too many ENGR105 seats go to A02 students, A01 students will be left without an ENGR105 section.",
        ], Drags:
        [
            new("CHEM105 A01", 'd', "Improved", "No registration risk now (was about 5 of 78 students)"),
            new("ENGR105 A01", 'd', "Same", "No change"),
        ]),
        new("06 Sections: two need two", 156, [new("CHEM106", Lec, "a40 d40 b40 b40"), new("CHEM106", Lab, "b30 b30 c50 c50")],
        [
            "Registration risk: about 10 of 156 students could be left without a full slate. CHEM106 A03 and A04 students can register only in CHEM106 B03 or B04. CHEM106 A01 and A02 students can also register in those sections, in addition to other options. If too many CHEM106 seats go to A01 and A02 students, A03 and A04 students will be left without a CHEM106 lab.",
        ]),
        new("07 Sections: one needs three", 156, [new("PHYS107", Lec, "a30 d30 e30 b70"), new("PHYS107", Lab, "b70 c30 c30 c30")],
        [
            "Registration risk: about 37 of 156 students could be left without a full slate. PHYS107 A04 students can register only in PHYS107 B02, B03 or B04. PHYS107 A01, A02 and A03 students can also register in those sections, in addition to other options. If too many PHYS107 seats go to A01, A02 and A03 students, A04 students will be left without a PHYS107 lab.",
        ]),
        new("08 Sections: one needs four of five", 190, [new("BIOL108", Lec, "a30 d30 e30 f30 b80"), new("BIOL108", Lab, "b90 c30 c30 c30 c30")],
        [
            "Registration risk: about 38 of 190 students could be left without a full slate. BIOL108 A05 students can register only in 4 of the BIOL108 labs. Students in 4 other BIOL108 lectures can also register in those sections, in addition to other options. If too many BIOL108 seats go to them, A05 students will be left without a BIOL108 lab.",
        ]),
        new("09 Sections: four left over", 163, [new("COMP109", Lec, "a30 a30 a30 b20 b20 b20 b20"), new("COMP109", Lab, "b20 b20 b20 b20 c40 c45")],
        [
            "Registration risk: about 5 of 163 students could be left without a full slate. Students in 4 COMP109 lectures can register only in COMP109 B05 or B06. COMP109 A01, A02 and A03 students can also register in those sections, in addition to other options. If too many COMP109 seats go to A01, A02 and A03 students, the first group will be left without a COMP109 lab.",
        ]),
        new("10a Pair, seats clash", 80, [new("ENGR110", null, "c50 d40 d30"), new("CHEM110", null, "c40 a60"), new("MATH110", null, "d20 d40 e30")],
        [
            "Fewer seats: this watch can hold 80 of the 90 students it could hold if every section could be filled, still enough for its goal of 80.",
            "Registration risk: about 5 of 80 students could be left without a full slate. The main cause is how ENGR110 sections and MATH110 sections fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other.",
        ], Note: "ENGR110 A02 and A03 and MATH110 A01 and A02 meet at the same times, so the last words can be seen on the grid."),
        new("10b Pair, through a third part", 50, [new("PHYS110", Lec, "a60 c30 a60"), new("PHYS110", Lab, "a40 d30"), new("BIOL110", null, "b20 c30")],
        [
            "Registration risk: about 14 of 50 students could be left without a full slate. The main cause is how BIOL110 sections and PHYS110 labs fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other.",
        ], Drags:
        [
            new("PHYS110 A02", 'b', "Improved", "Registration risk: about 6 of 50 students could be left without a full slate (was 14)"),
        ], Note: "Compare the last words with the grid: no PHYS110 lab overlaps a BIOL110 section. They exclude each other through the lectures."),
        new("11 Tight part, none to spare", 70, [new("ENGR111", null, "c30 c30 e60 a30"), new("MATH111", Lec, "a10 e60 c40"), new("MATH111", Tut, "b30 e40")],
        [
            "Registration risk: about 14 of 70 students could be left without a full slate. The main cause is that MATH111 tutorials have no seats to spare: 70 seats for 70 students. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open.",
        ]),
        new("12 Tight part, one to spare", 70, [new("ENGR112", null, "c30 c30 e60 a30"), new("MATH112", Lec, "a10 e60 c40"), new("MATH112", Tut, "b30 e41")],
        [
            "Fewer seats: this watch can hold 70 of the 71 students it could hold if every section could be filled, still enough for its goal of 70.",
            "Registration risk: about 14 of 70 students could be left without a full slate. The main cause is that MATH112 tutorials have only 1 seat to spare: 71 seats for 70 students. Everyone gets a full slate only if nearly every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open.",
        ]),
        new("13 Tight part, a few to spare", 70, [new("ENGR113", null, "c30 c30 e60 a30"), new("MATH113", Lec, "a10 e60 c40"), new("MATH113", Tut, "b32 e42")],
        [
            "Fewer seats: this watch can hold 72 of the 74 students it could hold if every section could be filled, still enough for its goal of 70.",
            "Registration risk: about 12 of 70 students could be left without a full slate. The main cause is that MATH113 tutorials have only 4 seats to spare: 74 seats for 70 students. Everyone gets a full slate only if nearly every one of those seats is used, but as sections fill, some of the tutorial seats left no longer fit with the other sections still open.",
        ]),
        new("14 Tight course without components", 70, [new("ENGR114", null, "c30 c30 e60 a30"), new("CHEM114", null, "a10 e60 c40"), new("MATH114", null, "b30 e40")],
        [
            "Registration risk: about 12 of 70 students could be left without a full slate. The main cause is that MATH114 sections have no seats to spare: 70 seats for 70 students. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the seats left no longer fit with the other sections still open.",
        ]),
        new("15a Tight part, two watches", 70, [new("ENGR115", null, "c30 c30 e60 a30"), new("CHEM115", null, "a10 e60 c40"), new("MATH115", null, "b40 e50")],
        [
            "Fewer seats: this watch can hold 80 of the 90 students it could hold if every section could be filled, still enough for its goal of 70.",
            "Registration risk: about 11 of 70 students could be left without a full slate. The main cause is that MATH115 sections have no seats to spare: 90 seats for the 90 students of 2 watches. Everyone gets a full slate only if every one of those seats is used, but as sections fill, some of the seats left no longer fit with the other sections still open.",
        ]),
        new("15b The other watch", 20, [new("MATH115", null, "b40 e50"), new("BIOL115", null, "c30 d30")], [], Note: "It takes MATH115 seats that 15a needs."),
        new("16 No cause found", 100, [new("ENGR116", null, "e60 b10 a60"), new("CHEM116", null, "d20 a50 e50 c50"), new("MATH116", null, "b50 a10 a20 a50"), new("PHYS116", null, "c50 d20 e60")],
        [
            "Fewer seats: this watch can hold 100 of the 130 students it could hold if every section could be filled, still enough for its goal of 100.",
            "Registration risk: about 24 of 100 students could be left without a full slate. Simulated registrations showed this risk, but no single cause stood out.",
        ], Drags:
        [
            new("ENGR116 A02", 'f', "Worse", "Registration risk: about 26 of 100 students could be left without a full slate (was 24)"),
        ]),
        new("17 No capacities, no cause", null, [new("ENGR117", null, "c c b"), new("CHEM117", null, "b d c"), new("MATH117", null, "d d a a")],
        [
            "Registration risk: about 1 in 7 students could be left without a full slate. Simulated registrations showed this risk, but no single cause stood out.",
        ]),
        new("18 No capacities, sections", 76, [new("ENGR118", null, "a b"), new("CHEM118", null, "b c")],
        [
            "Registration risk: about 1 in 5 students could be left without a full slate. CHEM118 A01 students can register only in ENGR118 A01. CHEM118 A02 students can also register in that section, in addition to other options. If too many ENGR118 seats go to A02 students, A01 students will be left without an ENGR118 section.",
        ]),
        new("19 No capacities, pair", null, [new("ENGR119", null, "d c"), new("CHEM119", null, "c b"), new("MATH119", null, "b a")],
        [
            "Registration risk: about 1 in 4 students could be left without a full slate. The main cause is how ENGR119 sections and MATH119 sections fit together. Earlier registering students can take seats that later registering students needed, until no full slate can use both the seats left in one and the seats left in the other.",
        ], Drags:
        [
            new("ENGR119 A02", 'b', "Worse", "Registration risk: about 31% of students could be left without a full slate (was 25%); "
                + "room for about 75% of the students it could hold (was 100%)"),
            new("ENGR119 A02", 'd', "Improved", "Registration risk: about 19% of students could be left without a full slate (was 25%)"),
            new("ENGR119 A01", 'a', "Improved", "No registration risk now (was about 25% of students)"),
        ], Note: "As in 10b, the two courses named never overlap."),
        new("20 No capacities, large share", null, [new("ENGR120", null, "a b b"), new("CHEM120", null, "b b b c")],
        [
            "ENGR120 A02 and A03 are a bottleneck: their students can take only 1 of the 4 CHEM120 sections.",
            "Fewer seats: this watch has room for about 3 in 5 of the students it could hold if every section could be filled.",
            "Registration risk: about 5 in 10 students could be left without a full slate. ENGR120 A02 and A03 students can register only in CHEM120 A04. ENGR120 A01 students can also register in that section, in addition to other options. If too many CHEM120 seats go to A01 students, A02 and A03 students will be left without a CHEM120 section.",
        ], Note: "The first two lines are different problems."),
        new("21 No capacities, no risk", null, [new("ENGR121", null, "a b"), new("CHEM121", null, "c d")], [], Drags:
        [
            new("CHEM121 A01", 'b', "Worse", "Registration risk: about 19% of students could be left without a full slate (was 0%)"),
        ]),
    ];

    /// <summary>The smallest trap: CHEM A01 fits only ENGR A01, which CHEM A02's students can fill first.</summary>
    private static PracticePart[] Trap(string number) => [new("ENGR" + number, null, "a40 b40"), new("CHEM" + number, null, "b30 c50")];
}
