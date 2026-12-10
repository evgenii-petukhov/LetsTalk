using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Abstractions;

public interface ICallOperations
{
    /// <summary>The ICE servers a call connects through.</summary>
    Task<CallSettingsDto> GetCallSettingsAsync(CancellationToken cancellationToken);

    /// <summary>Rings the other member of a chat with the offer of the signed-in account.</summary>
    Task<StartOutgoingCallDto> StartOutgoingCallAsync(
        string accountId,
        StartOutgoingCallRequest request,
        CancellationToken cancellationToken);

    /// <summary>Sends the answer of the signed-in account to the caller.</summary>
    Task HandleIncomingCallAsync(string accountId, HandleIncomingCallRequest request, CancellationToken cancellationToken);

    /// <summary>Records that the call is connected.</summary>
    Task LogConnectionEstablishedAsync(
        string accountId,
        LogConnectionEstablishedRequest request,
        CancellationToken cancellationToken);

    /// <summary>Records a failure of the call in the browser.</summary>
    Task LogRtcErrorAsync(string accountId, LogRtcErrorRequest request, CancellationToken cancellationToken);
}
