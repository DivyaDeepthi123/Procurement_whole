namespace Procurement.Web.Api.Auth;

// "Jwt" section of appsettings. The key is only in appsettings.Development.json (a fake development key);
// in production set it outside the code, e.g. the environment variable Jwt__Key (or the .env file).
public class JwtOptions
{
    public const string SectionName = "Jwt";

    // HMAC-SHA256 signing key: at least 32 characters. Anyone with it can create valid tokens.
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;

    // Stops the app at startup with a clear message instead of failing on the first login.
    public void Validate()
    {
        var problems = new List<string>();
        if (Key.Length < 32)
            problems.Add("Jwt:Key must be at least 32 characters (set Jwt__Key as an environment variable or in .env)");
        if (string.IsNullOrWhiteSpace(Issuer))
            problems.Add("Jwt:Issuer is missing");
        if (string.IsNullOrWhiteSpace(Audience))
            problems.Add("Jwt:Audience is missing");
        if (ExpiryMinutes <= 0)
            problems.Add("Jwt:ExpiryMinutes must be greater than 0");

        if (problems.Count > 0)
            throw new InvalidOperationException("Invalid JWT settings: " + string.Join("; ", problems) + ".");
    }
}
