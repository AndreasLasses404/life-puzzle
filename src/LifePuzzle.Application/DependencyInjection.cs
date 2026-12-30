using LifePuzzle.Application.Common;
using LifePuzzle.Application.Queries.GetGroceryCategoryById;
using LifePuzzle.Application.Queries.GetGroceryItemById;
using LifePuzzle.Application.Queries.GetGroceryItems;
using LifePuzzle.Application.Queries.GetGroceryListById;
using LifePuzzle.Application.Queries.GetGroceryLists;
using LifePuzzle.Application.Queries.GetHouseholdAccess;
using LifePuzzle.Application.Queries.GetHouseholdMembership;
using LifePuzzle.Application.Queries.GetHouseholdById;
using LifePuzzle.Application.Queries.GetHouseholds;
using LifePuzzle.Application.Queries.GetInvitationById;
using LifePuzzle.Application.Queries.GetInvitations;
using LifePuzzle.Application.Queries.GetMemberById;
using LifePuzzle.Application.Queries.GetMembers;
using LifePuzzle.Application.Queries.GetMonthById;
using LifePuzzle.Application.Queries.GetMonthEntries;
using LifePuzzle.Application.Queries.GetMonthEntryById;
using LifePuzzle.Application.Queries.GetMonthSettlement;
using LifePuzzle.Application.Queries.GetMonths;
using LifePuzzle.Application.Queries.GetMyInvitations;
using LifePuzzle.Application.Queries.GetPantryItemById;
using LifePuzzle.Application.Queries.GetPantryItems;
using LifePuzzle.Application.Queries.GetScheduleEventById;
using LifePuzzle.Application.Queries.GetScheduleEvents;
using LifePuzzle.Application.Services.CreateScheduleEvent;
using LifePuzzle.Application.Services.DeleteScheduleEvent;
using LifePuzzle.Application.Services.UpdateScheduleEvent;
using LifePuzzle.Application.Services.AcceptInvitation;
using LifePuzzle.Application.Services.AdjustPantryItem;
using LifePuzzle.Application.Services.CreateGroceryCategory;
using LifePuzzle.Application.Services.CreateGroceryItem;
using LifePuzzle.Application.Services.DeleteGroceryCategory;
using LifePuzzle.Application.Services.ReorderGroceryCategories;
using LifePuzzle.Application.Services.CreateGroceryList;
using LifePuzzle.Application.Services.CreateHousehold;
using LifePuzzle.Application.Services.CreateInvitation;
using LifePuzzle.Application.Services.CreateMember;
using LifePuzzle.Application.Services.CreateMonth;
using LifePuzzle.Application.Services.CreateMonthEntry;
using LifePuzzle.Application.Services.CreatePantryItem;
using LifePuzzle.Application.Services.DeleteGroceryItem;
using LifePuzzle.Application.Services.DeleteGroceryList;
using LifePuzzle.Application.Services.DeleteHousehold;
using LifePuzzle.Application.Services.DeleteInvitation;
using LifePuzzle.Application.Services.DeleteMember;
using LifePuzzle.Application.Services.DeleteMonth;
using LifePuzzle.Application.Services.CreateNextMonth;
using LifePuzzle.Application.Services.DeleteMonthEntry;
using LifePuzzle.Application.Services.DeletePantryItem;
using LifePuzzle.Application.Services.ImportLowStockItems;
using LifePuzzle.Application.Services.MoveGroceryItem;
using LifePuzzle.Application.Services.PutAwayGroceryList;
using LifePuzzle.Application.Services.SetGroceryListShopper;
using LifePuzzle.Application.Services.SetGroceryListStatus;
using LifePuzzle.Application.Services.SetMonthStatus;
using LifePuzzle.Application.Services.UnlinkMember;
using LifePuzzle.Application.Services.UpdateGroceryCategory;
using LifePuzzle.Application.Services.UpdateGroceryItem;
using LifePuzzle.Application.Services.UpdateGroceryList;
using LifePuzzle.Application.Services.UpdateHousehold;
using LifePuzzle.Application.Services.UpdateMember;
using LifePuzzle.Application.Services.UpdateMonth;
using LifePuzzle.Application.Services.UpdateMonthEntry;
using LifePuzzle.Application.Services.UpdatePantryItem;
using LifePuzzle.Application.Settlements;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IGetHouseholdMembershipQuery, GetHouseholdMembershipQuery>();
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

        services.AddScoped<IGetInvitationsQuery, GetInvitationsQuery>();
        services.AddScoped<IGetInvitationByIdQuery, GetInvitationByIdQuery>();
        services.AddScoped<ICreateInvitationService, CreateInvitationService>();
        services.AddScoped<IDeleteInvitationService, DeleteInvitationService>();
        services.AddScoped<IGetMyInvitationsQuery, GetMyInvitationsQuery>();
        services.AddScoped<IAcceptInvitationService, AcceptInvitationService>();

        services.AddScoped<IMonthSettlementLoader, MonthSettlementLoader>();
        services.AddScoped<IGetMonthsQuery, GetMonthsQuery>();
        services.AddScoped<IGetMonthByIdQuery, GetMonthByIdQuery>();
        services.AddScoped<IGetMonthSettlementQuery, GetMonthSettlementQuery>();
        services.AddScoped<ICreateMonthService, CreateMonthService>();
        services.AddScoped<ICreateNextMonthService, CreateNextMonthService>();
        services.AddScoped<IUpdateMonthService, UpdateMonthService>();
        services.AddScoped<ISetMonthStatusService, SetMonthStatusService>();
        services.AddScoped<IDeleteMonthService, DeleteMonthService>();

        services.AddScoped<EntryWriteAccess>();
        services.AddScoped<ScheduleEventWriteAccess>();
        services.AddScoped<IGetMonthEntriesQuery, GetMonthEntriesQuery>();
        services.AddScoped<IGetMonthEntryByIdQuery, GetMonthEntryByIdQuery>();
        services.AddScoped<ICreateMonthEntryService, CreateMonthEntryService>();
        services.AddScoped<IUpdateMonthEntryService, UpdateMonthEntryService>();
        services.AddScoped<IDeleteMonthEntryService, DeleteMonthEntryService>();

        services.AddScoped<IGetGroceryListsQuery, GetGroceryListsQuery>();
        services.AddScoped<IGetGroceryListByIdQuery, GetGroceryListByIdQuery>();
        services.AddScoped<ICreateGroceryListService, CreateGroceryListService>();
        services.AddScoped<IUpdateGroceryListService, UpdateGroceryListService>();
        services.AddScoped<ISetGroceryListShopperService, SetGroceryListShopperService>();
        services.AddScoped<ISetGroceryListStatusService, SetGroceryListStatusService>();
        services.AddScoped<IDeleteGroceryListService, DeleteGroceryListService>();

        services.AddScoped<IGetGroceryItemsQuery, GetGroceryItemsQuery>();
        services.AddScoped<IGetGroceryItemByIdQuery, GetGroceryItemByIdQuery>();
        services.AddScoped<ICreateGroceryItemService, CreateGroceryItemService>();
        services.AddScoped<IUpdateGroceryItemService, UpdateGroceryItemService>();
        services.AddScoped<IMoveGroceryItemService, MoveGroceryItemService>();
        services.AddScoped<IDeleteGroceryItemService, DeleteGroceryItemService>();
        services.AddScoped<IGetGroceryCategoryByIdQuery, GetGroceryCategoryByIdQuery>();
        services.AddScoped<ICreateGroceryCategoryService, CreateGroceryCategoryService>();
        services.AddScoped<IUpdateGroceryCategoryService, UpdateGroceryCategoryService>();
        services.AddScoped<IDeleteGroceryCategoryService, DeleteGroceryCategoryService>();
        services.AddScoped<IReorderGroceryCategoriesService, ReorderGroceryCategoriesService>();
        services.AddScoped<IImportLowStockItemsService, ImportLowStockItemsService>();
        services.AddScoped<IPutAwayGroceryListService, PutAwayGroceryListService>();

        services.AddScoped<IGetPantryItemsQuery, GetPantryItemsQuery>();
        services.AddScoped<IGetPantryItemByIdQuery, GetPantryItemByIdQuery>();
        services.AddScoped<ICreatePantryItemService, CreatePantryItemService>();
        services.AddScoped<IUpdatePantryItemService, UpdatePantryItemService>();
        services.AddScoped<IAdjustPantryItemService, AdjustPantryItemService>();
        services.AddScoped<IDeletePantryItemService, DeletePantryItemService>();

        services.AddScoped<IGetScheduleEventsQuery, GetScheduleEventsQuery>();
        services.AddScoped<IGetScheduleEventByIdQuery, GetScheduleEventByIdQuery>();
        services.AddScoped<ICreateScheduleEventService, CreateScheduleEventService>();
        services.AddScoped<IUpdateScheduleEventService, UpdateScheduleEventService>();
        services.AddScoped<IDeleteScheduleEventService, DeleteScheduleEventService>();

        return services;
    }
}
