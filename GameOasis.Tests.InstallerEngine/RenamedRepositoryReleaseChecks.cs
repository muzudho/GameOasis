using System.Net;
using System.Text.Json;
using KifuwarabeGo2026.InstallerEngine;

internal static class RenamedRepositoryReleaseChecks
{
    public static async Task RunAsync()
    {
        using var http = new HttpClient(new RenamedRepositoryHandler());
        var releases = new GitHubReleaseClient(http);
        foreach (var product in new[] { InstallerProduct.Gui, InstallerProduct.Engine })
        {
            var package = await releases.GetLatestAsync(product, CancellationToken.None);
            var expectedUrl = $"https://github.com/muzudho/GameOasis/releases/download/v4.14.0/{product.AssetName("4.14.0")}";
            if (package.Version != "4.14.0" || package.Product != product ||
                package.DownloadUri.AbsoluteUri != expectedUrl || package.ChecksumUri?.AbsoluteUri != expectedUrl + ".sha256")
                throw new Exception("The renamed repository release did not resolve the expected compatible asset URLs.");
        }
    }

    private sealed class RenamedRepositoryHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != "https://api.github.com/repositories/1292452871/releases/latest")
                throw new Exception($"The installer must use the repository ID: {request.RequestUri}");

            var assets = new[] { InstallerProduct.Gui, InstallerProduct.Engine }
                .SelectMany(product => new[] { product.AssetName("4.14.0"), product.AssetName("4.14.0") + ".sha256" })
                .Select(name => new
                {
                    name,
                    browser_download_url = $"https://github.com/muzudho/GameOasis/releases/download/v4.14.0/{name}"
                });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { tag_name = "v4.14.0", assets }))
            });
        }
    }
}
