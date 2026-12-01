using DevTaskHubBackend.Exceptions;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace DevTaskHubBackend.Services;

public interface ICompanyVerificationSender
{
    bool ExposeTokenForLocalTesting { get; }
    void EnsureConfigured();
    Task SendAsync(string email, string companyCode, string token, CancellationToken cancellationToken);
}

public sealed class CompanyVerificationSender(IConfiguration configuration, IHostEnvironment environment,
    ILogger<CompanyVerificationSender> logger) : ICompanyVerificationSender
{
    private readonly IConfigurationSection _settings = configuration.GetSection("CompanyVerification:Smtp");

    public bool ExposeTokenForLocalTesting => UseDevelopmentConsole();

    public void EnsureConfigured()
    {
        if (UseDevelopmentConsole())
            return;
        if (string.IsNullOrWhiteSpace(_settings["Host"]) ||
            !MailboxAddress.TryParse(_settings["From"] ?? "", out _) ||
            _settings.GetValue("Port", 587) is < 1 or > 65535 ||
            (!string.IsNullOrWhiteSpace(_settings["Username"]) && string.IsNullOrWhiteSpace(_settings["Password"])))
            throw new AppException(StatusCodes.Status503ServiceUnavailable, "Company verification email is unavailable.");
    }

    public async Task SendAsync(string email, string companyCode, string token, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (UseDevelopmentConsole())
        {
            logger.LogWarning("Development verification for {CompanyCode} ({Email}): {Token}", companyCode, email, token);
            return;
        }
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(_settings["From"]!));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = "Verify your DevTask Hub company";
        message.Body = new TextPart("plain")
        {
            Text = $"Company code: {companyCode}\nVerification token: {token}\n\n" +
                "Enter this token in DevTask Hub within 24 hours. If you did not request it, ignore this email."
        };

        using var smtp = new SmtpClient { Timeout = 10000 };
        var port = _settings.GetValue("Port", 587);
        await smtp.ConnectAsync(_settings["Host"]!, port,
            port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancellationToken);
        var username = _settings["Username"];
        if (!string.IsNullOrWhiteSpace(username))
            await smtp.AuthenticateAsync(username, _settings["Password"]!, cancellationToken);
        await smtp.SendAsync(message, cancellationToken);
        await smtp.DisconnectAsync(true, cancellationToken);
    }

    private bool UseDevelopmentConsole() =>
        environment.IsDevelopment() && string.IsNullOrWhiteSpace(_settings["Host"]);
}
