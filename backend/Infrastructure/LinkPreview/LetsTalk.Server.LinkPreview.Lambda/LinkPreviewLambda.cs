using Amazon.Lambda.Core;
using LetsTalk.Server.API.RestClient;
using LetsTalk.Server.LinkPreview.Utility.Abstractions.Models;
using LetsTalk.Server.Logging.Abstractions;
using LetsTalk.Server.LinkPreview.Utility.Services;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace LetsTalk.Server.LinkPreview.Lambda
{
    public static class LinkPreviewLambda
    {
        public static async Task GenerateAsync(LinkPreviewRequest request, ILambdaContext context)
        {
            // The request carries the token that the Lambda sends to the API, so it is masked (spec 006, plan D16)
            context.Logger.LogLine($"Request received: {RequestLog.Describe(request)}");

            // The report to the API and the download of the page both repeat a failed call and write it to the Lambda log (spec 006)
            var httpClientService = new FakeHttpClientService(retry => context.Logger.LogWarning(retry.Describe(nameof(LinkPreviewLambda))));
            var downloadService = new DownloadService(httpClientService);
            var logger = new AmazonLambdaLogger(context.Logger);

            var linkPreviewService = new LinkPreviewService(
                downloadService,
                new RegexService(),
                new FallbackLinkPreviewService(downloadService, logger),
                logger);

            var model = await linkPreviewService.GenerateLinkPreviewAsync(request);

            if (model == null || string.IsNullOrWhiteSpace(model.Title))
            {
                context.Logger.LogInformation($"Title is empty: {request.Url}");
                return;
            }

            var payload = new SetLinkPreviewRequest
            {
                MessageId = request.MessageId,
                ChatId = request.ChatId,
                Url = request.Url,
                Title = model.Title,
                ImageUrl = model.ImageUrl
            };
            using var client = httpClientService.GetHttpClient();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {request.Token}");
            var apiClient = new ApiClient(request.ApiUrl, client);
            await apiClient.SetLinkPreviewAsync(payload);

            context.Logger.LogInformation($"New LinkPreview added: {request.Url}");
        }
    }
}
