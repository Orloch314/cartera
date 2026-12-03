using System.Text.Encodings.Web;
using iMatch.Cartera.Infrastructure;
using Microsoft.AspNetCore.Identity;
namespace iMatch.Cartera.Web.Services;
public sealed class ApplicationEmailSender(SmtpSettingsService smtp, IConfiguration config) : IEmailSender<ApplicationUser>
{
    private string Link(string value)
    {
        var original = new Uri(System.Net.WebUtility.HtmlDecode(value));
        var baseUri = new Uri(config["PublicBaseUrl"] ?? throw new InvalidOperationException("Configure la URL pública."));
        return HtmlEncoder.Default.Encode(new Uri(baseUri, original.PathAndQuery).AbsoluteUri);
    }
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        smtp.SendForAccountAsync(user.TenantId, email, "Confirme su cuenta de iMatch CARTERA", $"<p><a href=\"{Link(confirmationLink)}\">Confirmar dirección</a></p>");
    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        smtp.SendForAccountAsync(user.TenantId, email, "Recuperación de contraseña de iMatch CARTERA", $"<p><a href=\"{Link(resetLink)}\">Configurar una nueva contraseña</a></p>");
    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        smtp.SendForAccountAsync(user.TenantId, email, "Código de recuperación", $"<p>{HtmlEncoder.Default.Encode(resetCode)}</p>");
}
