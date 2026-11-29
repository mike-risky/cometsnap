using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Cometsnap.Core.Localization;

namespace Cometsnap.Core.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("fr-CH", "fr")]
    [InlineData("de-DE", "de")]
    [InlineData("it-IT", "it")]
    [InlineData("en-US", "en")]
    [InlineData("es-MX", "es")]
    [InlineData("pt-BR", "pt")]
    [InlineData("pt-PT", "pt")]
    [InlineData("zh-CN", "zh")]
    [InlineData("zh-TW", "zh")]
    [InlineData("hi-IN", "hi")]
    [InlineData("ja-JP", "en")]
    [InlineData("ru-RU", "en")]
    public void System_language_falls_back_to_English(string culture, string expected) =>
        Assert.Equal(expected, L.FromCulture(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Translates_and_falls_back()
    {
        try
        {
            L.Use("fr");
            Assert.Equal("Copié !", L.T("Copied!"));
            Assert.Equal("Couleur 3", L.F("Color {0}", 3));
            Assert.Equal("not a known text", L.T("not a known text"));
            L.Use("", CultureInfo.GetCultureInfo("de-AT"));
            Assert.Equal("de", L.Language);
            L.Use("xx");
            Assert.Equal("en", L.Language);
            Assert.Equal("Copied!", L.T("Copied!"));
        }
        finally
        {
            L.Use("en");
        }
    }

    [Fact]
    public void Every_text_in_the_app_is_translated_with_the_same_placeholders()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var keys = new HashSet<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"L\.[TF]\(""((?:[^""\\]|\\.)*)"""))
                keys.Add(Regex.Unescape(m.Groups[1].Value));
        }
        Assert.NotEmpty(keys);
        foreach (var code in L.Languages.Select(l => l.Code).Where(c => c != "en"))
        {
            var table = L.Table(code)!;
            foreach (var key in keys)
            {
                Assert.True(table.TryGetValue(key, out var text) && text.Length > 0, $"{code}: missing \"{key}\"");
                Assert.Equal(Placeholders(key), Placeholders(text!));
            }
        }
    }

    [Fact]
    public void Minimal_mode_swaps_the_spacey_texts_for_plain_ones()
    {
        try
        {
            L.Use("fr");
            Assert.Equal("Constellation", L.T("Constellation"));
            L.Plain = true;
            Assert.Equal("Relier les étapes", L.T("Constellation"));
            Assert.Equal("Paramètres", L.T("MISSION CONTROL"));
            Assert.Equal("Copié !", L.T("Copied!")); // ordinary texts are unchanged
            L.Use("en");
            Assert.Equal("Settings", L.T("MISSION CONTROL"));
        }
        finally
        {
            L.Plain = false;
            L.Use("en");
        }
    }

    [Fact]
    public void Every_plain_text_exists_in_every_language_with_the_same_placeholders()
    {
        foreach (var (key, values) in PlainStrings.All)
        {
            Assert.Equal(L.Languages.Length, values.Length);
            Assert.True(L.Table("fr")!.ContainsKey(key), $"plain text for an unknown key \"{key}\"");
            foreach (var v in values)
            {
                Assert.False(string.IsNullOrWhiteSpace(v), key);
                Assert.Equal(Placeholders(key), Placeholders(v));
            }
        }
    }

    private static string Placeholders(string s) =>
        string.Join(",", Regex.Matches(s, @"\{\d[^}]*\}").Select(m => m.Value).Distinct().OrderBy(v => v));

    private static string RepoRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}
