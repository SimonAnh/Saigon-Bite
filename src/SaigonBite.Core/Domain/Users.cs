namespace SaigonBite.Core.Domain;

/// <summary>
/// One Users table for every actor (Role = discriminator). Local Customers and Foreign Tourists
/// keep their type-specific fields in one profile table each (spec 2.A, BR18).
/// </summary>
public class User
{
    public int Id { get; set; }
    public UserRole Role { get; set; }
    /// <summary>Login identifier: phone (local), email (tourist) or username (staff/admin).</summary>
    public string LoginName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Simulated OTP / email code confirmed (BR18).</summary>
    public bool IsVerified { get; set; } = true;
    public string? PendingVerificationCode { get; set; }
    /// <summary>Kitchen Staff belong to exactly one hub.</summary>
    public int? HubId { get; set; }
    public DateTime CreatedAt { get; set; }

    public LocalCustomerProfile? LocalProfile { get; set; }
    public TouristProfile? TouristProfile { get; set; }

    public bool IsCustomer => Role is UserRole.LocalCustomer or UserRole.ForeignTourist;

    public CustomerType? CustomerTypeOrNull => Role switch
    {
        UserRole.LocalCustomer => CustomerType.Local,
        UserRole.ForeignTourist => CustomerType.Tourist,
        _ => null
    };
}

public class LocalCustomerProfile
{
    public int UserId { get; set; }
    public string Phone { get; set; } = "";
}

public class TouristProfile
{
    public int UserId { get; set; }
    public string PassportNumber { get; set; } = "";
    public string Nationality { get; set; } = "";
    public string Email { get; set; } = "";
}
