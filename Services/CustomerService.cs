using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using static FTS_Care_Portal.Services.PortalService;

namespace FTS_Care_Portal.Services;

public sealed class CustomerService(PortalStore store, PortalService portal, AuthService auth, UserService users, TimeProvider clock)
{
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<bool> CreateCustomer(string code, string companyName, string[] services,
        string name, string address, string title, string origin)
    {
        var user = await portal.Change(actor =>
        {
            Require(actor.Role == PortalRole.Admin, "Bạn không có quyền thêm khách hàng.");
            code = code.Trim().ToUpperInvariant();
            Require(code.Length is >= 2 and <= 6 && code.All(char.IsAsciiLetterOrDigit), "Mã khách hàng gồm 2–6 chữ cái hoặc số.");
            Require(!store.Customers.ContainsKey(code), "Mã khách hàng đã tồn tại.");
            Require(services.Length > 0 && services.All(id => PortalStore.Services.Any(s => s.Code == id)), "Chọn ít nhất một dịch vụ hợp lệ.");
            companyName = Field(companyName, 120, "Tên khách hàng");
            var leader = users.NewUser(address, name, title, PortalRole.Leader, code);
            store.Customers.Add(code, new(code, companyName, services.Distinct().ToArray(), Now));
            store.Users.Add(leader.Id, leader);
            return leader;
        });
        return await users.TryInvite(user, origin);
    }

    public Task SetCustomerSuspended(string code, bool suspended) => portal.Change(actor =>
    {
        Require(actor.Role == PortalRole.Admin, "Bạn không có quyền đổi trạng thái khách hàng.");
        if (!store.Customers.TryGetValue(code, out var customer))
            throw new PortalException("Khách hàng không tồn tại.");

        var updated = customer.Copy();
        updated.Suspended = suspended;
        store.Customers[code] = updated;
        if (suspended)
            foreach (var user in store.Users.Values.Where(user => user.Company == code))
                auth.Revoke(user.Id);
        return true;
    });
}
