using Xunit;

namespace HumanitarianCrisis.Api.Tests;

/// <summary>
/// The E2E capture-only mode must never be pointed at the real HUMANAID database or a remote server.
/// </summary>
public sealed class E2eTestSafetyTests
{
    [Theory]
    [InlineData("Server=localhost;Database=HUMANAID_E2E_20261130_01;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True")]
    [InlineData(@"Server=localhost\SQLEXPRESS;Database=HUMANAID_E2E_FINAL_20261130_02;Trusted_Connection=True")]
    [InlineData("Data Source=.;Initial Catalog=HUMANAID_E2E_20261130_03;Integrated Security=True")]
    public void Accepts_a_disposable_database_on_a_local_instance(string connection) =>
        E2eTestSafety.ValidateConnectionString(connection);

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Server=localhost;Database=HumanitarianCrisisDB;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=HumanitarianCrisisDB_Test;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=HUMANAID_E2E_20261127_01;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=master;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=HUMANAID_E2E_2026113_01;Trusted_Connection=True")]
    [InlineData("Server=db.example.org;Database=HUMANAID_E2E_20261130_01;User Id=sa;Password=x")]
    [InlineData(@"Server=10.0.0.5\SQLEXPRESS;Database=HUMANAID_E2E_20261130_01;Trusted_Connection=True")]
    [InlineData("not a connection string")]
    public void Refuses_real_remote_or_malformed_targets(string? connection) =>
        Assert.Throws<InvalidOperationException>(() => E2eTestSafety.ValidateConnectionString(connection));

    [Theory]
    [InlineData("http://127.0.0.1:5999/capture")]
    [InlineData("http://localhost:5999/capture")]
    public void Accepts_a_loopback_capture_endpoint(string uri) =>
        Assert.Equal("/capture", E2eTestSafety.ValidateCaptureEndpoint(uri).AbsolutePath);

    [Theory]
    [InlineData("https://127.0.0.1:5999/capture")]
    [InlineData("http://capture.example.org/capture")]
    [InlineData("http://127.0.0.1:5999/other")]
    [InlineData("http://127.0.0.1:5999/capture?x=1")]
    [InlineData("http://user:pw@127.0.0.1:5999/capture")]
    [InlineData(null)]
    public void Refuses_non_loopback_capture_endpoints(string? uri) =>
        Assert.Throws<InvalidOperationException>(() => E2eTestSafety.ValidateCaptureEndpoint(uri));
}
