using System.Text.Json;

namespace ReconMediaPlayer.Core.Theming;

/// <summary>One shared button's colours. <paramref name="Ink"/> is the mark or the word on it.</summary>
public sealed record SharedColour(Rgba Fill, Rgba Hover, Rgba Line, Rgba Ink);

/// <param name="Grey">Theme and Preferences: they do the same job in every app.</param>
/// <param name="Flat">High Contrast: no colours by meaning.</param>
/// <param name="CloseGlow">What a close cross turns under the pointer, on a dark surface.</param>
public sealed record SharedSet(SharedColour Grey, SharedColour Play, SharedColour Pause, SharedColour Stop, Rgba CloseGlow, bool Flat);

/// <summary>
/// The colours every Recon app gives the same buttons: play green, pause orange, stop red, and
/// blue, orange and purple when colour-safe. From the pinned copy of recon-theme's shell-colors.json.
/// </summary>
public static class SharedButtons
{
    private static readonly Lazy<JsonElement> File = new(() => JsonDocument.Parse(ReconThemes.Text("shell-colors.json")).RootElement);

    /// <param name="darkBar">Set where the look makes the bars pale or dark whatever the theme.</param>
    public static SharedSet For(string themeId, bool colourSafe, bool? darkBar = null)
    {
        var theme = File.Value.GetProperty("themes").GetProperty(themeId);
        var bar = theme.GetProperty("bar");
        if (darkBar is { } forced && !Says(theme, "flat"))
            bar = File.Value.GetProperty("themes").GetProperty(forced ? "dark" : "light").GetProperty("bar");
        var grey = Read(bar.GetProperty("grey"));
        var meanings = File.Value.GetProperty("meanings");
        var safe = colourSafe || Says(theme, "safe");
        var set = meanings.GetProperty(safe ? "safe" : "usual");
        var on = set.GetProperty(bar.GetProperty("on").GetString()!);
        var flat = Says(theme, "flat");
        return new SharedSet(grey,
            flat ? grey : Read(on.GetProperty("play")),
            flat ? grey : Read(on.GetProperty("pause")),
            flat ? grey : Read(on.GetProperty("stop")),
            Hex(set.GetProperty("dark").GetProperty("stop").GetProperty("fill")),
            flat);
    }

    private static bool Says(JsonElement theme, string name) => theme.TryGetProperty(name, out var value) && value.GetBoolean();

    private static SharedColour Read(JsonElement button) => new(
        Hex(button.GetProperty("fill")), Hex(button.GetProperty("hover")), Hex(button.GetProperty("line")), Hex(button.GetProperty("ink")));

    private static Rgba Hex(JsonElement text) => Rgba.TryParse(text.GetString()!, out var colour) ? colour : Rgba.Clear;
}
