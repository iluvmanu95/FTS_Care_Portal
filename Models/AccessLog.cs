namespace FTS_Care_Portal.Models;

public record AccessLog(DateTimeOffset Date, string Email, string? Company, string Event, string? Detail = null);
