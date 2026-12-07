namespace Procurement.Data.Seed;

// Details of the SystemAdmin created on first run, read from the SeedAdmin__* values in .env.
public class SeedAdminOptions
{
    public string FirstName { get; set; } = "System";
    public string LastName { get; set; } = "Admin";
    public string Email { get; set; } = "admin@procurementportal.local";

    // Leave empty to generate a random temporary password, which is written to the log once.
    public string? Password { get; set; }
}
