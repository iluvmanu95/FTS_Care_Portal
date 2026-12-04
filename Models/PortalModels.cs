namespace FTS_Care_Portal.Models;

public enum PortalRole { Admin, Leader, Member }
public enum TicketKind { Issue, Upgrade }
public enum TicketDecision { Close, Reopen, Approve, Revise }
public enum TicketState { Received, InProgress, AwaitingConfirmation, AwaitingApproval, Evaluating, Planned, Approved, Closed }

public record Customer(string Code, string Name, string[] Services, DateTimeOffset Since, bool Suspended = false);
public record PortalUser(Guid Id, string Email, string Name, string Title, PortalRole Role, string? Company,
    string? PasswordHash = null, bool Locked = false, DateTimeOffset? LastLogin = null,
    int Failures = 0, DateTimeOffset? LockUntil = null, bool IsDemo = false);
public record ServiceCatalogItem(string Code, string Name, string Project, string Description, string Version, string Contact);
public record TicketEvent(string Author, string Note, DateTimeOffset Date);
public record Ticket(string Id, Guid AuthorId, string Company, string Project, TicketKind Kind, string Title,
    string Body, string? Severity, DateTimeOffset Date, TicketState State, string? Employee,
    IReadOnlyList<TicketEvent> Events);
public record Review(string Id, Guid AuthorId, string Company, string Project, string? TicketId,
    string Employee, int ServiceScore, int StaffScore, string Note, DateTimeOffset Date);
public record ServiceNotice(string Id, string Kind, string Project, string Title, string Text, DateTimeOffset Date);
public record AccessLog(DateTimeOffset Date, string Email, string? Company, string Event, string? Detail = null);
public record UserInfo(Guid Id, string Email, string Name, string Title, PortalRole Role, string? Company,
    bool Locked, bool Activated, DateTimeOffset? LastLogin)
{
    public static UserInfo From(PortalUser user) => new(user.Id, user.Email, user.Name, user.Title,
        user.Role, user.Company, user.Locked, user.PasswordHash is not null, user.LastLogin);
}

public record PortalView(UserInfo Me, Customer[] Customers, UserInfo[] Users, ServiceCatalogItem[] Services,
    Ticket[] Tickets, Review[] Reviews, HashSet<string> ReviewedTickets, ServiceNotice[] Notices, HashSet<string> Reads, AccessLog[] Logs);

public static class PortalLabels
{
    public static string Label(this PortalRole role) => role switch
    {
        PortalRole.Admin => "Quản trị FTS", PortalRole.Leader => "Leader", _ => "Thành viên"
    };

    public static string Label(this TicketKind kind) => kind == TicketKind.Issue ? "Sự cố" : "Nâng cấp";

    public static string Label(this TicketState state) => state switch
    {
        TicketState.Received => "Đã tiếp nhận",
        TicketState.InProgress => "Đang xử lý",
        TicketState.AwaitingConfirmation => "Chờ bạn xác nhận",
        TicketState.AwaitingApproval => "Chờ bạn duyệt",
        TicketState.Evaluating => "Đang đánh giá",
        TicketState.Planned => "Đã lên kế hoạch",
        TicketState.Approved => "Đã duyệt",
        TicketState.Closed => "Đã đóng",
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    public static string LocalDate(this DateTimeOffset date, string format = "dd/MM/yyyy HH:mm") =>
        date.ToOffset(TimeSpan.FromHours(7)).ToString(format);
}
