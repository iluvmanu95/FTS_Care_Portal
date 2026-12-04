namespace FTS_Care_Portal.Models;

public sealed class ServiceCatalogItem
{
    public string Code { get; set; }
    public string Name { get; set; }
    public string Project { get; set; }
    public string Description { get; set; }
    public string Version { get; set; }
    public string Contact { get; set; }

    public ServiceCatalogItem(string code, string name, string project, string description, string version, string contact)
    {
        Code = code;
        Name = name;
        Project = project;
        Description = description;
        Version = version;
        Contact = contact;
    }

    internal ServiceCatalogItem Copy() => (ServiceCatalogItem)MemberwiseClone();
}

public sealed class ServiceNotice
{
    public string Id { get; set; }
    public string Kind { get; set; }
    public string Project { get; set; }
    public string Title { get; set; }
    public string Text { get; set; }
    public DateTimeOffset Date { get; set; }

    public ServiceNotice(string id, string kind, string project, string title, string text, DateTimeOffset date)
    {
        Id = id;
        Kind = kind;
        Project = project;
        Title = title;
        Text = text;
        Date = date;
    }

    internal ServiceNotice Copy() => (ServiceNotice)MemberwiseClone();
}
