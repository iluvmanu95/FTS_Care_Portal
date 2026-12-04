namespace FTS_Care_Portal.Models;

public record Review(string Id, Guid AuthorId, string Company, string Project, string? TicketId,
    string Employee, int ServiceScore, int StaffScore, string Note, DateTimeOffset Date);
