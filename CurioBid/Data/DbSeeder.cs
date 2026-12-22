using CurioBid.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CurioBid.Data
{
    public static class DbSeeder
    {
        public static readonly string[] Roles = { "User", "Reviewer", "Admin" };
        private static readonly string[] LegacyRoles = { "Buyer", "Seller" };

        public static async Task SeedAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var db = services.GetRequiredService<ApplicationDbContext>();
            var config = services.GetRequiredService<IConfiguration>();

            // 1. Roles
            foreach (var role in Roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Convert old Buyer/Seller accounts to User, then remove the old roles
            foreach (var legacy in LegacyRoles)
            {
                if (!await roleManager.RoleExistsAsync(legacy)) continue;

                var users = await userManager.GetUsersInRoleAsync(legacy);
                foreach (var u in users)
                {
                    if (!await userManager.IsInRoleAsync(u, "User"))
                    {
                        await userManager.AddToRoleAsync(u, "User");
                    }
                    await userManager.RemoveFromRoleAsync(u, legacy);
                }

                var oldRole = await roleManager.FindByNameAsync(legacy);
                if (oldRole != null) await roleManager.DeleteAsync(oldRole);
            }

            // 3. Staff accounts
            await CreateUserAsync(userManager, config, "SeedUsers:Admin", "Admin");
            await CreateUserAsync(userManager, config, "SeedUsers:Reviewer", "Reviewer");

            // 4. Starter categories (only when the table is empty)
            if (!await db.Categories.AnyAsync())
            {
                var names = new[] { "Ancient Coins", "Decorative Artifacts", "Relics & Jewelry" };
                db.Categories.AddRange(names.Select(n => new Category { Name = n }));
                await db.SaveChangesAsync();

                var reviewerEmail = config["SeedUsers:Reviewer:Email"];
                if (!string.IsNullOrWhiteSpace(reviewerEmail))
                {
                    var reviewer = await userManager.FindByEmailAsync(reviewerEmail);
                    if (reviewer != null)
                    {
                        foreach (var c in await db.Categories.ToListAsync())
                        {
                            db.ReviewerCategories.Add(new ReviewerCategory
                            {
                                CategoryId = c.Id,
                                ReviewerId = reviewer.Id
                            });
                        }
                        await db.SaveChangesAsync();
                    }
                }
            }
            // 5. Ensure wallets exist for test accounts and give them a starting fake balance
            var testEmails = new[]
            {
                "test1@gmail.com", "test2@gmail.com", "test3@gmail.com",
                "reviewer@gmail.com", "reviewer2@gmail.com"
};

            foreach (var email in testEmails)
            {
                var user = await userManager.FindByEmailAsync(email);
                if (user == null) continue;

                var hasWallet = await db.Wallets.AnyAsync(w => w.UserId == user.Id);
                if (hasWallet) continue;

                var wallet = new Wallet
                {
                    UserId = user.Id,
                    Balance = 1000m,
                    ActiveHolds = 0m
                };
                db.Wallets.Add(wallet);
                db.WalletTransactions.Add(new WalletTransaction
                {
                    Wallet = wallet,
                    Type = WalletTransactionType.Recharge,
                    Amount = 1000m,
                    BalanceAfter = 1000m,
                    HoldsAfter = 0m,
                    Note = "Seeded test balance"
                });
            }

            await db.SaveChangesAsync();
        }

        private static async Task CreateUserAsync(
            UserManager<ApplicationUser> userManager,
            IConfiguration config,
            string section,
            string role)
        {
            var email = config[$"{section}:Email"];
            var password = config[$"{section}:Password"];
            var fullName = config[$"{section}:FullName"] ?? role;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
            if (await userManager.FindByEmailAsync(email) != null) return;

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, role);
            }
        }
    }
}