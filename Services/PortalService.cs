using System.Net.Mail;
using System.Security.Claims;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using Microsoft.AspNetCore.Components.Authorization;

namespace FTS_Care_Portal.Services;

public sealed class PortalService(PortalStore store, AuthService auth, AuthenticationStateProvider authentication, TimeProvider clock)
{
    public static IReadOnlyList<string> Staff => Array.AsReadOnly(PortalStore.Staff);
    public static IReadOnlyList<string> Severities => Array.AsReadOnly(PortalStore.Severities);
    public static IReadOnlyList<string> NoticeKinds => Array.AsReadOnly(PortalStore.NoticeKinds);
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<bool> HasSession() => auth.Current(await Principal(), false) is not null;

    public async Task<PortalView?> View(bool activity = true)
    {
        var principal = await Principal();
        lock (store.Gate)
        {
            var user = auth.Current(principal, activity);
            if (user is null)
                return null;

            var admin = user.Role == PortalRole.Admin;
            var member = user.Role == PortalRole.Member;
            var services = PortalStore.Services.Where(s => admin || InProject(user, s.Code)).ToArray();
            var notices = store.Notices.Values.Where(n => services.Any(s => s.Code == n.Project)).OrderByDescending(n => n.Date).ToArray();
            var users = store.Users.Values.Where(u => admin || (u.Company == user.Company &&
                    (!member || u.Id == user.Id || u.Role == PortalRole.Leader)))
                .Select(UserInfo.From)
                .Select(u => member && u.Id != user.Id ? u with { Email = "", LastLogin = null } : u)
                .ToArray();
            var reads = store.Reads.TryGetValue(user.Id, out var ids) ? ids.ToHashSet() : [];
            var tickets = store.Tickets.Values.Where(t => Visible(user, t.Company, t.AuthorId)).OrderByDescending(t => t.Date).ToArray();
            var reviewed = store.Reviews.Where(r => r.TicketId is not null).Select(r => r.TicketId!).ToHashSet();
            return new(UserInfo.From(user),
                store.Customers.Values.Where(c => admin || c.Code == user.Company).Select(c => c with { Services = [..c.Services] }).ToArray(),
                users, services,
                tickets,
                store.Reviews.Where(r => Visible(user, r.Company, r.AuthorId)).OrderByDescending(r => r.Date).ToArray(),
                tickets.Where(t => reviewed.Contains(t.Id)).Select(t => t.Id).ToHashSet(),
                notices, reads, member ? [] : store.Logs.Where(l => admin || l.Company == user.Company).ToArray());
        }
    }

