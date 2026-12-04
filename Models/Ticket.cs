namespace FTS_Care_Portal.Models;

public enum TicketKind { Issue, Upgrade }

public enum TicketDecision { Close, Reopen, Approve, Revise }

public enum TicketState { Received, InProgress, AwaitingConfirmation, AwaitingApproval, Evaluating, Planned, Approved, Closed }

public sealed class TicketEvent
{
    public string Author { get; set; }
    public string Note { get; set; }
    public DateTimeOffset Date { get; set; }

    public TicketEvent(string author, string note, DateTimeOffset date)
    {
        Author = author;
        Note = note;
        Date = date;
    }

    internal TicketEvent Copy() => (TicketEvent)MemberwiseClone();
}

public sealed class Ticket
{
    public string Id { get; set; }
    public Guid AuthorId { get; set; }
    public string Company { get; set; }
    public string Project { get; set; }
    public TicketKind Kind { get; set; }
    public string Title { get; set; }
    public string Body { get; set; }
    public string? Severity { get; set; }
    public DateTimeOffset Date { get; set; }
    public TicketState State { get; set; }
    public string? Employee { get; set; }
    public IReadOnlyList<TicketEvent> Events { get; set; }

    public Ticket(string id, Guid authorId, string company, string project,
        TicketKind kind, string title, string body, string? severity, DateTimeOffset date, TicketState state, string? employee, IReadOnlyList<TicketEvent> events)
    {
        Id = id;
        AuthorId = authorId;
        Company = company;
        Project = project;
        Kind = kind;
        Title = title;
        Body = body;
        Severity = severity;
        Date = date;
        State = state;
        Employee = employee;
        Events = events;
    }

    internal Ticket Copy()
    {
        var copy = (Ticket)MemberwiseClone();
        copy.Events = Events.Select(item => item.Copy()).ToArray();
        return copy;
    }
}
