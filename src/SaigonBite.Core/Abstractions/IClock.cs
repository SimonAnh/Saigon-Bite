namespace SaigonBite.Core.Abstractions;

/// <summary>Vietnam local time (UTC+7) source. Injected so tests can freeze time (BR4, BR17).</summary>
public interface IClock
{
    DateTime Now { get; }
}

public sealed class VietnamClock : IClock
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public DateTime Now => DateTime.SpecifyKind(DateTime.UtcNow + Offset, DateTimeKind.Unspecified);
}

public interface IPasswordHasherService
{
    string Hash(string password);
    bool Verify(string hash, string password);
}
