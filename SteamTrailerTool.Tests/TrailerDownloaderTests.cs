using System.Net;
using System.Text;
using SteamTrailerTool.Core.Models;
using SteamTrailerTool.Core.Services;

namespace SteamTrailerTool.Tests;

public class TrailerDownloaderTests
{
    [Fact]
    public async Task DownloadLegacyMp4_ignores_thumbnail_timeout()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"steam-trailer-test-{Guid.NewGuid():N}");
        try
        {
            using var http = new HttpClient(new StubHandler(req =>
            {
                if (req.RequestUri!.AbsolutePath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                {
                    throw new TaskCanceledException("Simulated HttpClient timeout");
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(Encoding.UTF8.GetBytes("video-bytes")),
                };
            }));

            var downloader = new TrailerDownloader(http);
            var trailer = new TrailerInfo(
                Id: 1,
                Name: "test",
                ThumbnailUrl: "https://example.test/thumb.jpg",
                DashH264Url: null,
                DashAv1Url: null,
                HlsH264Url: null,
                LegacyMp4Url: "https://example.test/video.mp4",
                Highlight: false);

            var result = await downloader.DownloadAsync(
                trailer,
                "Game - test",
                new DownloadOptions(tempDir, SaveThumbnail: true));

            Assert.Single(result.Files);
            Assert.True(File.Exists(result.Files[0]));
            Assert.False(File.Exists(Path.Combine(tempDir, "Game - test.jpg")));
            Assert.False(File.Exists(Path.Combine(tempDir, "Game - test.jpg.part")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
