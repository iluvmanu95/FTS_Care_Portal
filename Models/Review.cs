namespace FTS_Care_Portal.Models;

public sealed class Review
{
    public string Id { get; set; }
    public Guid AuthorId { get; set; }
    public string Company { get; set; }
    public string Project { get; set; }
    public string? TicketId { get; set; }
    public string Employee { get; set; }
    public int ServiceScore { get; set; }
    public int StaffScore { get; set; }
    public string Note { get; set; }
    public DateTimeOffset Date { get; set; }

    public Review(string id, Guid authorId, string company, string project,
        string? ticketId, string employee, int serviceScore, int staffScore, string note, DateTimeOffset date)
    {
        Id = id;
        AuthorId = authorId;
        Company = company;
        Project = project;
        TicketId = ticketId;
        Employee = employee;
        ServiceScore = serviceScore;
        StaffScore = staffScore;
        Note = note;
        Date = date;
    }

    internal Review Copy() => (Review)MemberwiseClone();
}
