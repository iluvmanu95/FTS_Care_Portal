namespace FTS_Care_Portal.Models;

public sealed class PortalView
{
    public UserInfo Me { get; set; }
    public Customer[] Customers { get; set; }
    public UserInfo[] Users { get; set; }
    public ServiceCatalogItem[] Services { get; set; }
    public Ticket[] Tickets { get; set; }
    public Review[] Reviews { get; set; }
    public HashSet<string> ReviewedTickets { get; set; }
    public ServiceNotice[] Notices { get; set; }
    public HashSet<string> Reads { get; set; }
    public AccessLog[] Logs { get; set; }

    public PortalView(UserInfo me, Customer[] customers, UserInfo[] users, ServiceCatalogItem[] services,
        Ticket[] tickets, Review[] reviews, HashSet<string> reviewedTickets, ServiceNotice[] notices, HashSet<string> reads, AccessLog[] logs)
    {
        Me = me;
        Customers = customers;
        Users = users;
        Services = services;
        Tickets = tickets;
        Reviews = reviews;
        ReviewedTickets = reviewedTickets;
        Notices = notices;
        Reads = reads;
        Logs = logs;
    }
}
