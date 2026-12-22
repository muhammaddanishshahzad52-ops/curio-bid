using System.Security.Claims;
using CurioBid.Services;
using Microsoft.AspNetCore.Mvc;

namespace CurioBid.ViewComponents
{
    public class WalletBalanceViewComponent : ViewComponent
    {
        private readonly IWalletService _wallets;

        public WalletBalanceViewComponent(IWalletService wallets)
        {
            _wallets = wallets;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            if (User.Identity?.IsAuthenticated != true || !User.IsInRole("User"))
                return Content(string.Empty);

            // ViewComponent.User is IPrincipal — cast to ClaimsPrincipal for FindFirstValue
            var principal = User as ClaimsPrincipal;
            var me = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(me)) return Content(string.Empty);

            var wallet = await _wallets.FindReadOnlyAsync(me);
            var available = wallet?.AvailableBalance ?? 0m;
            return View(available);
        }
    }
}