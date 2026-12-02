using Client.Web.Models.Identity;
using Client.Web.Models.ViewModels;
using Client.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Client.Web.Controllers;

[Authorize(Roles = ClientRoles.Customer)]
public class PaymentController(IPaymentService payments) : Controller
{
    public const string SessionIdPlaceholder = "{CHECKOUT_SESSION_ID}";
    public const string StripeSignatureHeader = "Stripe-Signature";

    [HttpGet("Payment/Checkout/{orderId:guid}")]
    [HttpPost("Payment/Checkout/{orderId:guid}")]
    [AutoValidateAntiforgeryToken]
    public async Task<IActionResult> Checkout(Guid orderId, CancellationToken ct)
    {
        string successUrl = Url.Action(nameof(Success), "Payment", null, Request.Scheme)! + "?session_id=" + SessionIdPlaceholder;
        string cancelUrl = Url.Action(nameof(Cancel), "Payment", new { orderId }, Request.Scheme)!;

        ServiceResult<string> result = await payments.StartCheckoutAsync(orderId, User.GetCustomerId(), successUrl, cancelUrl, ct);
        if (result.Succeeded)
        {
            return Redirect(result.Value!);
        }

        if (result.Error == OrderErrors.OrderNotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.Error] = result.Error!.Message;
        return RedirectToAction(nameof(OrdersController.Details), "Orders", new { id = orderId });
    }

    [HttpGet]
    public async Task<IActionResult> Success([FromQuery(Name = "session_id")] string? sessionId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return NotFound();
        }

        PaymentConfirmation confirmation = await payments.ConfirmCheckoutAsync(sessionId, User.GetCustomerId(), ct);
        if (confirmation.Succeeded)
        {
            return View(confirmation.Paid);
        }

        if (confirmation.OrderId is not { } orderId)
        {
            if (confirmation.Error == OrderErrors.OrderNotFound)
            {
                return NotFound();
            }

            TempData[TempDataKeys.Error] = confirmation.Error!.Message;
            return RedirectToAction(nameof(OrdersController.Index), "Orders");
        }

        if (confirmation.Error != PaymentErrors.NotPaid)
        {
            TempData[TempDataKeys.Error] = confirmation.Error!.Message;
        }

        return RedirectToAction(nameof(Cancel), new { orderId });
    }

    [HttpGet]
    public async Task<IActionResult> Cancel(Guid orderId, CancellationToken ct)
    {
        PaymentFailedViewModel? model = await payments.GetFailedAsync(orderId, User.GetCustomerId(), ct);
        if (model is null)
        {
            return NotFound();
        }

        return View("Failed", model);
    }

    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        using StreamReader reader = new(Request.Body);
        string json = await reader.ReadToEndAsync(ct);

        ServiceResult result = await payments.HandleWebhookAsync(json, Request.Headers[StripeSignatureHeader].ToString(), ct);
        return result.Succeeded ? Ok() : BadRequest();
    }
}
