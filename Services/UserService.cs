using System.Net.Mail;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using static FTS_Care_Portal.Services.PortalService;

namespace FTS_Care_Portal.Services;

public sealed class UserService(PortalStore store, PortalService portal, AuthService auth)
{
    public async Task<bool> CreateUser(string address, string name, string title, PortalRole role, string? company, string origin)
    {
        var user = await portal.Change(actor =>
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
        await portal.Change(actor =>
        {
            var user = ManagedUser(actor, id);
            var nextRole = user.Role;
            if (actor.Role == PortalRole.Admin && user.Role != PortalRole.Admin)
            {
                Require(role is PortalRole.Member or PortalRole.Leader, "Vai trò không hợp lệ.");
                nextRole = role;
            }
            var updated = user.Copy();
            updated.Name = Field(name, 80, "Họ tên");
            updated.Title = Field(title, 80, "Chức danh", true);
            updated.Role = nextRole;
            store.Users[id] = updated;
            if (user.Role != nextRole)
                auth.Revoke(id);
            return true;
        });
    }

    public async Task SetLocked(Guid id, bool locked, bool confirmed)
    {
        await portal.Change(actor =>
        {
            var user = ManagedUser(actor, id);
            Require(actor.Id != id, "Bạn không thể khóa tài khoản của mình.");
            if (locked && !user.Locked && user.Role == PortalRole.Leader &&
                store.Users.Values.Count(u => u.Company == user.Company && u.Role == PortalRole.Leader && !u.Locked && u.PasswordHash is not null) == 1 &&
                user.PasswordHash is not null)
                Require(confirmed, "Đây là Leader hoạt động cuối cùng. Hãy xác nhận trước khi khóa.");
            var updated = user.Copy();
            updated.Locked = locked;
            updated.Failures = 0;
            updated.LockUntil = null;
            store.Users[id] = updated;
            if (locked)
                auth.Revoke(id);
            return true;
        });
    }

    public async Task ResendInvitation(Guid id, string origin)
    {
        var user = await portal.Change(actor =>
        {
            var account = ManagedUser(actor, id);
            Require(!account.Locked && account.PasswordHash is null, "Tài khoản đã kích hoạt hoặc đang bị khóa.");
            return account;
        });
        await auth.Invite(user, origin);
    }

    internal async Task<bool> TryInvite(PortalUser user, string origin)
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

    internal PortalUser NewUser(string address, string name, string title, PortalRole role, string company)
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
}
