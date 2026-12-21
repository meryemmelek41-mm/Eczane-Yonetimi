using Eczane.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Eczane.Web.Components.Pages;

public abstract class WorkPage : ComponentBase
{
    [Inject] private Database Database { get; set; } = default!;
    [CascadingParameter] private Task<AuthenticationState> Authentication { get; set; } = default!;
    private string? actor;

    protected override async Task OnParametersSetAsync() =>
        actor = (await Authentication).User.Identity?.Name;

    protected string? Message { get; private set; }
    protected bool HasError { get; private set; }

    protected void Run(Action action, string success)
    {
        try
        {
            if (actor is null)
                throw new RuleException("Bu işlem için oturum aç.");
            using var auditContext = Database.As(actor);
            action();
            HasError = false;
            Message = success;
        }
        catch (RuleException error)
        {
            HasError = true;
            Message = error.Message;
        }
    }
}
