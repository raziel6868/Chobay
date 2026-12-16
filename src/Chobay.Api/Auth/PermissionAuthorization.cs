using Chobay.Domain.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Chobay.Api.Auth;

/// <summary>
/// Attribute phân quyền bằng bitmask (BR-ADM-01), ví dụ: [HasPermission(AdminPermission.ManageUsers)].
/// </summary>
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "Perm:";

    public HasPermissionAttribute(AdminPermission permission)
    {
        Policy = $"{PolicyPrefix}{(int)permission}";
    }
}

public sealed record PermissionRequirement(AdminPermission Permission) : IAuthorizationRequirement;

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal)
            && int.TryParse(policyName[HasPermissionAttribute.PolicyPrefix.Length..], out var bits))
        {
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement((AdminPermission)bits))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return base.GetPolicyAsync(policyName);
    }
}

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && Permissions.HasAll(context.User.GetPermissions(), requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