    public async Task<string> CreateTicket(TicketKind kind, string project, string title, string body, string? severity)
    {
        return await Change(user =>
        {
            CustomerProject(user, project);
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
        await Change(user =>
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
        await Change(user =>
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

    public async Task<string> CreateReview(string project, string? ticketId, int serviceScore, int staffScore, string note)
    {
        return await Change(user =>
        {
            var ticket = ticketId is null ? null : FindTicket(user, ticketId);
            if (ticket is not null)
            {
                Require(ticket.State == TicketState.Closed, "Yêu cầu chưa đóng.");
                Require(!store.Reviews.Any(r => r.TicketId == ticket.Id), "Yêu cầu này đã được đánh giá.");
                project = ticket.Project;
            }
            CustomerProject(user, project);
            Require(serviceScore is >= 1 and <= 5 && staffScore is >= 1 and <= 5, "Chọn điểm từ 1 đến 5.");
            var id = "DG-" + ++store.ReviewNumber;
            store.Reviews.Add(new(id, user.Id, user.Company!, project, ticketId,
                ticket?.Employee ?? PortalStore.Services.Single(s => s.Code == project).Contact,
                serviceScore, staffScore, Field(note, 1300, "Nhận xét", optional: true), Now));
            return id;
        });
    }

    public async Task PublishNotice(string project, string kind, string title, string body)
    {
        await Change(user =>
        {
            Require(user.Role == PortalRole.Admin, "Bạn không có quyền đăng cập nhật.");
            Require(PortalStore.Services.Any(s => s.Code == project), "Chọn dịch vụ.");
            Require(PortalStore.NoticeKinds.Contains(kind), "Chọn loại cập nhật.");
            title = Field(title, 140, "Tiêu đề");
            body = Field(body, 2000, "Nội dung");
            var id = $"UP-{++store.NoticeNumber:D3}";
            store.Notices.Add(id, new(id, kind, project, title, body, Now));
            return true;
        });
    }

    public Task<ServiceNotice> ReadNotice(string id) => Change(user =>
    {
        if (!store.Notices.TryGetValue(id, out var notice) || (user.Role != PortalRole.Admin && !InProject(user, notice.Project)))
            throw new PortalException("Không tìm thấy cập nhật.");
        if (user.Role != PortalRole.Admin)
        {
            if (!store.Reads.TryGetValue(user.Id, out var reads))
                store.Reads[user.Id] = reads = [];
            reads.Add(id);
        }
        return notice;
    });

    public async Task<bool> CreateCustomer(string code, string companyName, string[] services,
        string name, string address, string title, string origin)
    {
        var user = await Change(actor =>
        {
            Require(actor.Role == PortalRole.Admin, "Bạn không có quyền thêm khách hàng.");
            code = code.Trim().ToUpperInvariant();
            Require(code.Length is >= 2 and <= 6 && code.All(char.IsAsciiLetterOrDigit), "Mã khách hàng gồm 2–6 chữ cái hoặc số.");
            Require(!store.Customers.ContainsKey(code), "Mã khách hàng đã tồn tại.");
            Require(services.Length > 0 && services.All(id => PortalStore.Services.Any(s => s.Code == id)), "Chọn ít nhất một dịch vụ hợp lệ.");
            companyName = Field(companyName, 120, "Tên khách hàng");
            var leader = NewUser(address, name, title, PortalRole.Leader, code);
            store.Customers.Add(code, new(code, companyName, services.Distinct().ToArray(), Now));
            store.Users.Add(leader.Id, leader);
            return leader;
        });
        return await TryInvite(user, origin);
    }

    public Task SetCustomerSuspended(string code, bool suspended) => Change(actor =>
    {
        Require(actor.Role == PortalRole.Admin, "Bạn không có quyền đổi trạng thái khách hàng.");
        if (!store.Customers.TryGetValue(code, out var customer))
            throw new PortalException("Khách hàng không tồn tại.");

        store.Customers[code] = customer with { Suspended = suspended };
        if (suspended)
            foreach (var user in store.Users.Values.Where(user => user.Company == code))
                auth.Revoke(user.Id);
        return true;
    });

    public async Task<bool> CreateUser(string address, string name, string title, PortalRole role, string? company, string origin)
    {
        var user = await Change(actor =>
        {
            Require(actor.Role is PortalRole.Admin or PortalRole.Leader, "Bạn không có quyền tạo tài khoản.");
            if (actor.Role == PortalRole.Leader)
            {
                company = actor.Company;
                role = PortalRole.Member;
            }
            Require(role is PortalRole.Member or PortalRole.Leader, "Vai trò không hợp lệ.");
            Require(company is not null && store.Customers.ContainsKey(company), "Chọn khách hàng.");
            var created = NewUser(address, name, title, role, company!);
            store.Users.Add(created.Id, created);
            return created;
        });
        return await TryInvite(user, origin);
    }

    public async Task UpdateUser(Guid id, string name, string title, PortalRole role)
    {
        await Change(actor =>
        {
            var user = ManagedUser(actor, id);
            var nextRole = user.Role;
            if (actor.Role == PortalRole.Admin && user.Role != PortalRole.Admin)
            {
                Require(role is PortalRole.Member or PortalRole.Leader, "Vai trò không hợp lệ.");
                nextRole = role;
            }
            store.Users[id] = user with { Name = Field(name, 80, "Họ tên"), Title = Field(title, 80, "Chức danh", true), Role = nextRole };
            if (user.Role != nextRole)
                auth.Revoke(id);
            return true;
        });
    }

    public async Task SetLocked(Guid id, bool locked, bool confirmed)
    {
        await Change(actor =>
        {
            var user = ManagedUser(actor, id);
            Require(actor.Id != id, "Bạn không thể khóa tài khoản của mình.");
            if (locked && !user.Locked && user.Role == PortalRole.Leader &&
                store.Users.Values.Count(u => u.Company == user.Company && u.Role == PortalRole.Leader && !u.Locked && u.PasswordHash is not null) == 1 &&
                user.PasswordHash is not null)
                Require(confirmed, "Đây là Leader hoạt động cuối cùng. Hãy xác nhận trước khi khóa.");
            store.Users[id] = user with { Locked = locked, Failures = 0, LockUntil = null };
            if (locked)
                auth.Revoke(id);
            return true;
        });
    }

    public async Task ResendInvitation(Guid id, string origin)
    {
        var user = await Change(actor =>
        {
            var account = ManagedUser(actor, id);
            Require(!account.Locked && account.PasswordHash is null, "Tài khoản đã kích hoạt hoặc đang bị khóa.");
            return account;
        });
        await auth.Invite(user, origin);
    }

    private async Task<bool> TryInvite(PortalUser user, string origin)
    {
        try
        {
            await auth.Invite(user, origin);
            return true;
        }
        catch (PortalException)
        {
            return false;
        }
    }

    private PortalUser NewUser(string address, string name, string title, PortalRole role, string company)
    {
        address = Field(address, 120, "Email").ToLowerInvariant();
        Require(MailAddress.TryCreate(address, out var parsed) && parsed.Address == address, "Email không hợp lệ.");
        Require(!store.Users.Values.Any(u => u.Email == address), "Email đã có tài khoản.");
        return new(Guid.NewGuid(), address, Field(name, 80, "Họ tên"), Field(title, 80, "Chức danh", true), role, company);
    }

    private PortalUser ManagedUser(PortalUser actor, Guid id)
    {
        if (!store.Users.TryGetValue(id, out var user) ||
            (actor.Role != PortalRole.Admin && !(actor.Role == PortalRole.Leader && user.Company == actor.Company && user.Role == PortalRole.Member)))
            throw new PortalException("Không tìm thấy tài khoản có thể quản lý.");
        return user;
    }

    private static bool Visible(PortalUser user, string company, Guid owner) => user.Role == PortalRole.Admin ||
        (company == user.Company && (user.Role == PortalRole.Leader || owner == user.Id));

    private Ticket FindTicket(PortalUser user, string id)
    {
        if (!store.Tickets.TryGetValue(id, out var ticket) || !Visible(user, ticket.Company, ticket.AuthorId))
            throw new PortalException("Không tìm thấy yêu cầu.");
        return ticket;
    }

    private void SaveTicket(Ticket ticket, TicketState next, string? employee, string author, string note) =>
        store.Tickets[ticket.Id] = ticket with { State = next, Employee = employee,
            Events = [.. ticket.Events, new(author, note, Now)] };

    private bool InProject(PortalUser user, string project) => user.Company is not null &&
        store.Customers.TryGetValue(user.Company, out var customer) && customer.Services.Contains(project);

    private void CustomerProject(PortalUser user, string project) =>
        Require(user.Role != PortalRole.Admin && InProject(user, project), "Chọn dự án công ty đang sử dụng.");

    private async Task<ClaimsPrincipal> Principal() => (await authentication.GetAuthenticationStateAsync()).User;

    private async Task<T> Change<T>(Func<PortalUser, T> action)
    {
        var principal = await Principal();
        lock (store.Gate)
        {
            var actor = auth.Current(principal, true) ?? throw new PortalException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
            return action(actor);
        }
    }

    private static string Field(string value, int limit, string label, bool optional = false)
    {
        value = value.Trim();
        Require((optional || value.Length > 0) && value.Length <= limit,
            $"{label} {(optional ? "" : "là bắt buộc và ")}tối đa {limit} ký tự.");
        return value;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new PortalException(message);
    }
}
