using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class PlayerIdentity
{
    public Guid Id { get; set; }
    public string NIN { get; set; } = string.Empty;  // VARCHAR(11), never log unmasked
    public string FullName { get; set; } = string.Empty;
    public string? StateOfResidence { get; set; }
    public ResidencyStatus ResidencyStatus { get; set; } = ResidencyStatus.Resident;
    public string? DateOfBirth { get; set; }
    public string? PhoneNumber { get; set; }
    public string VerificationSource { get; set; } = "Youverify";
    public DateTime LastVerifiedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
