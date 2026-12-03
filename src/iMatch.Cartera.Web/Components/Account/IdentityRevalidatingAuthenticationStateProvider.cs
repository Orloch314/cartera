using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using iMatch.Cartera.Infrastructure;
namespace iMatch.Cartera.Web.Components.Account;
// Revalidación de iMatch adaptada al tenant y a sesiones persistidas de CARTERA.
internal sealed class IdentityRevalidatingAuthenticationStateProvider(ILoggerFactory log, IServiceScopeFactory scopes)
    : RevalidatingServerAuthenticationStateProvider(log)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(15);
    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccessService>().ResolveAsync(state.User, ct) is not null;
    }
}
