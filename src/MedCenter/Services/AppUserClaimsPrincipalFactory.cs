using System.Security.Claims;
using MedCenter.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace MedCenter.Services;

/// <summary>Добавляет ФИО в claims, чтобы имя было доступно в layout без запроса в БД.</summary>
public class AppUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public AppUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("FullName", user.FullName));
        return identity;
    }
}
