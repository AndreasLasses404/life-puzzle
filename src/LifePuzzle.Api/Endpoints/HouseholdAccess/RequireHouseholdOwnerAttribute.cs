namespace LifePuzzle.Api.Endpoints.HouseholdAccess;

/// <summary>Endpoint metadata: only the household owner may call this endpoint.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireHouseholdOwnerAttribute : Attribute
{
}
