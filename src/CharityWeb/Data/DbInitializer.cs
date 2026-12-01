using CharityWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CharityWeb.Data;

public static class DbInitializer
{
    /// <summary>
    /// Nâng cấp mật khẩu placeholder từ seed.sql sang PBKDF2 PasswordHasher thật,
    /// hoặc tạo dữ liệu demo tối thiểu nếu DB trống.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CharityDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var users = await db.Users.ToListAsync();
        if (users.Count == 0)
        {
            var admin = new User
            {
                FullName = "Nguyễn Quản Trị",
                Email = "admin@thiennguyen.gov.vn",
                Role = Roles.Admin,
                AgencyName = "Ủy ban TW MTTQ Việt Nam"
            };
            admin.PasswordHash = hasher.HashPassword(admin, "123456");

            var accountant = new User
            {
                FullName = "Trần Kế Toán",
                Email = "ketoan@thiennguyen.gov.vn",
                Role = Roles.Accountant,
                AgencyName = "Ban Cứu trợ Trung ương"
            };
            accountant.PasswordHash = hasher.HashPassword(accountant, "123456");

            var staff = new User
            {
                FullName = "Lê Cán Bộ",
                Email = "canbo@nghean.gov.vn",
                Role = Roles.Staff,
                AgencyName = "UBND Tỉnh Nghệ An"
            };
            staff.PasswordHash = hasher.HashPassword(staff, "123456");

            var donor = new User
            {
                FullName = "Phạm Minh Anh",
                Email = "minhanh@gmail.com",
                Role = Roles.Donor
            };
            donor.PasswordHash = hasher.HashPassword(donor, "123456");

            db.Users.AddRange(admin, accountant, staff, donor);
            await db.SaveChangesAsync();
            return;
        }

        var updated = false;
        foreach (var user in users.Where(u => u.PasswordHash.StartsWith("HASH_DEMO_", StringComparison.Ordinal)))
        {
            user.PasswordHash = hasher.HashPassword(user, "123456");
            updated = true;
        }

        if (updated)
        {
            await db.SaveChangesAsync();
        }
    }
}
