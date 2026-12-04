namespace FTS_Care_Portal.Models;

public sealed class AccessLog
{
    public DateTimeOffset Date { get; set; }
    public string Email { get; set; }
    public string? Company { get; set; }
    public string Event { get; set; }
    public string? Detail { get; set; }

    public AccessLog(DateTimeOffset date, string email, string? company, string action, string? detail = null)
    {
        Date = date;
        Email = email;
        Company = company;
        Event = action;
        Detail = detail;
    }

    internal AccessLog Copy() => (AccessLog)MemberwiseClone();
}
