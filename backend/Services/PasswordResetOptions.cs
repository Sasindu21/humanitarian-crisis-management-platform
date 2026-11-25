namespace HumanitarianCrisis.Api.Services;

public sealed class PasswordResetOptions
{
    public string FrontendOrigin { get; set; } = string.Empty;

    public static bool IsValidOrigin(string? value, bool development)
    {
        // An unconfigured mail workflow must not prevent other operations from starting.
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)) return false;

        return uri.Scheme == Uri.UriSchemeHttps
            || (development && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
    }
}
