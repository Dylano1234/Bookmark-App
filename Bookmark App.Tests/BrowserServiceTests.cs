using Bookmark_App.Scraping;
using Microsoft.Playwright;
using Moq;
using System.Net;

namespace Bookmark_App.Tests
{
    public class BrowserServiceTests
    {
        [Fact]
        public async Task GetPageContentAsync_WhenInitialized_ReturnsPageContent()
        {
            const string url = "https://example.com";
            const string expectedContent = "<html><body>test page</body></html>";
            var page = new Mock<IPage>();
            page.SetupGet(p => p.Url).Returns("https://redirected.example.com/final-page");
            page.Setup(p => p.GotoAsync(url, It.IsAny<PageGotoOptions>()))
                .ReturnsAsync(Mock.Of<IResponse>());
            List<object?[]>? readinessConditions = null;
            page.Setup(p => p.WaitForFunctionAsync(
                    It.IsAny<string>(),
                    It.IsAny<object>(),
                    It.IsAny<PageWaitForFunctionOptions>()))
                .Callback<string, object, PageWaitForFunctionOptions>((_, argument, _) =>
                    readinessConditions = (List<object?[]>)argument)
                .ReturnsAsync(Mock.Of<IJSHandle>());
            page.Setup(p => p.ContentAsync()).ReturnsAsync(expectedContent);

            var config = new ScrapingConfig
            {
                Fields = new ScrapingConfigFields
                {
                    Title = new ScrapingFieldConfig { Selector = ".title" },
                    Genres = new ScrapingGenresConfig { Selector = ".genre", Mode = "multiple" }
                }
            };
            var browser = new Mock<IBrowserContext>();
            browser.Setup(b => b.NewPageAsync()).ReturnsAsync(page.Object);
            browser.Setup(b => b.CookiesAsync()).ReturnsAsync(Array.Empty<BrowserContextCookiesResult>());

            await using var service = new BrowserService(browser.Object);

            var result = await service.GetPageContentAsync(url, config);

            Assert.Equal(expectedContent, result);
            Assert.Equal("https://redirected.example.com/final-page", service.FinalUrl);
            page.Verify(p => p.GotoAsync(
                url,
                It.Is<PageGotoOptions>(options => options.Timeout == 10_000)), Times.Once);
            page.Verify(p => p.WaitForFunctionAsync(
                It.Is<string>(script => script.Contains("selectors.map") && script.Contains("}).every(Boolean)")),
                It.IsAny<object>(),
                It.Is<PageWaitForFunctionOptions>(options => options.Timeout == 10_000)), Times.Once);
            Assert.Equal(new object?[] { ".title", ".genre" },
                readinessConditions!.Select(condition => condition[0]));
            page.Verify(p => p.ContentAsync(), Times.Once);
        }

        [Fact]
        public async Task GetPageContentAsync_WhenReadinessTimesOut_ThrowsActionableTimeoutException()
        {
            var page = new Mock<IPage>();
            page.Setup(p => p.GotoAsync(It.IsAny<string>(), It.IsAny<PageGotoOptions>()))
                .ReturnsAsync(Mock.Of<IResponse>());
            page.Setup(p => p.WaitForFunctionAsync(
                    It.IsAny<string>(),
                    It.IsAny<object>(),
                    It.IsAny<PageWaitForFunctionOptions>()))
                .ThrowsAsync(new PlaywrightException("Timeout 10000ms exceeded."));
            page.Setup(p => p.ContentAsync()).ReturnsAsync("<html></html>");

            var browser = new Mock<IBrowserContext>();
            browser.Setup(context => context.NewPageAsync()).ReturnsAsync(page.Object);

            await using var service = new BrowserService(browser.Object);

            var exception = await Assert.ThrowsAsync<TimeoutException>(
                () => service.GetPageContentAsync("https://example.com", new ScrapingConfig()));

            Assert.Contains("configured scraping fields could not be found", exception.Message);
            Assert.Contains("website config selectors", exception.Message);
            page.Verify(p => p.ContentAsync(), Times.Once);
        }

        [Fact]
        public async Task GetPageContentAsync_WhenStandardReadinessTimeout_ThrowsActionableTimeoutException()
        {
            var page = new Mock<IPage>();
            page.Setup(p => p.GotoAsync(It.IsAny<string>(), It.IsAny<PageGotoOptions>()))
                .ReturnsAsync(Mock.Of<IResponse>());
            page.Setup(p => p.WaitForFunctionAsync(
                    It.IsAny<string>(),
                    It.IsAny<object>(),
                    It.IsAny<PageWaitForFunctionOptions>()))
                .ThrowsAsync(new TimeoutException("The operation timed out."));
            page.Setup(p => p.ContentAsync()).ReturnsAsync("<html></html>");

            var browser = new Mock<IBrowserContext>();
            browser.Setup(context => context.NewPageAsync()).ReturnsAsync(page.Object);

            await using var service = new BrowserService(browser.Object);

            var exception = await Assert.ThrowsAsync<TimeoutException>(
                () => service.GetPageContentAsync("https://example.com", new ScrapingConfig()));

            Assert.Contains("configured scraping fields could not be found", exception.Message);
            Assert.Contains("website config selectors", exception.Message);
            Assert.IsType<TimeoutException>(exception.InnerException);
        }

