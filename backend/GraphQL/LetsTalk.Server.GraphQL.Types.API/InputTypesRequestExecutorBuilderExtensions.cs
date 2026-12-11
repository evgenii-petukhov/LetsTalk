using HotChocolate.Execution.Configuration;
using LetsTalk.Server.API.Models.Chat;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.API.Models.Profile;
using LetsTalk.Server.API.Models.VideoCall;
using LetsTalk.Server.Telemetry.Models;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.GraphQL.Types.API;

/// <summary>
/// The inputs of the mutations are the REST request models, under the names of the contract.
/// The error types keep their REST spelling (the web app sends one value in both modes).
/// </summary>
internal static class InputTypesRequestExecutorBuilderExtensions
{
    public static IRequestExecutorBuilder AddInputTypes(this IRequestExecutorBuilder builder) =>
        builder
            .AddInputObjectType<CreateIndividualChatRequest>(x => x.Name("CreateIndividualChatInput"))
            .AddInputObjectType<CreateMessageRequest>(x => x.Name("SendMessageInput"))
            .AddInputObjectType<UpdateProfileRequest>(x => x.Name("UpdateProfileInput"))
            .AddInputObjectType<StartOutgoingCallRequest>(x => x.Name("StartOutgoingCallInput"))
            .AddInputObjectType<HandleIncomingCallRequest>(x => x.Name("HandleIncomingCallInput"))
            .AddInputObjectType<LogConnectionEstablishedRequest>(x => x.Name("LogConnectionEstablishedInput"))
            .AddInputObjectType<LogRtcErrorRequest>(x => x.Name("LogRtcErrorInput"))
            .AddInputObjectType<ImageRequestModel>(x => x.Name("ImageInput"))
            .AddInputObjectType<ConnectionDiagnostics>(x => x.Name("ConnectionDiagnosticsInput"))
            .AddEnumType<RtcErrorType>(x =>
            {
                foreach (var value in Enum.GetValues<RtcErrorType>())
                {
                    x.Value(value).Name(value.ToString());
                }
            });
}
