using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class PasswordRecoveryTests
{
    private const string ForgotMessage = "If an account matches that email, a password reset link will be sent.";
    private const string InvalidLinkMessage = "The reset link is invalid or expired. Request a new link.";

    [Fact]
    public async Task Forgot_password_has_the_same_response_for_known_and_unknown_accounts()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);

        using var unknown = await ForgotAsync(client, "unknown@example.invalid");
        using var known = await ForgotAsync(client);

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await known.Content.ReadAsStringAsync());
        Assert.Equal(ForgotMessage, await MessageAsync(known));
        var email = await app.Mail.NextAsync();
        Assert.Equal(RecoveryApplication.ExistingEmail, email.Recipient);
        Assert.Equal(1, app.Mail.AttemptCount);
        Assert.DoesNotContain("token", await known.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reset_changes_the_password_and_revokes_preexisting_bearer_tokens()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var originalLogin = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        Assert.Equal(HttpStatusCode.OK, originalLogin.StatusCode);
        var oldSession = await originalLogin.Content.ReadFromJsonAsync<JsonElement>();
        var oldToken = oldSession.GetProperty("accessToken").GetString()!;
        using (var before = await AuthorizedRequestAsync(client, oldToken))
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        // A forged Host must never influence the link emailed to the account.
        client.DefaultRequestHeaders.Host = "attacker.invalid";
        using var forgot = await ForgotAsync(client);
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        var mail = await app.Mail.NextAsync();
        var link = ParseLink(mail);
        Assert.Equal(RecoveryApplication.FrontendOrigin, link.Uri.GetLeftPart(UriPartial.Authority));
        Assert.Equal("/reset-password", link.Uri.AbsolutePath);
        Assert.Equal(string.Empty, link.Uri.Query);
        Assert.Equal(RecoveryApplication.ExistingEmail, link.Email);
        Assert.Matches("^[A-Za-z0-9_-]+$", link.Token);
        Assert.DoesNotContain("attacker.invalid", mail.Body);

        using var reset = await ResetAsync(client, link.Email, link.Token);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.DoesNotContain("accessToken", await reset.Content.ReadAsStringAsync());
        using var oldPassword = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        using var newPassword = await LoginAsync(client, RecoveryApplication.NewPassword);
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
        using (var oldBearer = await AuthorizedRequestAsync(client, oldToken))
            Assert.Equal(HttpStatusCode.Unauthorized, oldBearer.StatusCode);
        var newSession = await newPassword.Content.ReadFromJsonAsync<JsonElement>();
        using var newBearer = await AuthorizedRequestAsync(client, newSession.GetProperty("accessToken").GetString()!);
        Assert.Equal(HttpStatusCode.OK, newBearer.StatusCode);
    }

    [Fact]
    public async Task Wrong_account_tampered_and_replayed_tokens_are_rejected()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        const string otherEmail = "another@example.invalid";
        await app.RegisterAsync(client, otherEmail);
        using var forgot = await ForgotAsync(client);
        var link = ParseLink(await app.Mail.NextAsync());

        using var wrongAccount = await ResetAsync(client, otherEmail, link.Token);
        using var unknownAccount = await ResetAsync(client, "missing@example.invalid", link.Token);
        var tamperedToken = (link.Token[0] == 'A' ? "B" : "A") + link.Token[1..];
        using var tampered = await ResetAsync(client, link.Email, tamperedToken);
        foreach (var invalid in new[] { wrongAccount, unknownAccount, tampered })
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(InvalidLinkMessage, await MessageAsync(invalid));
        }

        using var valid = await ResetAsync(client, link.Email, link.Token);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        using var replay = await ResetAsync(client, link.Email, link.Token);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Equal(InvalidLinkMessage, await MessageAsync(replay));
        using var unaffected = await LoginAsync(client, RecoveryApplication.OriginalPassword, otherEmail);
        Assert.Equal(HttpStatusCode.OK, unaffected.StatusCode);
    }

    [Fact]
    public async Task Expired_identity_token_cannot_change_the_password()
    {
        // A negative validity interval makes expiry deterministic without sleeps.
        using var app = new RecoveryApplication(TimeSpan.FromSeconds(-1));
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var forgot = await ForgotAsync(client);
        var link = ParseLink(await app.Mail.NextAsync());
        using var reset = await ResetAsync(client, link.Email, link.Token);
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Equal(InvalidLinkMessage, await MessageAsync(reset));
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Concurrent_submissions_cannot_consume_the_same_reset_link_twice()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var forgot = await ForgotAsync(client);
        var link = ParseLink(await app.Mail.NextAsync());
        var responses = await Task.WhenAll(
            ResetAsync(client, link.Email, link.Token),
            ResetAsync(client, link.Email, link.Token, "AlternativeRecovery9!"));
        try
        {
            Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest },
                responses.Select(response => response.StatusCode).OrderBy(status => (int)status));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    [Theory]
    [InlineData("short")]
    [InlineData("alllowercase7!")]
    [InlineData("ALLUPPERCASE7!")]
    [InlineData("MissingNumber!")]
    [InlineData("MissingSymbol7")]
    public async Task Password_policy_rejects_weak_password_without_consuming_the_token(string weakPassword)
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var forgot = await ForgotAsync(client);
        var link = ParseLink(await app.Mail.NextAsync());
        using var weak = await ResetAsync(client, link.Email, link.Token, weakPassword);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        using var valid = await ResetAsync(client, link.Email, link.Token);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("!!!")]
    [InlineData("a")]
    [InlineData("abcd+efgh/ijkl=")]
    public async Task Malformed_tokens_are_rejected_without_server_errors(string token)
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var response = await ResetAsync(client, RecoveryApplication.ExistingEmail, token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var login = await LoginAsync(client, RecoveryApplication.OriginalPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Oversized_inputs_are_rejected()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        using var oversizedToken = await ResetAsync(client, RecoveryApplication.ExistingEmail, new string('A', 5000));
        using var oversizedPassword = await ResetAsync(client, RecoveryApplication.ExistingEmail, "abcd", new string('A', 129));
        using var invalidEmail = await ForgotAsync(client, "not-an-email");
        Assert.Equal(HttpStatusCode.BadRequest, oversizedToken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPassword.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
        Assert.Equal(0, app.Mail.AttemptCount);
    }

    [Fact]
    public async Task Repeated_email_requests_are_suppressed_without_changing_the_response()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var first = await ForgotAsync(client);
        await app.Mail.NextAsync();
        using var second = await ForgotAsync(client, RecoveryApplication.ExistingEmail.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(1, app.Mail.AttemptCount);
    }

    [Fact]
    public async Task Smtp_failure_stays_private_and_does_not_stop_the_worker()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        app.Mail.ThrowOnSend = true;
        await app.RegisterAsync(client);
        using var failedDelivery = await ForgotAsync(client);
        await app.Mail.NextAsync();
        Assert.Equal(HttpStatusCode.OK, failedDelivery.StatusCode);
        Assert.Equal(ForgotMessage, await MessageAsync(failedDelivery));

        app.Mail.ThrowOnSend = false;
        await app.RegisterAsync(client, "second@example.invalid");
        using var laterDelivery = await ForgotAsync(client, "second@example.invalid");
        var delivered = await app.Mail.NextAsync();
        Assert.Equal("second@example.invalid", delivered.Recipient);
        Assert.Equal(HttpStatusCode.OK, laterDelivery.StatusCode);
        Assert.Equal(await failedDelivery.Content.ReadAsStringAsync(), await laterDelivery.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Missing_frontend_origin_keeps_forgot_response_generic_without_sending_mail()
    {
        using var app = new RecoveryApplication(frontendOrigin: "");
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var response = await ForgotAsync(client);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ForgotMessage, await MessageAsync(response));
        Assert.False(await app.Mail.HasAttemptAsync(TimeSpan.FromMilliseconds(100)));
    }

    [Fact]
    public void An_unsafe_configured_frontend_origin_prevents_startup()
    {
        using var app = new RecoveryApplication(frontendOrigin: "https://attacker.invalid/path?redirect=elsewhere");
        Assert.Throws<OptionsValidationException>(() => app.Client());
    }

    [Fact]
    public async Task Forgot_password_limits_requests_by_connection_ip_and_ignores_spoofed_forwarding_headers()
    {
        using var app = new RecoveryApplication(syntheticClientIps: true);
        using var client = app.Client();
        client.DefaultRequestHeaders.Add("X-Test-Client-IP", "203.0.113.24");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            client.DefaultRequestHeaders.Remove("X-Forwarded-For");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", $"192.0.2.{attempt + 1}");
            using var accepted = await ForgotAsync(client, "unknown@example.invalid");
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.1");
        using var rejected = await ForgotAsync(client, "unknown@example.invalid");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.TryGetValues("Retry-After", out var retry));
        Assert.True(int.TryParse(Assert.Single(retry), out var seconds) && seconds > 0);
        Assert.Equal(0, app.Mail.AttemptCount);
    }

    [Fact]
    public async Task Reset_password_has_its_own_bounded_attempt_limit()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var accepted = await ResetAsync(client, "unknown@example.invalid", "abcd");
            Assert.Equal(HttpStatusCode.BadRequest, accepted.StatusCode);
        }
        using var rejected = await ResetAsync(client, "unknown@example.invalid", "abcd");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task A_shared_global_budget_bounds_recovery_traffic_across_many_connection_ips()
    {
        using var app = new RecoveryApplication(syntheticClientIps: true);
        using var client = app.Client();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            client.DefaultRequestHeaders.Remove("X-Test-Client-IP");
            client.DefaultRequestHeaders.Add("X-Test-Client-IP", $"192.0.2.{attempt + 1}");
            using var accepted = attempt % 2 == 0
                ? await ForgotAsync(client, "unknown@example.invalid")
                : await ResetAsync(client, "unknown@example.invalid", "abcd");
            Assert.Equal(attempt % 2 == 0 ? HttpStatusCode.OK : HttpStatusCode.BadRequest, accepted.StatusCode);
        }
        client.DefaultRequestHeaders.Remove("X-Test-Client-IP");
        client.DefaultRequestHeaders.Add("X-Test-Client-IP", "198.51.100.1");
        using var rejected = await ResetAsync(client, "unknown@example.invalid", "abcd");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));
    }

    private static Task<HttpResponseMessage> ForgotAsync(HttpClient client, string email = RecoveryApplication.ExistingEmail) =>
        client.PostAsJsonAsync("/api/auth/forgot-password", new { email });

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, string email, string token,
        string newPassword = RecoveryApplication.NewPassword) =>
        client.PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password, string email = RecoveryApplication.ExistingEmail) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<HttpResponseMessage> AuthorizedRequestAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/emergency-requests/mine");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<string?> MessageAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString();

    private static (Uri Uri, string Email, string Token) ParseLink(CapturedEmail email)
    {
        var match = Regex.Match(email.Body, @"https://humanaid\.test/reset-password#[^\s]+");
        Assert.True(match.Success, "The reset email must contain the configured fragment-only reset link.");
        var uri = new Uri(match.Value);
        var fragment = QueryHelpers.ParseQuery(uri.Fragment[1..]);
        return (uri, fragment["email"].ToString(), fragment["token"].ToString());
    }
}
