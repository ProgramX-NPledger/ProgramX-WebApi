namespace ProgramX.Model;

public sealed class ServiceCatalogEntry
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public string IconUrl { get; set; } = string.Empty;
    public string PrimaryThemeColor { get; set; } = "#3557A6";
    public int DisplayOrder { get; set; }
    public string Audience { get; set; } = "All";
    public string Status { get; set; } = "Available";
}
