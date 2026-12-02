using Client.Web.Controllers;
using Client.Web.Models.Identity;
using Client.Web.Models.ViewModels;
using Client.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace Client.Web.ViewComponents;

public class CartCountViewComponent(ICartService cart) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        int count = 0;
        if (UserClaimsPrincipal.IsInRole(ClientRoles.Customer))
        {
            CartViewModel items = await cart.GetCartAsync(UserClaimsPrincipal.GetCustomerId(), HttpContext.RequestAborted);
            count = items.Items.Sum(i => i.Quantity);
        }

        return View(count);
    }
}
