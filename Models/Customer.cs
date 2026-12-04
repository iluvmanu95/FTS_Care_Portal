namespace FTS_Care_Portal.Models;

public record Customer(string Code, string Name, string[] Services, DateTimeOffset Since, bool Suspended = false);