        [Fact]
        public async Task GetPageContentAsync_WhenHttpErrorResponse_ThrowsWithoutWaitingForReadiness()
        {
            const string url = "https://example.com/missing";
            var response = new Mock<IResponse>();
            response.SetupGet(result => result.Status).Returns(404);

            var page = new Mock<IPage>();
            page.Setup(p => p.GotoAsync(url, It.IsAny<PageGotoOptions>()))
                .ReturnsAsync(response.Object);
            var browser = new Mock<IBrowserContext>();
            browser.Setup(context => context.NewPageAsync()).ReturnsAsync(page.Object);

            await using var service = new BrowserService(browser.Object);

            var exception = await Assert.ThrowsAsync<HttpRequestException>(
                () => service.GetPageContentAsync(url, new ScrapingConfig()));

            Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
            page.Verify(p => p.WaitForFunctionAsync(
                It.IsAny<string>(), It.IsAny<object>(), It.IsAny<PageWaitForFunctionOptions>()), Times.Never);
            page.Verify(p => p.ContentAsync(), Times.Never);
        }

        [Fact]
        public async Task GetPageContentAsync_WhenReadinessTimesOutOnCloudflareChallenge_ThrowsActionableException()
        {
            var page = new Mock<IPage>();
            page.SetupGet(p => p.Url).Returns("https://example.com");
            page.Setup(p => p.GotoAsync(It.IsAny<string>(), It.IsAny<PageGotoOptions>()))
                .ReturnsAsync(Mock.Of<IResponse>());
            page.Setup(p => p.WaitForFunctionAsync(
                    It.IsAny<string>(),
                    It.IsAny<object>(),
                    It.IsAny<PageWaitForFunctionOptions>()))
                .ThrowsAsync(new PlaywrightException("Timeout 10000ms exceeded."));
            page.Setup(p => p.ContentAsync())
                .ReturnsAsync("<html><div class=\"challenge-error-text\">Cloudflare challenge</div></html>");

            var browser = new Mock<IBrowserContext>();
            browser.Setup(context => context.NewPageAsync()).ReturnsAsync(page.Object);

            await using var service = new BrowserService(browser.Object);

            var exception = await Assert.ThrowsAsync<CloudflareChallengeException>(
                () => service.GetPageContentAsync("https://example.com", new ScrapingConfig()));

            Assert.Contains("protected by Cloudflare", exception.Message);
            page.Verify(p => p.WaitForFunctionAsync(
                It.IsAny<string>(), It.IsAny<object>(), It.IsAny<PageWaitForFunctionOptions>()), Times.Once);
            page.Verify(p => p.ContentAsync(), Times.Once);
        }

        [Fact]
        public async Task DownloadImageAsync_WhenInitialized_ReturnsResponseBody()
        {
            const string imageUrl = "https://example.com/image.png";
            const string refererUrl = "https://example.com/page";
            var expectedBytes = new byte[] { 1, 2, 3, 4 };
            var response = new Mock<IAPIResponse>();
            response.SetupGet(r => r.Ok).Returns(true);
            response.Setup(r => r.BodyAsync()).ReturnsAsync(expectedBytes);

            var apiRequest = new Mock<IAPIRequestContext>();
            apiRequest.Setup(r => r.GetAsync(imageUrl, It.IsAny<APIRequestContextOptions>()))
                .ReturnsAsync(response.Object);

            var page = new Mock<IPage>();
            page.SetupGet(p => p.APIRequest).Returns(apiRequest.Object);

            var browser = new Mock<IBrowserContext>();
            browser.Setup(b => b.NewPageAsync()).ReturnsAsync(page.Object);

            await using var service = new BrowserService(browser.Object);

            var result = await service.DownloadImageAsync(imageUrl, refererUrl);

            Assert.Equal(expectedBytes, result);
            apiRequest.Verify(r => r.GetAsync(
                imageUrl,
                It.Is<APIRequestContextOptions>(options =>
                    options.Headers != null &&
                    options.Headers.Any(header =>
                        header.Key == "Referer" && header.Value == refererUrl))), Times.Once);
            response.Verify(r => r.BodyAsync(), Times.Once);
        }

        [Fact]
        public async Task GetPageContentAsync_WhenNotInitialized_ThrowsInvalidOperationException()
        {
            var service = new BrowserService();

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GetPageContentAsync("https://example.com", new ScrapingConfig()));

            Assert.Equal("BrowserService has not been initialized.", exception.Message);
        }

        [Fact]
        public async Task DownloadImageAsync_WhenNotInitialized_ThrowsInvalidOperationException()
        {
            var service = new BrowserService();

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.DownloadImageAsync("https://example.com/image.png", "https://example.com"));

            Assert.Equal("BrowserService has not been initialized.", exception.Message);
        }

        [Fact]
        public async Task DisposeAsync_WhenNotInitialized_CompletesSuccessfully()
        {
            var service = new BrowserService();

            await service.DisposeAsync();
        }

        [Fact]
        public async Task DisposeAsync_WhenCalledMoreThanOnce_CompletesSuccessfully()
        {
            var service = new BrowserService();

            await service.DisposeAsync();
            await service.DisposeAsync();
        }
    }
}
