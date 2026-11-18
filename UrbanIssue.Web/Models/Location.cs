namespace UrbanIssue.Web.Models;

public class City
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<District> Districts { get; set; } = [];
}

public class District
{
    public int Id { get; set; }
    public int CityId { get; set; }
    public City City { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
}
