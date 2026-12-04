namespace FTS_Care_Portal.Models;

public enum TicketKind { Issue, Upgrade }

public enum TicketDecision { Close, Reopen, Approve, Revise }

public enum TicketState { Received, InProgress, AwaitingConfirmation, AwaitingApproval, Evaluating, Planned, Approved, Closed }

public record TicketEvent(string Author, string Note, DateTimeOffset Date);

public record Ticket(string Id, Guid AuthorId, string Company, string Project, TicketKind Kind, string Title,
    string Body, string? Severity, DateTimeOffset Date, TicketState State, string? Employee,
    IReadOnlyList<TicketEvent> Events);
