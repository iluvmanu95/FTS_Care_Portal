using FTS_Care_Portal.Models;

namespace FTS_Care_Portal.Data;

public sealed class PortalStore
{
    internal object Gate { get; } = new();
    internal Dictionary<string, Customer> Customers { get; } = [];
    internal Dictionary<Guid, PortalUser> Users { get; } = [];
    internal Dictionary<string, Ticket> Tickets { get; } = [];
    internal List<Review> Reviews { get; } = [];
    internal Dictionary<string, ServiceNotice> Notices { get; } = [];
    internal Dictionary<Guid, HashSet<string>> Reads { get; } = [];
    internal List<AccessLog> Logs { get; } = [];
    internal int TicketNumber = 105;
    internal int ReviewNumber = 200;
    internal int NoticeNumber;

    internal static readonly string[] Staff = ["Nguyễn Minh Anh", "Lê Thu Hà", "Trần Quốc Bảo"];
    internal static readonly string[] Severities = ["Ảnh hưởng một người", "Ảnh hưởng nhiều người", "Gián đoạn công việc"];
    internal static readonly string[] NoticeKinds = ["Phiên bản mới", "Bảo trì"];
    internal static readonly ServiceCatalogItem[] Services =
    [
        new("HRM", "FTSHRM", "Triển khai FTSHRM", "Hồ sơ nhân sự, chấm công và tính lương.", "2026.12", Staff[0]),
        new("AMS", "FT.eAMS", "Quản lý tài sản FT.eAMS", "Hồ sơ tài sản, công cụ dụng cụ và bảo dưỡng.", "2026.11", Staff[1])
    ];

    public PortalStore(IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
            DemoSeed.Load(this);
    }

    internal void Log(PortalUser? user, string email, string action, DateTimeOffset now, string? detail = null)
    {
        Logs.Insert(0, new(now, email, user?.Company, action, detail));
        if (Logs.Count > 500)
            Logs.RemoveAt(500);
    }
}
