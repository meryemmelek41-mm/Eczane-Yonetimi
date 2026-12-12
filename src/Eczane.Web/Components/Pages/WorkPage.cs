using Eczane.Core;
using Microsoft.AspNetCore.Components;

namespace Eczane.Web.Components.Pages;

public abstract class WorkPage : ComponentBase
{
    protected string? Message { get; private set; }
    protected bool HasError { get; private set; }

    protected void Run(Action action, string success)
    {
        try
        {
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
