using RegistrationSafetySpike;

int ei = Array.IndexOf(args, "--explain");
if (ei >= 0) { Explain.Run(args[ei + 1], @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db", "Winter Term 1"); return 0; }
int oi = Array.IndexOf(args, "--orders");
if (oi >= 0)
{
    string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
    string? outPath = Arg("--out");
    if (outPath is null) { Console.Error.WriteLine("--orders needs --out <report path> (the report holds Greg's data, so it never goes in the repo)."); return 2; }
    int moves = int.TryParse(Arg("--moves"), out int mv) ? mv : 30;
    double budget = double.TryParse(Arg("--budget-min"), out double bm) ? bm : 40;
    File.WriteAllText(outPath, "");
    Orders.Run(s => { Console.WriteLine(s); File.AppendAllText(outPath, s + Environment.NewLine); }, new OrdersOptions(moves, budget));
    return 0;
}
var lines = new List<string>();
void Say(string s) { lines.Add(s); Console.WriteLine(s); }
bool seats = args.Contains("--seats");
string reportPath = Path.Combine(Path.GetTempPath(), seats ? "registration-safety-seats.txt" : args.Contains("--typical") ? "registration-safety-typical.txt" : "registration-safety-spike.txt");
try
{
    bool typical = args.Contains("--typical");
    if (seats) { Seats.Run(Say); return 0; }
    if (!typical)
    {
        Say("== Self-check");
        bool ok = SelfCheck.Run(Say);
        if (args.Contains("--selfcheck-only") || !ok) return ok ? 0 : 1;
    }
    RealData.Run(Say, args);
}
finally
{
    File.WriteAllLines(reportPath, lines);
}
return 0;
