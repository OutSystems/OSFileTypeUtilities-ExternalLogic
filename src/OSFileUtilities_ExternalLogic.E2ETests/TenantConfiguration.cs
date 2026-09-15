using Microsoft.Extensions.Configuration;

namespace OutSystems.OSFileUtilities_ExternalLogic.E2ETests;

/// <summary>
/// Reads the coordinates of the ODC tenant that hosts the published test app.
/// </summary>
/// <remarks>
/// Copy <c>appsettings.template.json</c> to <c>appsettings.json</c> and fill it in, or set
/// <c>Tenant__BaseUrl</c> and <c>Tenant__ApiKey</c> as environment variables. <c>appsettings.json</c>
/// is gitignored: never commit real credentials.
/// </remarks>
public sealed class TenantConfiguration {

    private TenantConfiguration(string baseUrl, string apiKey) {
        BaseUrl = baseUrl;
        ApiKey = apiKey;
    }

    public string BaseUrl { get; }

    public string ApiKey { get; }

    /// <summary>Returns the configuration, or null when the tenant has not been configured.</summary>
    public static TenantConfiguration? TryLoad() {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var baseUrl = configuration["Tenant:BaseUrl"];
        var apiKey = configuration["Tenant:ApiKey"];

        return string.IsNullOrWhiteSpace(baseUrl) || baseUrl.Contains("<your-tenant>", StringComparison.Ordinal)
            ? null
            : new TenantConfiguration(baseUrl.TrimEnd('/'), apiKey ?? string.Empty);
    }
}
