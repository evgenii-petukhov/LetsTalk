using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public class LinkPreviewEntityFrameworkService(
    ILinkPreviewRepository linkPreviewRepository,
    IEntityIdCodec codec) : ILinkPreviewAgnosticService
{
    private readonly ILinkPreviewRepository _linkPreviewRepository = linkPreviewRepository;
    private readonly IEntityIdCodec _codec = codec;

    public async Task<string?> GetIdByUrlAsync(string url, CancellationToken cancellationToken = default)
    {
        var linkPreviewId = await _linkPreviewRepository.GetIdByUrlAsync(url, cancellationToken);

        return linkPreviewId == 0
            ? null
            : _codec.Encode(EntityKind.LinkPreview, linkPreviewId);
    }
}
