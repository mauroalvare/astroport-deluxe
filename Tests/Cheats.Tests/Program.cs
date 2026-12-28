using AstroHybrid.App.Models;

// The launcher's list of cheats, one line each, to compare with the one inside the game: see test_cheats.ps1.
foreach (var info in CheatCatalog.All)
{
    string choices = string.Join(";", info.Choices.Select(c => $"{c.Value}:{c.Saved}:{c.Label}"));
    Console.WriteLine($"PARITY|{(int)info.Id}|{info.Key}|{info.Label}|{info.EnvironmentVariable}|{choices}");
}
