using System.Net.Mail;

namespace FTS_Care_Portal.Services;

public sealed class EmailService(IConfiguration configuration, IHostEnvironment environment)
{
    public async Task Send(string to, string subject, string body)
    {
        if (!environment.IsDevelopment())
            throw new PortalException("Email chỉ dùng trong môi trường Development.");

        using var mail = new MailMessage("portal@fts.test", to, subject, body);
        using var smtp = new SmtpClient("127.0.0.1", configuration.GetValue("Portal:SmtpPort", 1025));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            await smtp.SendMailAsync(mail, timeout.Token);
        }
        catch (Exception error) when (error is SmtpException or OperationCanceledException)
        {
            throw new PortalException("Không gửi được email. Kiểm tra hộp thư SMTP cục bộ.");
        }
    }
}
