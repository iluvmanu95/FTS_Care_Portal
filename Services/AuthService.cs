using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using FTS_Care_Portal.Data;
using FTS_Care_Portal.Models;
using Microsoft.AspNetCore.Identity;

namespace FTS_Care_Portal.Services;

public sealed class PortalException(string message) : Exception(message);

public sealed class AuthService(PortalStore store, EmailService email, TimeProvider clock, IHostEnvironment environment)
{
    internal const string OtpCookie = "FTS.Otp";
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private record Otp(Guid UserId, string Code, DateTimeOffset SentAt, int Attempts);
    private record Session(Guid UserId, DateTimeOffset Last);
    private record Invitation(Guid UserId, DateTimeOffset Until);
    private readonly Dictionary<Guid, Otp> challenges = [];
    private readonly Dictionary<Guid, Session> sessions = [];
    private readonly Dictionary<Guid, Invitation> invitations = [];
    private readonly PasswordHasher<PortalUser> hasher = new();
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<Guid> Start(string address, string password, Guid? previous, HttpContext context)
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
                var updated = user.Copy();
                updated.Failures = failures >= 5 ? 0 : failures;
                updated.LockUntil = failures >= 5 ? now.AddMinutes(5) : null;
                store.Users[user.Id] = updated;
                store.Log(user, user.Email, "Sai mật khẩu", now);
                throw new PortalException("Thông tin đăng nhập không hợp lệ hoặc tài khoản đang bị khóa.");
            }

            if (user.Company is { } company && store.Customers.GetValueOrDefault(company) is { Suspended: true })
                throw new PortalException("Công ty của bạn đang bị tạm ngưng.");

            if (challenges.Values.Any(o => o.UserId == user.Id && o.SentAt.AddMinutes(1) > now))
                throw new PortalException("Vui lòng chờ 60 giây trước khi gửi mã mới.");

            if (previous is Guid old)
                challenges.Remove(old);
            var authenticated = user.Copy();
            authenticated.Failures = 0;
            authenticated.LockUntil = null;
            store.Users[user.Id] = authenticated;
            address = user.Email;
            otp = NewOtp(user.Id, now, 0);
            challenges.Add(challenge, otp);
        }
        try
        {
            await DeliverOtp(challenge, address, otp, context);
            return challenge;
        }
        catch
        {
            lock (store.Gate)
                challenges.Remove(challenge);
            throw;
        }
    }

    public async Task<bool> Resend(Guid key, HttpContext context)
    {
        Otp old;
        Otp next;
        string address;
        lock (store.Gate)
        {
            (old, var user) = Challenge(key);
            var now = Now;
            if (now < old.SentAt + ResendCooldown)
                throw new PortalException("Vui lòng chờ 60 giây trước khi gửi lại.");
            next = NewOtp(user.Id, now, old.Attempts);
            challenges[key] = next;
            address = user.Email;
        }
        try
        {
            return await DeliverOtp(key, address, next, context);
        }
        catch
        {
            lock (store.Gate)
                if (challenges.GetValueOrDefault(key) == next)
                    challenges[key] = old;
            throw;
        }
    }

    internal sealed record OtpPage(string MaskedEmail, int SecondsLeft, int ResendSecondsLeft, int AttemptsLeft,
        string? DemoCode, string? DemoEmail, string? DemoName);

    internal OtpPage? GetOtpPage(HttpContext context)
    {
        if (!Guid.TryParse(context.Request.Cookies[OtpCookie], out var key))
            return null;

        lock (store.Gate)
        {
            var now = Now;
            if (!challenges.TryGetValue(key, out var otp) || otp.SentAt.AddMinutes(10) <= now ||
                store.Users.GetValueOrDefault(otp.UserId) is not { Locked: false } user)
                return null;
            var secondsLeft = Math.Max(0, (int)Math.Ceiling((otp.SentAt.AddMinutes(5) - now).TotalSeconds));
            var resendSecondsLeft = Math.Max(0, (int)Math.Ceiling((otp.SentAt + ResendCooldown - now).TotalSeconds));
            var attemptsLeft = Math.Max(0, 5 - otp.Attempts);
            var showDemo = IsLocalDevelopment(context) && user.IsDemo && secondsLeft > 0 && attemptsLeft > 0;
            var masked = user.Email[0] + "***" + user.Email[user.Email.LastIndexOf('@')..];
            return new(masked, secondsLeft, resendSecondsLeft, attemptsLeft, showDemo ? otp.Code : null,
                showDemo ? user.Email : null, showDemo ? user.Name : null);
        }
    }

    private bool IsLocalDevelopment(HttpContext context)
    {
        var host = context.Request.Host.Host;
        var peer = context.Connection.RemoteIpAddress;
        return environment.IsDevelopment() && peer is not null &&
            IPAddress.IsLoopback(peer.IsIPv4MappedToIPv6 ? peer.MapToIPv4() : peer) &&
            (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
             IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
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
                store.Log(user, user.Email, "Sai OTP", now, $"Còn {4 - otp.Attempts} lần nhập");
                throw new PortalException(otp.Attempts == 4 ? "Đã hết lượt nhập OTP. Hãy đăng nhập lại." : "Mã OTP không đúng.");
            }

            challenges.Remove(key);
            var id = Guid.NewGuid();
            sessions.Add(id, new(user.Id, now));
            var signedIn = user.Copy();
            signedIn.LastLogin = now;
            store.Users[user.Id] = signedIn;
            store.Log(user, user.Email, "Đăng nhập thành công", now, "Xác thực OTP email");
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
            var activated = user.Copy();
            activated.PasswordHash = hasher.HashPassword(user, password);
            store.Users[user.Id] = activated;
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

    private async Task<bool> DeliverOtp(Guid key, string address, Otp otp, HttpContext context)
    {
        try
        {
            await email.Send(address, "Mã OTP FTS Care Portal", $"Mã xác thực: {otp.Code}. Có hiệu lực trong 5 phút.");
            return true;
        }
        catch (PortalException) when (IsLocalDevelopment(context))
        {
            lock (store.Gate)
            {
                if (challenges.GetValueOrDefault(key) == otp &&
                    store.Users.GetValueOrDefault(otp.UserId) is { IsDemo: true, Locked: false })
                    return false;
            }
            throw;
        }
    }
}
