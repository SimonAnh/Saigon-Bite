using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Abstractions;
using SaigonBite.Web.Infrastructure;

namespace SaigonBite.Web.Controllers;

/// <summary>Base controller: turns business-rule exceptions into user messages. No business logic here.</summary>
public abstract class AppController : Controller
{
    protected int CurrentUserId => User.UserId();

    protected void Success(string message) => TempData["Success"] = message;
    protected void Error(string message) => TempData["Error"] = message;

    /// <summary>Runs a service call; on a rule violation shows "[RuleId] message" and returns false.</summary>
    protected bool Try(Action action, string? successMessage = null)
    {
        try
        {
            action();
            if (successMessage is not null) Success(successMessage);
            return true;
        }
        catch (BusinessRuleException ex) { Error($"[{ex.RuleId}] {ex.Message}"); }
        catch (NotFoundException ex) { Error(ex.Message); }
        catch (ForbiddenException ex) { Error(ex.Message); }
        return false;
    }

    protected static string Describe(Exception ex) => ex is BusinessRuleException b ? $"[{b.RuleId}] {b.Message}" : ex.Message;
}
