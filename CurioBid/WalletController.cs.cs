using System.Security.Claims;
using CurioBid.Data;
using CurioBid.Models;
using CurioBid.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Controllers
{
    [Authorize(Roles = "User")]
    public class WalletController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IWalletService _wallets;
        private readonly ILogger<WalletController> _log;

        public WalletController(ApplicationDbContext db, IWalletService wallets, ILogger<WalletController> log)
        {
            _db = db;
            _wallets = wallets;
            _log = log;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var wallet = await _wallets.GetOrCreateAsync(me);

            if (wallet.Id == 0)
            {
                await _db.SaveChangesAsync();
            }

            var txs = await _db.WalletTransactions
                .AsNoTracking()
                .Where(t => t.WalletId == wallet.Id)
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(200)
                .Select(t => new WalletTxRowViewModel
                {
                    Type = t.Type,
                    Amount = t.Amount,
                    BalanceAfter = t.BalanceAfter,
                    HoldsAfter = t.HoldsAfter,
                    ListingId = t.ListingId,
                    Note = t.Note,
                    CreatedAt = t.CreatedAt
                })
                .ToListAsync();

            var vm = new WalletIndexViewModel
            {
                Balance = wallet.Balance,
                ActiveHolds = wallet.ActiveHolds,
                Transactions = txs
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Recharge(RechargeViewModel model)
        {
            if (model.Amount < WalletRules.MinRecharge || model.Amount > WalletRules.MaxRecharge)
            {
                TempData["WalletError"] =
                    $"Recharge must be between ${WalletRules.MinRecharge:N2} and ${WalletRules.MaxRecharge:N2}.";
                return RedirectToAction(nameof(Index));
            }

            if (decimal.Round(model.Amount, 2) != model.Amount)
            {
                TempData["WalletError"] = "Enter an amount with at most 2 decimal places.";
                return RedirectToAction(nameof(Index));
            }

            var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var wallet = await _wallets.GetOrCreateAsync(me);

            _wallets.Recharge(wallet, model.Amount, "Wallet recharge (fake money)");

            try
            {
                await _db.SaveChangesAsync();
                TempData["WalletSuccess"] = $"Added ${model.Amount:N2} to your wallet.";
            }
            catch (DbUpdateConcurrencyException)
            {
                _log.LogWarning("Wallet recharge concurrency conflict for user {UserId}", me);
                TempData["WalletError"] = "Your wallet changed at the same time. Please try again.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}