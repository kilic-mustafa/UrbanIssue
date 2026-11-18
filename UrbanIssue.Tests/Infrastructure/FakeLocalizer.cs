using Microsoft.Extensions.Localization;

namespace UrbanIssue.Tests.Infrastructure;

/// <summary>Returns the key itself (with arguments applied), so tests can check which resource key was used.</summary>
public class FakeLocalizer : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments]
        => new(name, arguments.Length == 0 ? name : string.Format(name + " {0}", arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
