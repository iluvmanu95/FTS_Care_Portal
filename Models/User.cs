namespace FTS_Care_Portal.Models;

public enum PortalRole { Admin, Leader, Member }

public sealed class PortalUser
{
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string Name { get; set; }
    public string Title { get; set; }
    public PortalRole Role { get; set; }
    public string? Company { get; set; }
    public string? PasswordHash { get; set; }
    public bool Locked { get; set; }
    public DateTimeOffset? LastLogin { get; set; }
    public int Failures { get; set; }
    public DateTimeOffset? LockUntil { get; set; }
    public bool IsDemo { get; set; }

    public PortalUser(Guid id, string email, string name, string title, PortalRole role, string? company,
        string? passwordHash = null, bool locked = false, DateTimeOffset? lastLogin = null,
        int failures = 0, DateTimeOffset? lockUntil = null, bool isDemo = false)
    {
        Id = id;
        Email = email;
        Name = name;
        Title = title;
        Role = role;
        Company = company;
        PasswordHash = passwordHash;
        Locked = locked;
        LastLogin = lastLogin;
        Failures = failures;
        LockUntil = lockUntil;
        IsDemo = isDemo;
    }

    internal PortalUser Copy() => (PortalUser)MemberwiseClone();
}

public sealed class UserInfo
{
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string Name { get; set; }
    public string Title { get; set; }
    public PortalRole Role { get; set; }
    public string? Company { get; set; }
    public bool Locked { get; set; }
    public bool Activated { get; set; }
    public DateTimeOffset? LastLogin { get; set; }

    public UserInfo(Guid id, string email, string name, string title,
        PortalRole role, string? company, bool locked, bool activated, DateTimeOffset? lastLogin)
    {
        Id = id;
        Email = email;
        Name = name;
        Title = title;
        Role = role;
        Company = company;
        Locked = locked;
        Activated = activated;
        LastLogin = lastLogin;
    }

    public static UserInfo From(PortalUser user, bool hideContact = false) =>
        new(user.Id, hideContact ? "" : user.Email, user.Name, user.Title, user.Role, user.Company,
            user.Locked, user.PasswordHash is not null, hideContact ? null : user.LastLogin);
}
