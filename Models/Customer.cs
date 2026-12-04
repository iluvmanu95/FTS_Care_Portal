namespace FTS_Care_Portal.Models;

public sealed class Customer
{
    public string Code { get; set; }
    public string Name { get; set; }
    public string[] Services { get; set; }
    public DateTimeOffset Since { get; set; }
    public bool Suspended { get; set; }

    public Customer(string code, string name, string[] services, DateTimeOffset since, bool suspended = false)
    {
        Code = code;
        Name = name;
        Services = services;
        Since = since;
        Suspended = suspended;
    }

    internal Customer Copy()
    {
        var copy = (Customer)MemberwiseClone();
        copy.Services = [.. Services];
        return copy;
    }
}
