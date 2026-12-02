using LifePuzzle.Application.Queries.GetHouseholdAccess;
using LifePuzzle.Application.Queries.GetHouseholdById;
using LifePuzzle.Application.Queries.GetHouseholds;
using LifePuzzle.Application.Queries.GetMemberById;
using LifePuzzle.Application.Queries.GetMembers;
using LifePuzzle.Application.Queries.GetMonthById;
using LifePuzzle.Application.Queries.GetMonthEntries;
using LifePuzzle.Application.Queries.GetMonthEntryById;
using LifePuzzle.Application.Queries.GetMonths;
using LifePuzzle.Application.Queries.GetMonthSettlement;
using LifePuzzle.Application.Services.CreateHousehold;
using LifePuzzle.Application.Services.CreateMember;
using LifePuzzle.Application.Services.CreateMonth;
using LifePuzzle.Application.Services.CreateMonthEntry;
using LifePuzzle.Application.Services.DeleteHousehold;
using LifePuzzle.Application.Services.DeleteMember;
using LifePuzzle.Application.Services.DeleteMonth;
using LifePuzzle.Application.Services.DeleteMonthEntry;
using LifePuzzle.Application.Services.UpdateHousehold;
using LifePuzzle.Application.Services.UnlinkMember;
using LifePuzzle.Application.Services.UpdateMember;
using LifePuzzle.Application.Services.UpdateMonth;
using LifePuzzle.Application.Services.UpdateMonthEntry;
using LifePuzzle.Application.Settlements;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IGetHouseholdAccessQuery, GetHouseholdAccessQuery>();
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
        services.AddScoped<IUnlinkMemberService, UnlinkMemberService>();

        services.AddScoped<IMonthSettlementLoader, MonthSettlementLoader>();
        services.AddScoped<IGetMonthsQuery, GetMonthsQuery>();
        services.AddScoped<IGetMonthByIdQuery, GetMonthByIdQuery>();
        services.AddScoped<IGetMonthSettlementQuery, GetMonthSettlementQuery>();
        services.AddScoped<ICreateMonthService, CreateMonthService>();
        services.AddScoped<IUpdateMonthService, UpdateMonthService>();
        services.AddScoped<IDeleteMonthService, DeleteMonthService>();

        services.AddScoped<IGetMonthEntriesQuery, GetMonthEntriesQuery>();
        services.AddScoped<IGetMonthEntryByIdQuery, GetMonthEntryByIdQuery>();
        services.AddScoped<ICreateMonthEntryService, CreateMonthEntryService>();
        services.AddScoped<IUpdateMonthEntryService, UpdateMonthEntryService>();
        services.AddScoped<IDeleteMonthEntryService, DeleteMonthEntryService>();

        return services;
    }
}
