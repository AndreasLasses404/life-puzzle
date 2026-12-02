using LifePuzzle.Application.Queries.GetHouseholdById;
using LifePuzzle.Application.Queries.GetHouseholds;
using LifePuzzle.Application.Queries.GetMemberById;
using LifePuzzle.Application.Queries.GetMembers;
using LifePuzzle.Application.Services.CreateHousehold;
using LifePuzzle.Application.Services.CreateMember;
using LifePuzzle.Application.Services.DeleteHousehold;
using LifePuzzle.Application.Services.DeleteMember;
using LifePuzzle.Application.Services.UpdateHousehold;
using LifePuzzle.Application.Services.UpdateMember;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IGetHouseholdsQuery, GetHouseholdsQuery>();
        services.AddScoped<IGetHouseholdByIdQuery, GetHouseholdByIdQuery>();
        services.AddScoped<ICreateHouseholdService, CreateHouseholdService>();
        services.AddScoped<IUpdateHouseholdService, UpdateHouseholdService>();
        services.AddScoped<IDeleteHouseholdService, DeleteHouseholdService>();

        services.AddScoped<IGetMembersQuery, GetMembersQuery>();
        services.AddScoped<IGetMemberByIdQuery, GetMemberByIdQuery>();
        services.AddScoped<ICreateMemberService, CreateMemberService>();
        services.AddScoped<IUpdateMemberService, UpdateMemberService>();
        services.AddScoped<IDeleteMemberService, DeleteMemberService>();

        return services;
    }
}
