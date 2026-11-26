using Microsoft.Data.SqlClient;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Fail-fast checks for settings that are acceptable on a developer machine but unsafe in
/// Production. The application refuses to start in Production until every problem is fixed,
/// so an insecure deployment cannot happen by accident.
/// </summary>
public static class ProductionReadiness
{
    public static IReadOnlyList<string> Check(IConfiguration configuration)
    {
        var problems = new List<string>();

        var hosts = configuration["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(hosts) || hosts.Split(';').Any(host => host.Trim() == "*"))
            problems.Add("Set AllowedHosts to the public host name(s), for example \"humanaid.example.org\", to block host-header attacks.");

        var resetOrigin = configuration["PasswordReset:FrontendOrigin"];
        if (string.IsNullOrWhiteSpace(resetOrigin))
            problems.Add("Set PasswordReset:FrontendOrigin to the public HTTPS address so reset links point to the real site.");

        if (string.IsNullOrWhiteSpace(configuration["DataProtection:KeysPath"]))
            problems.Add("Set DataProtection:KeysPath to a persistent, access-restricted folder so password-reset tokens survive restarts and work across instances.");

        if (!string.IsNullOrWhiteSpace(configuration["Operations:GrantAdminEmail"]))
            problems.Add("Remove Operations:GrantAdminEmail; administrator bootstrap is for local development only.");

        var connection = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connection))
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(connection);
                if (builder.Encrypt == SqlConnectionEncryptOption.Optional)
                    problems.Add("Use Encrypt=True (or Strict) in the SQL Server connection string.");
                if (builder.TrustServerCertificate && !configuration.GetValue<bool>("Production:AllowUntrustedSqlCertificate"))
                    problems.Add("Remove TrustServerCertificate=True and install a trusted SQL Server certificate (or set Production:AllowUntrustedSqlCertificate=true only for an isolated, private network).");
            }
            catch (ArgumentException)
            {
                problems.Add("ConnectionStrings:DefaultConnection is not a valid SQL Server connection string.");
            }
        }

        if (!string.IsNullOrEmpty(configuration["Push:PrivateKey"])
            && configuration["Push:Subject"] is { } subject && subject.Contains("example.", StringComparison.OrdinalIgnoreCase))
            problems.Add("Set Push:Subject to a real contact address or https URL that push services can use to reach the operator.");

        return problems;
    }
}
