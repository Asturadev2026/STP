using Dapper;
using GenericBank.Api.Helpers;

namespace GenericBank.Api.Configuration;

public static class DevDataSeeder
{
    public static async Task SeedAsync(IDbConnectionFactory factory, ILogger logger)
    {
        using var conn = factory.CreateConnection();
        var userCount = await conn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM users");
        if (userCount > 0)
        {
            return;
        }

        logger.LogInformation("No users found — seeding default SUPER_ADMIN and CUSTOMER accounts.");

        await conn.ExecuteAsync(
            @"INSERT INTO users (username, email, password_hash, role, first_login, is_active)
              VALUES (@Username, @Email, @PasswordHash, @Role, false, true)",
            new
            {
                Username = "admin",
                Email = "admin@bankone.local",
                PasswordHash = PasswordHelper.Hash("Admin@12345"),
                Role = "SUPER_ADMIN"
            });

        await conn.ExecuteAsync(
            @"INSERT INTO users (username, email, password_hash, role, first_login, is_active, customer_segment, core_banking_customer_id)
              VALUES (@Username, @Email, @PasswordHash, @Role, false, true, @Segment, @CoreId)",
            new
            {
                Username = "customer",
                Email = "customer@bankone.local",
                PasswordHash = PasswordHelper.Hash("Customer@12345"),
                Role = "CUSTOMER",
                Segment = "RETAIL",
                CoreId = "MOCK-CUST-001"
            });

        logger.LogWarning(
            "Seeded dev accounts — admin/Admin@12345 (SUPER_ADMIN), customer/Customer@12345 (CUSTOMER). Change these before any shared/deployed use.");
    }
}
