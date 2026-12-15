using AutoMapper;
using LetsTalk.Server.Persistence.AgnosticServices.Models;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.MappingProfiles;

public class AccountProfile : Profile
{
    public AccountProfile()
    {
        CreateMap<Domain.Image, ImageServiceModel>();
        CreateMap<Domain.Account, ProfileServiceModel>()
            .ForMember(x => x.Id, x => x.ConvertUsing<AccountIdConverter, int>(source => source.Id));
        CreateMap<Domain.Account, AccountServiceModel>()
            .ForMember(x => x.Id, x => x.ConvertUsing<AccountIdConverter, int>(source => source.Id));
    }
}
