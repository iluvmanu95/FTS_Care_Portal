namespace FTS_Care_Portal.Models;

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
