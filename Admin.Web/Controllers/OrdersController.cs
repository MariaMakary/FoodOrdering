using Admin.Web.Models.Identity;
using Admin.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Web.Controllers;

public class OrdersController(IOrderService orders) : Controller
{
    [HttpGet]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    public async Task<IActionResult> Board(CancellationToken ct) => View(await orders.GetActiveOrdersAsync(ct));

    [HttpPost]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(Guid id, int estimatedMinutes, string? returnUrl, CancellationToken ct)
    {
        ServiceResult result = await orders.AcceptAsync(id, estimatedMinutes, User.GetStaffUserId(), ct);
        return BackTo(returnUrl, result, $"Order accepted, ready in about {estimatedMinutes} minutes.");
    }

    [HttpPost]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(Guid id, string? reason, string? returnUrl, CancellationToken ct)
    {
        ServiceResult result = await orders.RejectAsync(id, reason, User.GetStaffUserId(), ct);
        return BackTo(returnUrl, result, "Order rejected. The customer was told why.");
    }

    [HttpPost]
    [Authorize(Policy = AdminPolicies.CanManageOrders)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(Guid id, string? returnUrl, CancellationToken ct)
    {
        ServiceResult result = await orders.MoveToNextStatusAsync(id, User.GetStaffUserId(), ct);
        return BackTo(returnUrl, result, "Order moved to the next step.");
    }

    private IActionResult BackTo(string? returnUrl, ServiceResult result, string successMessage)
    {
        if (result.Error == OrderErrors.OrderNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData[TempDataKeys.Success] = successMessage;
        }
        else
        {
            TempData[TempDataKeys.Error] = result.Error?.Message;
        }

        if (returnUrl is not null && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Board));
    }
}
