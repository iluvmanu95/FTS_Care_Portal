using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using static FTS_Care_Portal.Services.PortalService;

namespace FTS_Care_Portal.Services;

public sealed class TicketService(PortalStore store, PortalService portal, TimeProvider clock)
{
    public static IReadOnlyList<string> Staff => Array.AsReadOnly(PortalStore.Staff);
    public static IReadOnlyList<string> Severities => Array.AsReadOnly(PortalStore.Severities);
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<string> CreateTicket(TicketKind kind, string project, string title, string body, string? severity)
    {
        return await portal.Change(user =>
        {
            portal.CustomerProject(user, project);
            Require(Enum.IsDefined(kind), "Loại yêu cầu không hợp lệ.");
            Require(kind != TicketKind.Issue || PortalStore.Severities.Contains(severity), "Chọn mức độ ảnh hưởng.");
            title = Field(title, 120, "Tiêu đề");
            body = Field(body, 1800, "Nội dung");
            var id = (kind == TicketKind.Issue ? "SC-" : "NC-") + ++store.TicketNumber;
            store.Tickets.Add(id, new(id, user.Id, user.Company!, project, kind, title, body,
                kind == TicketKind.Issue ? severity : null, Now, TicketState.Received, null, []));
            return id;
        });
    }

    public async Task UpdateTicket(string id, TicketState expected, string? expectedEmployee, TicketState next, string? employee, string note)
    {
        await portal.Change(user =>
        {
            Require(user.Role == PortalRole.Admin, "Bạn không có quyền xử lý yêu cầu.");
            var ticket = FindTicket(user, id);
            Require(ticket.State == expected && ticket.Employee == expectedEmployee, "Yêu cầu đã thay đổi. Hãy mở lại chi tiết.");
            note = Field(note, 1500, "Phản hồi", optional: true);
            employee = string.IsNullOrEmpty(employee) ? null : employee;
            Require(Enum.IsDefined(next), "Trạng thái không hợp lệ.");
            Require(employee is null || PortalStore.Staff.Contains(employee), "Đầu mối FTS không hợp lệ.");
            Require(next is not (TicketState.InProgress or TicketState.AwaitingApproval or TicketState.AwaitingConfirmation) ||
                employee is not null, "Phân công đầu mối FTS trước khi chuyển trạng thái này.");
            Require(next != TicketState.AwaitingConfirmation || ticket.Kind == TicketKind.Issue, "Chỉ sự cố mới chờ xác nhận.");
            Require(next != TicketState.AwaitingApproval || ticket.Kind == TicketKind.Upgrade, "Chỉ đề xuất nâng cấp mới chờ duyệt.");
            var parts = new List<string>();
            if (next != ticket.State)
                parts.Add($"Chuyển trạng thái: {ticket.State.Label()} → {next.Label()}.");
            if (employee != ticket.Employee)
                parts.Add(employee is null ? "Bỏ phân công đầu mối." : $"Phân công đầu mối: {employee}.");
            if (note.Length > 0)
                parts.Add(note);
            Require(parts.Count > 0, "Chưa có thay đổi nào để lưu.");
            SaveTicket(ticket, next, employee, "FTS · " + user.Name, string.Join(" ", parts));
            return true;
        });
    }

    public async Task Reply(string id, TicketState expected, TicketDecision? decision, string note)
    {
        await portal.Change(user =>
        {
            Require(user.Role != PortalRole.Admin, "Dùng chức năng xử lý của FTS.");
            var ticket = FindTicket(user, id);
            Require(ticket.State == expected && ticket.State != TicketState.Closed, "Trạng thái đã thay đổi hoặc yêu cầu đã đóng.");
            note = Field(note, 1500, "Trao đổi", optional: true);
            var next = ticket.State;
            if (decision is not null)
            {
                var canConfirm = ticket.Kind == TicketKind.Issue && next == TicketState.AwaitingConfirmation &&
                    (ticket.AuthorId == user.Id || user.Role == PortalRole.Leader);
                var canApprove = ticket.Kind == TicketKind.Upgrade && next == TicketState.AwaitingApproval && user.Role == PortalRole.Leader;
                var (state, message) = decision switch
                {
                    TicketDecision.Close when canConfirm => (TicketState.Closed, "Xác nhận đã khắc phục."),
                    TicketDecision.Reopen when canConfirm => (TicketState.InProgress, "Yêu cầu xử lý tiếp."),
                    TicketDecision.Approve when canApprove => (TicketState.Approved, "Leader duyệt phương án nâng cấp."),
                    TicketDecision.Revise when canApprove => (TicketState.Evaluating, "Leader đề nghị điều chỉnh phương án."),
                    _ => throw new PortalException("Bạn không có quyền thực hiện quyết định này.")
                };
                next = state;
                note = (message + " " + note).TrimEnd();
            }
            Require(note.Length > 0, "Nhập tin nhắn hoặc chọn quyết định.");
            SaveTicket(ticket, next, ticket.Employee, user.Name, note);
            return true;
        });
    }

    internal Ticket FindTicket(PortalUser user, string id)
    {
        if (!store.Tickets.TryGetValue(id, out var ticket) || !Visible(user, ticket.Company, ticket.AuthorId))
            throw new PortalException("Không tìm thấy yêu cầu.");
        return ticket;
    }

    private void SaveTicket(Ticket ticket, TicketState next, string? employee, string author, string note)
    {
        store.Tickets[ticket.Id] = new(ticket.Id, ticket.AuthorId, ticket.Company, ticket.Project,
            ticket.Kind, ticket.Title, ticket.Body, ticket.Severity, ticket.Date, next, employee,
            [.. ticket.Events, new(author, note, Now)]);
    }
}
