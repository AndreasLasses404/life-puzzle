using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Infrastructure.Persistence;
using LifePuzzle.Infrastructure.Persistence.Repositories;

namespace LifePuzzle.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure()));

        services.AddScoped<IHouseholdRepository, HouseholdRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IMonthRepository, MonthRepository>();
        services.AddScoped<IMonthEntryRepository, MonthEntryRepository>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IGroceryListRepository, GroceryListRepository>();
        services.AddScoped<IGroceryItemRepository, GroceryItemRepository>();
        services.AddScoped<IGroceryCategoryRepository, GroceryCategoryRepository>();
        services.AddScoped<IPantryItemRepository, PantryItemRepository>();
        services.AddScoped<IScheduleEventRepository, ScheduleEventRepository>();

        return services;
    }
}
