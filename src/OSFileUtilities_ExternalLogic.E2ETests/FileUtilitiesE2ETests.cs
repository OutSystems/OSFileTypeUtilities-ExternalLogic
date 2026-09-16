using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace OutSystems.OSFileUtilities_ExternalLogic.E2ETests;

/// <summary>
/// Smoke tests against a live ODC tenant.
/// </summary>
/// <remarks>
/// These are the only tests that exercise the real file storage: the S3 and SeaweedFS implementations
/// are not published on NuGet, and <c>FileStorage.GetInstance</c> resolves a loader that the External
/// Library Worker generates during an ODC build. Everything below therefore goes through a published
/// app that exposes the server actions over REST.
/// <para>
/// The app is not part of this repository yet — see the repository README for the deployment steps.
/// Until it exists, these tests skip.
/// </para>
/// </remarks>
public class FileUtilitiesE2ETests {

    private static readonly TenantConfiguration? Tenant = TenantConfiguration.TryLoad();

    [E2EFact]
    public async Task ComputeFileHash_TextUploadedToTheTenant_MatchesTheLocallyComputedHash() {
        // Arrange
        if (Tenant is null) {
            Assert.Skip("No ODC tenant configured. Copy appsettings.template.json to appsettings.json to enable this test.");
        }

        // ComputeFileHash returns Binary Data, so the wrapper action applies BinaryDataToHex before
        // putting the digest in the response.
        var content = "the quick brown fox";
        var expected = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(content)));
        using var client = CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/rest/FileUtilitiesTests/ComputeTextHash",
            new { Text = content, Algorithm = "SHA512" }, TestContext.Current.CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<HashResponse>(TestContext.Current.CancellationToken);
        Assert.Equal(expected, payload?.Hash);
    }

    [E2EFact]
    public async Task Compare_TheSameTextUploadedTwice_ReportsTheFilesAsEqual() {
        // Arrange
        if (Tenant is null) {
            Assert.Skip("No ODC tenant configured. Copy appsettings.template.json to appsettings.json to enable this test.");
        }

        using var client = CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/rest/FileUtilitiesTests/CompareTexts",
            new { First = "identical", Second = "identical" }, TestContext.Current.CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<CompareResponse>(TestContext.Current.CancellationToken);
        Assert.True(payload?.Equal);
    }

    private static HttpClient CreateClient() {
        var client = new HttpClient {
            BaseAddress = new Uri(Tenant!.BaseUrl),
            Timeout = TimeSpan.FromSeconds(95),
        };

        if (!string.IsNullOrWhiteSpace(Tenant.ApiKey)) {
            client.DefaultRequestHeaders.Add("X-Api-Key", Tenant.ApiKey);
        }

        return client;
    }

    private sealed record HashResponse(string Hash);

    private sealed record CompareResponse(bool Equal);
}
