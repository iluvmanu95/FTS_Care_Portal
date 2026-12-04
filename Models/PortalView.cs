namespace FTS_Care_Portal.Models;

public record PortalView(UserInfo Me, Customer[] Customers, UserInfo[] Users, ServiceCatalogItem[] Services,
    Ticket[] Tickets, Review[] Reviews, HashSet<string> ReviewedTickets, ServiceNotice[] Notices, HashSet<string> Reads, AccessLog[] Logs);
