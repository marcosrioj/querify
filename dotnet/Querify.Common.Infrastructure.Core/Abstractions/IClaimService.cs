namespace Querify.Common.Infrastructure.Core.Abstractions;

public interface IClaimService
{
    string? GetName();

    string? GetEmail();

    bool IsEmailVerified();

    string? GetExternalUserId();
}