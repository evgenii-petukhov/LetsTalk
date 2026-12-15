using AutoMapper;
using LetsTalk.Server.Persistence.AgnosticServices.Models;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.MappingProfiles;

public class MessageProfile: Profile
{
    public MessageProfile()
    {
        CreateMap<Domain.Message, MessageServiceModel>()
            .ForMember(x => x.Id, x => x.ConvertUsing<MessageIdConverter, int>(source => source.Id))
            .ForMember(x => x.SenderId, x => x.ConvertUsing<AccountIdConverter, int>(source => source.SenderId))
            .ForMember(x => x.ChatId, x => x.ConvertUsing<ChatIdConverter, int>(source => source.ChatId));
    }
}
