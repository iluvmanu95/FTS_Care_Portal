using System.Security.Claims;
using System.Security.Cryptography;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using Microsoft.AspNetCore.Identity;

namespace FTS_Care_Portal.Services;

public sealed class PortalException(string message) : Exception(message);

public sealed class AuthService(PortalStore store, EmailService email, TimeProvider clock)
{
    private record Otp(Guid UserId, string Code, DateTimeOffset SentAt, int Attempts);
    private record Session(Guid UserId, DateTimeOffset Last);
    private record Invitation(Guid UserId, DateTimeOffset Until);
    private readonly Dictionary<Guid, Otp> challenges = [];
    private readonly Dictionary<Guid, Session> sessions = [];
    private readonly Dictionary<Guid, Invitation> invitations = [];
    private readonly PasswordHasher<PortalUser> hasher = new();
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<Guid> Start(string address, string password, Guid? previous)
    {
        Guid challenge = Guid.NewGuid();
        Otp otp;
        lock (store.Gate)
        {
            var now = Now;
            Prune(now);
            var user = store.Users.Values.FirstOrDefault(u => u.Email == address.Trim().ToLowerInvariant());
            if (user is null || user.Locked || user.PasswordHash is null || user.LockUntil > now)
                throw new PortalException("Thông tin đăng nhập không hợp lệ hoặc tài khoản đang bị khóa.");

            if (password.Length > 128 || hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            {
                var failures = user.Failures + 1;
                store.Users[user.Id] = user with { Failures = failures >= 5 ? 0 : failures,
                    LockUntil = failures >= 5 ? now.AddMinutes(5) : null };
                store.Log(user, user.Email, "Sai mật khẩu", now);
                throw new PortalException("Thông tin đăng nhập không hợp lệ hoặc tài khoản đang bị khóa.");
            }

            if (challenges.Values.Any(o => o.UserId == user.Id && o.SentAt.AddMinutes(1) > now))
                throw new PortalException("Vui lòng chờ 60 giây trước khi gửi mã mới.");

            if (previous is Guid old)
                challenges.Remove(old);
            store.Users[user.Id] = user with { Failures = 0, LockUntil = null };
            address = user.Email;
            otp = NewOtp(user.Id, now, 0);
            challenges.Add(challenge, otp);
        }
        try
        {
            await SendOtp(address, otp);
            return challenge;
        }
        catch
        {
            lock (store.Gate)
                challenges.Remove(challenge);
            throw;
        }
    }

    public async Task Resend(Guid key)
    {
        Otp old;
        Otp next;
        string address;
        lock (store.Gate)
        {
            (old, var user) = Challenge(key);
            var now = Now;
            if (now < old.SentAt.AddMinutes(1))
                throw new PortalException("Vui lòng chờ 60 giây trước khi gửi lại.");
            next = NewOtp(user.Id, now, old.Attempts);
            challenges[key] = next;
            address = user.Email;
        }
        try
        {
            await SendOtp(address, next);
        }
        catch
        {
            lock (store.Gate)
                if (challenges.GetValueOrDefault(key) == next)
                    challenges[key] = old;
            throw;
        }
    }

    public ClaimsPrincipal Verify(Guid key, string code)
    {
        lock (store.Gate)
        {
            var (otp, user) = Challenge(key);
            var now = Now;
            if (now >= otp.SentAt.AddMinutes(5))
                throw new PortalException("Mã OTP đã hết hạn.");
            if (code != otp.Code)
            {
                challenges[key] = otp with { Attempts = otp.Attempts + 1 };
                store.Log(user, user.Email, "Sai OTP", now);
                throw new PortalException(otp.Attempts == 4 ? "Đã hết lượt nhập OTP. Hãy đăng nhập lại." : "Mã OTP không đúng.");
            }

            challenges.Remove(key);
            var id = Guid.NewGuid();
            sessions.Add(id, new(user.Id, now));
            store.Users[user.Id] = user with { LastLogin = now };
            store.Log(user, user.Email, "Đăng nhập thành công", now);
            return new(new ClaimsIdentity([
                new Claim("portal-session", id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            ], "Portal"));
        }
    }

    internal PortalUser? Current(ClaimsPrincipal principal, bool touch)
    {
        lock (store.Gate)
        {
            var now = Now;
            if (!Guid.TryParse(principal.FindFirstValue("portal-session"), out var key) ||
                !sessions.TryGetValue(key, out var entry))
                return null;
            var user = store.Users.GetValueOrDefault(entry.UserId);
            if (entry.Last.AddMinutes(30) <= now || user is null || user.Locked)
            {
                sessions.Remove(key);
                if (user is not null && !user.Locked)
                    store.Log(user, user.Email, "Hết phiên đăng nhập", now);
                return null;
            }
            if (touch)
                sessions[key] = entry with { Last = now };
            return user;
        }
    }

    public void SignOut(ClaimsPrincipal principal)
    {
        lock (store.Gate)
        {
            var user = Current(principal, false);
            if (Guid.TryParse(principal.FindFirstValue("portal-session"), out var key))
                sessions.Remove(key);
            if (user is not null)
                store.Log(user, user.Email, "Đăng xuất", Now);
        }
    }

    internal void Revoke(Guid userId)
    {
        lock (store.Gate)
        {
            foreach (var key in sessions.Where(p => p.Value.UserId == userId).Select(p => p.Key).ToArray())
                sessions.Remove(key);
            foreach (var key in challenges.Where(p => p.Value.UserId == userId).Select(p => p.Key).ToArray())
                challenges.Remove(key);
        }
    }

    internal async Task Invite(PortalUser user, string origin)
    {
        Guid token = Guid.NewGuid();
        lock (store.Gate)
        {
            Prune(Now);
            invitations.Add(token, new(user.Id, Now.AddHours(24)));
        }
        try
        {
            await email.Send(user.Email, "Kích hoạt FTS Care Portal",
                $"Đặt mật khẩu trong 24 giờ: {origin}/activate?token={token}");
        }
        catch
        {
            lock (store.Gate)
                invitations.Remove(token);
            throw;
        }
    }

    public void Activate(Guid token, string password)
    {
        if (password.Length is < 8 or > 128)
            throw new PortalException("Mật khẩu phải có 8–128 ký tự.");
        lock (store.Gate)
        {
            if (!invitations.TryGetValue(token, out var invite) || invite.Until <= Now ||
                !store.Users.TryGetValue(invite.UserId, out var user) || user.Locked || user.PasswordHash is not null)
                throw new PortalException("Link kích hoạt không hợp lệ hoặc đã hết hạn.");
            store.Users[user.Id] = user with { PasswordHash = hasher.HashPassword(user, password) };
            invitations.Remove(token);
        }
    }

    private (Otp, PortalUser) Challenge(Guid key)
    {
        if (!challenges.TryGetValue(key, out var otp) || otp.Attempts >= 5 || otp.SentAt.AddMinutes(10) <= Now ||
            !store.Users.TryGetValue(otp.UserId, out var user) || user.Locked)
            throw new PortalException("Lượt xác thực đã hết. Vui lòng đăng nhập lại.");
        return (otp, user);
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var key in challenges.Where(p => p.Value.SentAt.AddMinutes(10) <= now).Select(p => p.Key).ToArray())
            challenges.Remove(key);
        foreach (var key in sessions.Where(p => p.Value.Last.AddMinutes(30) <= now).Select(p => p.Key).ToArray())
            sessions.Remove(key);
        foreach (var key in invitations.Where(p => p.Value.Until <= now).Select(p => p.Key).ToArray())
            invitations.Remove(key);
    }

    private static Otp NewOtp(Guid userId, DateTimeOffset now, int attempts) =>
        new(userId, RandomNumberGenerator.GetInt32(1_000_000).ToString("D6"), now, attempts);

    private Task SendOtp(string address, Otp otp) =>
        email.Send(address, "Mã OTP FTS Care Portal", $"Mã xác thực: {otp.Code}. Có hiệu lực trong 5 phút.");
}
