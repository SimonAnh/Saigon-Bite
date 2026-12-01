using System.Net.Mail;
using System.Text.RegularExpressions;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Accounts;

public sealed record RegistrationResult(User User, string VerificationCode);

/// <summary>
/// BR18 registration (same schema, different validation) and login. Passwords are hashed (NFR4).
/// The OTP / email code is simulated: it is returned and shown on screen.
/// </summary>
public sealed class AccountService
{
    public const int MinPasswordLength = 8;
    private static readonly Regex VnPhone = new(@"^0[35789]\d{8}$", RegexOptions.Compiled);
    private static readonly Regex Passport = new(@"^[A-Za-z0-9]{6,9}$", RegexOptions.Compiled);

    private readonly IUserRepository _users;
    private readonly IPasswordHasherService _hasher;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public AccountService(IUserRepository users, IPasswordHasherService hasher, IUnitOfWork uow, IClock clock)
    {
        _users = users; _hasher = hasher; _uow = uow; _clock = clock;
    }

    /// <summary>Vietnamese mobile number: 10 digits starting 03, 05, 07, 08 or 09 (BR18).</summary>
    public static bool IsValidVietnamesePhone(string? phone) => phone is not null && VnPhone.IsMatch(phone);

    /// <summary>Passport number: 6 to 9 letters or digits (BR18).</summary>
    public static bool IsValidPassport(string? passport) => passport is not null && Passport.IsMatch(passport);

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Contains(' ')) return false;
        try { var a = new MailAddress(email); return a.Address == email && email.Contains('.', StringComparison.Ordinal) && email.LastIndexOf('.') > email.IndexOf('@'); }
        catch (FormatException) { return false; }
    }

    public RegistrationResult RegisterLocal(string phone, string displayName, string password)
    {
        phone = (phone ?? "").Trim();
        if (!IsValidVietnamesePhone(phone))
            throw new BusinessRuleException("BR18", "Phone must be 10 digits starting with 03, 05, 07, 08 or 09.");
        if (_users.PhoneExists(phone) || _users.LoginNameExists(phone))
            throw new BusinessRuleException("BR18", "This phone number is already registered.");
        ValidatePassword(password);

        var user = NewUser(UserRole.LocalCustomer, phone, displayName, password);
        user.LocalProfile = new LocalCustomerProfile { Phone = phone };
        return Save(user);
    }

    public RegistrationResult RegisterTourist(string passport, string nationality, string email, string displayName, string password)
    {
        passport = (passport ?? "").Trim().ToUpperInvariant();
        email = (email ?? "").Trim().ToLowerInvariant();
        if (!IsValidPassport(passport))
            throw new BusinessRuleException("BR18", "Passport number must be 6 to 9 letters or digits.");
        if (string.IsNullOrWhiteSpace(nationality))
            throw new BusinessRuleException("BR18", "Nationality is required.");
        if (!IsValidEmail(email))
            throw new BusinessRuleException("BR18", "Please enter a valid email address.");
        if (_users.PassportExists(passport)) throw new BusinessRuleException("BR18", "This passport number is already registered.");
        if (_users.EmailExists(email) || _users.LoginNameExists(email)) throw new BusinessRuleException("BR18", "This email is already registered.");
        ValidatePassword(password);

        var user = NewUser(UserRole.ForeignTourist, email, displayName, password);
        user.TouristProfile = new TouristProfile { PassportNumber = passport, Nationality = nationality.Trim(), Email = email };
        return Save(user);
    }

    /// <summary>Confirms the simulated OTP (local) or email code (tourist).</summary>
    public void Verify(int userId, string code)
    {
        var user = _users.GetById(userId) ?? throw new NotFoundException("Account not found.");
        if (user.IsVerified) return;
        if (!string.Equals(user.PendingVerificationCode, (code ?? "").Trim(), StringComparison.Ordinal))
            throw new BusinessRuleException("BR18", "The verification code is not correct.");
        user.IsVerified = true;
        user.PendingVerificationCode = null;
        _uow.SaveChanges();
    }

    /// <summary>Returns the user if the login and password match an active, verified account.</summary>
    public User? Login(string loginName, string password)
    {
        var user = _users.GetByLoginName((loginName ?? "").Trim().ToLowerInvariant())
                   ?? _users.GetByLoginName((loginName ?? "").Trim());
        if (user is null || !user.IsActive || !user.IsVerified) return null;
        return _hasher.Verify(user.PasswordHash, password ?? "") ? user : null;
    }

    public static void ValidatePassword(string? password)
    {
        if (password is null || password.Length < MinPasswordLength)
            throw new BusinessRuleException("BR18", $"Password must be at least {MinPasswordLength} characters.");
    }

    private User NewUser(UserRole role, string login, string displayName, string password) => new()
    {
        Role = role,
        LoginName = login,
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? login : displayName.Trim(),
        PasswordHash = _hasher.Hash(password),
        IsActive = true,
        IsVerified = false,
        PendingVerificationCode = Random.Shared.Next(100000, 999999).ToString(),
        CreatedAt = _clock.Now
    };

    private RegistrationResult Save(User user)
    {
        _users.Add(user);
        _uow.SaveChanges();
        return new RegistrationResult(user, user.PendingVerificationCode!);
    }
}
