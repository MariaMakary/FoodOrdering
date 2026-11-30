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
}
