namespace TermPoint.Services.Access.Guidance;

/// <summary>One student's choice in a simulated registration, as one watch sees it. Immutable.</summary>
/// <param name="Own">Whether the student is of the watch.</param>
/// <param name="Taken">The watch's candidates the student took a seat in; for another watch's student only those the watch could use too.</param>
internal sealed record SignupChoice(bool Own, int[] Taken);

/// <summary>One simulated registration as one watch sees it. Immutable.</summary>
/// <param name="Choices">Every choice that took a seat the watch could use, in the order made.</param>
/// <param name="LeftOut">How many of the watch's students were left out.</param>
internal sealed record SignupRun(IReadOnlyList<SignupChoice> Choices, int LeftOut);

/// <summary>
/// Who took what in the simulated registrations behind a watch's risk figure (<see cref="TypicalSignup.Trace"/>), for
/// <see cref="RegistrationPrices"/>. Immutable.
/// </summary>
/// <param name="Search">The watch's slate search, whose candidate indexes the choices use.</param>
/// <param name="Students">The watch's students.</param>
/// <param name="Seats">Each candidate's seats the watch may take at the start (<see cref="SeatSplit.SeatsFor"/>); <see cref="int.MaxValue"/> for no limit.</param>
/// <param name="Runs">The registrations, the first of those the figure rests on.</param>
internal sealed record SignupTrace(SlateSearch Search, int Students, int[] Seats, IReadOnlyList<SignupRun> Runs);
