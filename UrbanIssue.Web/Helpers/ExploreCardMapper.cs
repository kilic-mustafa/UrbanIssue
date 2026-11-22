using UrbanIssue.Web.Services;
using UrbanIssue.Web.ViewModels.Shared;

namespace UrbanIssue.Web.Helpers;

/// <summary>Turns the raw card rows of <see cref="ExploreService"/> into the card view model (language and link chosen here).</summary>
public static class ExploreCardMapper
{
    public static IssueCardViewModel ToViewModel(this ExploreCard card, string href) => new()
    {
        Id = card.Id,
        Href = href,
        CategoryName = CultureHelper.IsEnglish ? card.NameEn : card.NameTr,
        CategoryIcon = card.Icon,
        CategoryTone = card.Tone,
        Description = card.Description,
        DistrictName = card.District,
        CityName = card.City,
        CoverPhotoPath = card.Cover,
        PhotoCount = card.PhotoCount,
        Status = card.Status,
        CreatedAt = card.CreatedAt,
        SupportCount = card.SupportCount,
        IsSupported = card.IsSupported
    };
}
