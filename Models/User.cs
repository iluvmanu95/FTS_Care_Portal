namespace FTS_Care_Portal.Models;

public enum PortalRole { Admin, Leader, Member }

public record PortalUser(Guid Id, string Email, string Name, string Title, PortalRole Role, string? Company,
    string? PasswordHash = null, bool Locked = false, DateTimeOffset? LastLogin = null,
    int Failures = 0, DateTimeOffset? LockUntil = null, bool IsDemo = false);

public record UserInfo(Guid Id, string Email, string Name, string Title, PortalRole Role, string? Company,
    bool Locked, bool Activated, DateTimeOffset? LastLogin)
{
    public static UserInfo From(PortalUser user) => new(user.Id, user.Email, user.Name, user.Title,
        user.Role, user.Company, user.Locked, user.PasswordHash is not null, user.LastLogin);
}
