using Microsoft.AspNetCore.Identity;

namespace ProgramX.Model;

public sealed class Account : IdentityUser<Guid>
{
    public string Status { get; set; } = "Active";
}
