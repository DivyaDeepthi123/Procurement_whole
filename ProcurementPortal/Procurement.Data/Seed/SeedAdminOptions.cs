namespace Procurement.Data.Seed;

// Details of the SystemAdmin created on first run, read from the SeedAdmin__* values in .env.
// All values are required; DbSeeder stops with a clear error if one is missing.
public class SeedAdminOptions
{
    public string FirstName { get; set; } = string.Empty;   // SeedAdmin__FirstName
    public string LastName { get; set; } = string.Empty;    // SeedAdmin__LastName
    public string Email { get; set; } = string.Empty;       // SeedAdmin__Email
    public string Password { get; set; } = string.Empty;    // SeedAdmin__Password
}
