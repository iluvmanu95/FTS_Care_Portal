using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using static FTS_Care_Portal.Services.PortalService;

namespace FTS_Care_Portal.Services;

public sealed class NoticeService(PortalStore store, PortalService portal, TimeProvider clock)
{
    public static IReadOnlyList<string> NoticeKinds => Array.AsReadOnly(PortalStore.NoticeKinds);
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task PublishNotice(string project, string kind, string title, string body)
    {
        await portal.Change(user =>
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

    public Task<ServiceNotice> ReadNotice(string id) => portal.Change(user =>
    {
        if (!store.Notices.TryGetValue(id, out var notice) || (user.Role != PortalRole.Admin && !portal.InProject(user, notice.Project)))
            throw new PortalException("Không tìm thấy cập nhật.");
        if (user.Role != PortalRole.Admin)
        {
            if (!store.Reads.TryGetValue(user.Id, out var reads))
                store.Reads[user.Id] = reads = [];
            reads.Add(id);
        }
        return notice.Copy();
    });
}
