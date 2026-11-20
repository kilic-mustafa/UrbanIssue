using System.Text.RegularExpressions;
using System.Xml.Linq;
using UrbanIssue.Tests.Infrastructure;

namespace UrbanIssue.Tests.Unit;

/// <summary>The Turkish and English resource files must contain exactly the same keys, and every key used in the code must exist.</summary>
public partial class ResourceTests
{
    private static readonly string WebRoot = Path.Combine(TestDatabase.RepoRoot, "UrbanIssue.Web");

    private static Dictionary<string, string> Load(string language)
    {
        var path = Path.Combine(WebRoot, "Resources", $"SharedResource.{language}.resx");
        return XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string?)e.Element("value") ?? string.Empty);
    }

    [Fact]
    public void Turkish_and_english_files_have_the_same_keys()
    {
        var tr = Load("tr").Keys.ToHashSet();
        var en = Load("en").Keys.ToHashSet();

        Assert.Empty(tr.Except(en).OrderBy(k => k)); // missing in English
        Assert.Empty(en.Except(tr).OrderBy(k => k)); // missing in Turkish
    }

    [Fact]
    public void No_value_is_empty()
    {
        foreach (var language in new[] { "tr", "en" })
        {
            var empty = Load(language).Where(p => string.IsNullOrWhiteSpace(p.Value)).Select(p => p.Key).ToList();
            Assert.True(empty.Count == 0, $"Empty values in {language}: {string.Join(", ", empty)}");
        }
    }

    [Fact]
    public void Keys_are_sorted_alphabetically()
    {
        var keys = Load("tr").Keys.ToList();
        Assert.Equal(keys.OrderBy(k => k, StringComparer.Ordinal), keys);
    }

    [Fact]
    public void Keys_follow_the_Area_Item_naming()
    {
        var bad = Load("tr").Keys.Where(k => !Regex.IsMatch(k, "^[A-Z][A-Za-z0-9]*(_[A-Za-z0-9]+)+$")).ToList();
        Assert.True(bad.Count == 0, "Keys that do not follow Area_Item: " + string.Join(", ", bad));
    }

    [Fact]
    public void Placeholders_are_the_same_in_both_languages()
    {
        var tr = Load("tr");
        var en = Load("en");
        foreach (var (key, trValue) in tr)
        {
            var trPlaceholders = Placeholders(trValue);
            var enPlaceholders = Placeholders(en[key]);
            Assert.True(trPlaceholders.SetEquals(enPlaceholders), $"Placeholders of {key} differ: [{string.Join(",", trPlaceholders)}] vs [{string.Join(",", enPlaceholders)}]");
        }
    }

    [Fact]
    public void Demo_only_keys_are_not_in_the_resource_files()
    {
        Assert.DoesNotContain(Load("tr").Keys, k => k.StartsWith("Demo_", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_key_used_in_views_and_code_exists()
    {
        var known = Load("tr").Keys.ToHashSet();
        var used = new Dictionary<string, string>(); // key -> first file

        var files = Directory.EnumerateFiles(WebRoot, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cshtml") || f.EndsWith(".cs"))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"));

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var key in ExtractKeys(text))
            {
                if (!used.ContainsKey(key)) used[key] = Path.GetRelativePath(WebRoot, file);
            }
        }

        var missing = used.Where(p => !known.Contains(p.Key)).Select(p => $"{p.Key} ({p.Value})").OrderBy(s => s).ToList();
        Assert.True(missing.Count == 0, "Keys used but not defined: " + string.Join("; ", missing));
        Assert.True(used.Count > 40, "The scan found suspiciously few keys.");
    }

    private static HashSet<string> Placeholders(string value)
        => Regex.Matches(value, @"\{(\w+)\}").Select(m => m.Groups[1].Value).ToHashSet();

    [Theory]
    [InlineData("Status_", new[] { "New", "UnderReview", "InProgress", "Solved", "Rejected" })]
    [InlineData("Role_", new[] { "Citizen", "InstitutionUser", "SuperAdmin", "Guest" })]
    [InlineData("Notif_", new[] { "SupportedSolved" })]
    [InlineData("Error_", new[] { "403_Title", "403_Text", "404_Title", "404_Text", "500_Title", "500_Text", "BackHome" })]
    [InlineData("Home_Step", new[] { "Snap", "SnapText", "Send", "SendText", "Solve", "SolveText" })]
    [InlineData("Home_Feat", new[] { "Routing", "RoutingText", "Track", "TrackText", "Message", "MessageText", "Community", "CommunityText" })]
    public void Dynamic_keys_exist(string prefix, string[] suffixes)
    {
        var known = Load("tr").Keys.ToHashSet();
        var missing = suffixes.Select(s => prefix + s).Where(k => !known.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "Missing dynamic keys: " + string.Join(", ", missing));
    }

    private static readonly Regex[] KeyPatterns =
    [
        // L["Key"] / localizer["Key", args] / L.Named("Key", ...) (dynamic keys such as L["A_" + x] are skipped)
        new(@"\b(?:L|localizer)(?:\.Named\(|\[)\s*""([A-Z]\w*_\w+)""(?=\s*[\],])"),
        new(@"ErrorMessage\s*=\s*""([A-Z]\w*_\w+)"""),
        new(@"\bName\s*=\s*""(Field_\w+)"""),
        new(@"ComingSoon\(\s*""([A-Z]\w*_\w+)""(?:\s*,\s*""([A-Z]\w*_\w+)"")?"),
        new(@"SetToast\(\s*""([A-Z]\w*_\w+)"""),
        new(@"SideLinkViewModel\([^)]*,\s*""([A-Z]\w*_\w+)""\)"),
        new(@"EmptyStateViewModel\(\s*""[^""]+""\s*,\s*""([A-Z]\w*_\w+)""\s*,\s*""([A-Z]\w*_\w+)"""),
    ];

    private static IEnumerable<string> ExtractKeys(string text)
        => KeyPatterns.SelectMany(p => p.Matches(text).SelectMany(m => m.Groups.Cast<Group>().Skip(1).Where(g => g.Success).Select(g => g.Value)));
}
