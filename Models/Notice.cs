namespace FTS_Care_Portal.Models;

public record ServiceCatalogItem(string Code, string Name, string Project, string Description, string Version, string Contact);

public record ServiceNotice(string Id, string Kind, string Project, string Title, string Text, DateTimeOffset Date);
