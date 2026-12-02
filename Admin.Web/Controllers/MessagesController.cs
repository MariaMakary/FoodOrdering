using Admin.Web.Models.Enums;
using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

[Authorize(Policy = AdminPolicies.AdminOnly)]
public class MessagesController(IMessageLogService messages) : Controller
{
    public const string RequeuedMessage = "The message was sent back to its queue and will be processed again.";

    [HttpGet]
    public async Task<IActionResult> Index(
        string? type,
        MessageDirection? direction,
        MessageLogStatus? status,
        CancellationToken ct,
        int page = 1) =>
        View(await messages.GetLogAsync(type, direction, status, page, ct));

    [HttpGet]
    public async Task<IActionResult> DeadLetters(CancellationToken ct, int page = 1) =>
        View(await messages.GetDeadLettersAsync(page, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Requeue(Guid id, CancellationToken ct)
    {
        ServiceResult result = await messages.RequeueAsync(id, ct);
        if (result.Error == MessageErrors.NotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData[TempDataKeys.Success] = RequeuedMessage;
        }
        else
        {
            TempData[TempDataKeys.Error] = result.Error?.Message;
        }

        return RedirectToAction(nameof(DeadLetters));
    }
}
