using System.Globalization;
using System.Text.RegularExpressions;
using ReconMediaPlayer.Core.Help;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Tests;

public class WordsTests
{
    private static readonly string[] Others = ["es", "fr", "de"];

    [Fact]
    public void TheTableIsWellFormed()
    {
        Assert.Empty(Words.BadLines());
        Assert.Empty(Words.RepeatedPhrases());
        Assert.True(Words.Phrases.Count > 200);
    }

    [Fact]
    public void EveryPhraseHasAllThreeLanguages()
    {
        var empty = Words.Phrases.Where(p => Words.Row(p)!.Any(string.IsNullOrWhiteSpace)).ToList();
        Assert.True(empty.Count == 0, "Missing a translation:\n" + string.Join("\n", empty));
    }

    /// <summary>A translation that loses a blank, a menu key or the three dots is a broken one.</summary>
    [Fact]
    public void ATranslationKeepsWhatTheEnglishMustKeep()
    {
        var failures = new List<string>();
        foreach (var english in Words.Phrases)
        foreach (var (code, said) in Others.Zip(Words.Row(english)!))
        {
            if (Blanks(english) != Blanks(said)) failures.Add($"{code} blanks: {english}");
            if (english.Count(c => c == '_') != said.Count(c => c == '_')) failures.Add($"{code} menu key: {english}");
            if (english.EndsWith('…') != said.EndsWith('…')) failures.Add($"{code} dots: {english}");
            if (said != said.Trim()) failures.Add($"{code} spaces: {english}");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));

        static string Blanks(string text) =>
            string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x));
    }

    /// <summary>A language that is the English with a few words changed is one nobody finished.</summary>
    [Fact]
    public void MostPhrasesAreReallyTranslated()
    {
        foreach (var (code, at) in Others.Select((c, i) => (c, i)))
        {
            var same = Words.Phrases.Count(p => Words.Row(p)![at] == p);
            Assert.True(same < Words.Phrases.Count * 0.15, $"{code}: {same} of {Words.Phrases.Count} are the English");
        }
    }

    /// <summary>The words that come from Core are in the table: the tour and what a web address may say.</summary>
    [Fact]
    public void WhatCoreSaysIsInTheTable()
    {
        var missing = new List<string>();
        foreach (var step in Tutorial.Steps) missing.AddRange(new[] { step.Title, step.Text }.Where(t => Words.Row(t) is null));
        foreach (var bad in new[] { "", "ftp://example.com/a", "http://", "two words", "https://user:secret@example.com/a.mp3" })
            if (!WebAddress.TryParse(bad, out _, out var why) && Words.Row(why) is null) missing.Add(why);
        Assert.True(missing.Count == 0, "Not in the table:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void TheLanguageComesFromTheSettingOrTheComputer()
    {
        Assert.Equal("es", Words.Resolve("auto", new CultureInfo("es-MX")));
        Assert.Equal("de", Words.Resolve("auto", new CultureInfo("de-AT")));
        Assert.Equal("en", Words.Resolve("auto", new CultureInfo("ja-JP")));
        Assert.Equal("fr", Words.Resolve("fr", new CultureInfo("de-DE"))); // a choice beats the computer
        Assert.Equal("en", Words.Resolve("klingon", new CultureInfo("de-DE")));
        Assert.Equal("en", Words.Resolve(null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void APhraseIsSaidInEachLanguageAndFallsBackToEnglish()
    {
        Assert.Equal("_Archivo", Words.In("es", "_File"));
        Assert.Equal("_Datei", Words.In("de", "_File"));
        Assert.Equal("_File", Words.In("en", "_File"));
        Assert.Equal("nothing like it", Words.In("fr", "nothing like it"));
        Assert.Equal("Paso 2 de 6", string.Format(Words.In("es", "Step {0} of {1}"), 2, 6));
    }
}
