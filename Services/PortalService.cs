using System.Security.Claims;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using Microsoft.AspNetCore.Components.Authorization;

namespace FTS_Care_Portal.Services;

public sealed class PortalService(PortalStore store, AuthService auth, AuthenticationStateProvider authentication)
{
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
            var services = PortalStore.Services.Where(s => admin || InProject(user, s.Code)).Select(s => s.Copy()).ToArray();
            var notices = store.Notices.Values.Where(n => services.Any(s => s.Code == n.Project))
                .OrderByDescending(n => n.Date).Select(n => n.Copy()).ToArray();
            var users = store.Users.Values.Where(u => admin || (u.Company == user.Company &&
                    (!member || u.Id == user.Id || u.Role == PortalRole.Leader)))
                .Select(u => UserInfo.From(u, hideContact: member && u.Id != user.Id))
                .ToArray();
            var reads = store.Reads.TryGetValue(user.Id, out var ids) ? ids.ToHashSet() : [];
            var tickets = store.Tickets.Values.Where(t => Visible(user, t.Company, t.AuthorId))
                .OrderByDescending(t => t.Date).Select(t => t.Copy()).ToArray();
            var reviewed = store.Reviews.Where(r => r.TicketId is not null).Select(r => r.TicketId!).ToHashSet();
            return new(UserInfo.From(user),
                store.Customers.Values.Where(c => admin || c.Code == user.Company).Select(c => c.Copy()).ToArray(),
                users, services,
                tickets,
                store.Reviews.Where(r => Visible(user, r.Company, r.AuthorId)).OrderByDescending(r => r.Date).Select(r => r.Copy()).ToArray(),
                tickets.Where(t => reviewed.Contains(t.Id)).Select(t => t.Id).ToHashSet(),
                notices, reads, member ? [] : store.Logs.Where(l => admin || l.Company == user.Company).Select(l => l.Copy()).ToArray());
        }
    }

    internal static bool Visible(PortalUser user, string company, Guid owner) => user.Role == PortalRole.Admin ||
        (company == user.Company && (user.Role == PortalRole.Leader || owner == user.Id));

    internal bool InProject(PortalUser user, string project) => user.Company is not null &&
        store.Customers.TryGetValue(user.Company, out var customer) && customer.Services.Contains(project);

    internal void CustomerProject(PortalUser user, string project) =>
        Require(user.Role != PortalRole.Admin && InProject(user, project), "Chọn dự án công ty đang sử dụng.");

    private async Task<ClaimsPrincipal> Principal() => (await authentication.GetAuthenticationStateAsync()).User;

    internal async Task<T> Change<T>(Func<PortalUser, T> action)
    {
        var principal = await Principal();
        lock (store.Gate)
        {
            var actor = auth.Current(principal, true) ?? throw new PortalException("Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.");
            return action(actor);
        }
    }

    internal static string Field(string value, int limit, string label, bool optional = false)
    {
        value = value.Trim();
        Require((optional || value.Length > 0) && value.Length <= limit,
            $"{label} {(optional ? "" : "là bắt buộc và ")}tối đa {limit} ký tự.");
        return value;
    }

    internal static void Require(bool condition, string message)
    {
        if (!condition)
            throw new PortalException(message);
    }
}
