using System.Net.Mail;
using Microsoft.Extensions.Hosting;

namespace Querify.Tenant.Worker.Business.Email.Options;

public sealed class SystemEmailOptions
{
    public const string SectionName = "SystemEmail";

    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool EnableSsl { get; set; }

    internal bool CanDeliver(IHostEnvironment environment)
    {
        if (Uri.CheckHostName(Host) == UriHostNameType.Unknown || Port is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(FromName) || FromName.IndexOfAny(['\r', '\n']) >= 0 ||
            !MailAddress.TryCreate(FromAddress, out var sender) || sender.Address != FromAddress)
            return false;

        var anonymous = string.IsNullOrEmpty(Username) && string.IsNullOrEmpty(Password);
        if (EnableSsl)
            return anonymous || !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password);

        return environment.IsDevelopment() && anonymous && Port == 1025 &&
               Host is "localhost" or "127.0.0.1" or "::1" or "smtp";
    }
}
