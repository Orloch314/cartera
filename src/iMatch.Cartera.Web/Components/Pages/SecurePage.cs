using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
namespace iMatch.Cartera.Web.Components.Pages;
public abstract class SecurePage : ComponentBase
{
    [Inject] protected AuthenticationStateProvider Authentication { get; set; } = default!;
    [Inject] protected ILogger<SecurePage> Logger { get; set; } = default!;
    protected ClaimsPrincipal Actor = new();
    protected string? Message;
    protected bool Failed;
    protected bool Busy;
    protected bool InteractiveReady;
    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender) { InteractiveReady = true; StateHasChanged(); }
    }
    protected override async Task OnInitializedAsync()
    { Actor = (await Authentication.GetAuthenticationStateAsync()).User; await Run(Load); }
    protected virtual Task Load() => Task.CompletedTask;
    protected async Task Run(Func<Task> action)
    {
        if (Busy) return;
        Busy = true; Message = null; Failed = false;
        try { await action(); }
        catch (ValidationException e) { Message = e.Message; Failed = true; }
        catch (UnauthorizedAccessException) { Message = "No tiene permiso o su sesión ya no está vigente."; Failed = true; }
        catch (Exception e) { Logger.LogError(e, "No se pudo completar la operación administrativa"); Message = "No se pudo completar la operación. Verifique la configuración o contacte al administrador."; Failed = true; }
        finally { Busy = false; }
    }
}
