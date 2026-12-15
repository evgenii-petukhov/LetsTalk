using AutoMapper;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.MappingProfiles;

// Without one of these, AutoMapper turns a stored number into text on its own and it leaves the server as it is

public sealed class AccountIdConverter(IEntityIdCodec codec) : IValueConverter<int, string?>
{
    public string? Convert(int sourceMember, ResolutionContext context) => codec.Encode(EntityKind.Account, sourceMember);
}

public sealed class ChatIdConverter(IEntityIdCodec codec) : IValueConverter<int, string?>
{
    public string? Convert(int sourceMember, ResolutionContext context) => codec.Encode(EntityKind.Chat, sourceMember);
}

public sealed class MessageIdConverter(IEntityIdCodec codec) : IValueConverter<int, string?>
{
    public string? Convert(int sourceMember, ResolutionContext context) => codec.Encode(EntityKind.Message, sourceMember);
}
