namespace ReconMediaPlayer.Core.Playback;

/// <summary>
/// An address the person pasted to play: a link to a video or audio file, or to a radio stream.
/// Only http and https. Nothing in the app reaches out to one until the person has asked for it:
/// a playlist that names one is not played (see QueueProblem.WebAddress).
/// </summary>
public static class WebAddress
{
    /// <summary>
    /// True for what <see cref="TryParse"/> makes. A full path never starts this way: on Windows it
    /// starts with a drive letter or two slashes, elsewhere with one.
    /// </summary>
    public static bool Is(string? path) =>
        path is not null
        && (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What the person typed or pasted, made into an address to play. "example.com/radio" is taken
    /// to be https. Otherwise says in plain words why not.
    /// </summary>
    public static bool TryParse(string? text, out string address, out string why)
    {
        address = "";
        text = text?.Trim().Trim('"', '\'', '<', '>');
        if (string.IsNullOrEmpty(text))
        {
            why = "Paste a link to a video, a sound or a radio stream.";
            return false;
        }
        if (text.Any(char.IsWhiteSpace))
        {
            why = "That doesn't look like one address.";
            return false;
        }
        if (!text.Contains("://") && text.Contains('.') && !text.StartsWith('/') && !text.Contains('\\') && !text.Contains(':'))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            why = "That isn't a web address.";
            return false;
        }
        if (uri.Scheme is not ("http" or "https"))
        {
            why = "Only web addresses starting with http or https can be played.";
            return false;
        }
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            // It would be saved in the queue and in playlists.
            why = "Addresses with a name and password in them aren't played.";
            return false;
        }
        address = uri.AbsoluteUri;
        why = "";
        return true;
    }

    /// <summary>What to call it in the queue: the file's name, or else the site's.</summary>
    public static string TitleOf(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return address;
        var last = uri.Segments.LastOrDefault()?.Trim('/');
        var name = string.IsNullOrEmpty(last) ? "" : System.IO.Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(last));
        return string.IsNullOrWhiteSpace(name) ? uri.Host : $"{name} ({uri.Host})";
    }
}
