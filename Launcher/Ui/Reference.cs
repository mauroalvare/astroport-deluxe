#if DEBUGSHOTS
using System.Text;

namespace Astroport.Ui;

/// <summary>Writes Docs/OPTIONS.md: every option with the words the launcher itself uses, so the guide and the program cannot disagree.</summary>
internal static class Reference
{
    /// <summary>Lists that depend on the PC: their choices would describe this one.</summary>
    private static readonly HashSet<string> OfThisPc = ["window", "gpu", "launcher-language", "audio-sink"];

    public static void Write(string path)
    {
        var session = Session.Current;
        var text = new StringBuilder();
        text.Append("# Every option of the launcher\n\n")
            .Append("The words here are the launcher's own: this page is written by the launcher (`Tools/launcher/options.ps1`), not by hand.\n")
            .Append("What it recommends depends on your PC, and it marks it.\n");
        foreach (var room in Options.Every.GroupBy(o => o.Room))
        {
            if (room.Key == Room.About) continue;
            text.Append($"\n## {Header.Names[room.Key].English}\n");
            foreach (var group in room.GroupBy(o => o.Group.English))
            {
                text.Append($"\n### {group.Key}\n\n");
                foreach (var option in group) Add(text, session, option);
            }
        }
        File.WriteAllText(path, text.ToString().Replace('\u00a0', ' ').Replace(". Larger than this screen", "").Replace("this card: NVIDIA DLSS.", "your card."));
    }

    private static void Add(StringBuilder text, Session session, Option option)
    {
        var where = option.Windows == option.Linux ? "" : option.Linux ? " *(Linux)*" : " *(Windows)*";
        var line = option.Line.English;
        if (option.Id == "copy") line = ""; // it says what this PC has
        if (option.Id == "update") line = "Looks for a newer version now.";
        var detail = option.Detail?.Invoke().English ?? "";
        text.Append($"- **{option.Name.English}**{where}. {(detail.StartsWith(line) ? detail : $"{line} {detail}".Trim())}\n");
        if (option.Kind is not (Kind.Picker or Kind.Segments) || OfThisPc.Contains(option.Id)) return;
        var choices = option.Choices!(session);
        if (choices.All(c => c.Line == "")) { text.Append($"  Choices: {string.Join(", ", choices.Select(c => c.Label))}.\n"); return; }
        foreach (var choice in choices) text.Append(choice.Line == "" ? $"  - {choice.Label}\n" : $"  - {choice.Label}: {choice.Line}\n");
    }
}
#endif
