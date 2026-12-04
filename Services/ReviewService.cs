using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using static FTS_Care_Portal.Services.PortalService;

namespace FTS_Care_Portal.Services;

public sealed class ReviewService(PortalStore store, PortalService portal, TicketService tickets, TimeProvider clock)
{
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<string> CreateReview(string project, string? ticketId, int serviceScore, int staffScore, string note)
    {
        return await portal.Change(user =>
        {
            var ticket = ticketId is null ? null : tickets.FindTicket(user, ticketId);
            if (ticket is not null)
            {
                Require(ticket.State == TicketState.Closed, "Yêu cầu chưa đóng.");
                Require(!store.Reviews.Any(r => r.TicketId == ticket.Id), "Yêu cầu này đã được đánh giá.");
                project = ticket.Project;
            }
            portal.CustomerProject(user, project);
            Require(serviceScore is >= 1 and <= 5 && staffScore is >= 1 and <= 5, "Chọn điểm từ 1 đến 5.");
            var id = "DG-" + ++store.ReviewNumber;
            store.Reviews.Add(new(id, user.Id, user.Company!, project, ticketId,
                ticket?.Employee ?? PortalStore.Services.Single(s => s.Code == project).Contact,
                serviceScore, staffScore, Field(note, 1300, "Nhận xét", optional: true), Now));
            return id;
        });
    }
}
