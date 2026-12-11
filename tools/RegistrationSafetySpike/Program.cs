using RegistrationSafetySpike;

int ei = Array.IndexOf(args, "--explain");
if (ei >= 0) { Explain.Run(args[ei + 1], @"C:\ProgramData\TermPoint\DEMO\FAS-TT.db", "Winter Term 1"); return 0; }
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
