using Microsoft.AspNetCore.Identity;

namespace Scrumbly.Modules.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public bool MustChangePassword { get; set; }
}

