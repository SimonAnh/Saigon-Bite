namespace SaigonBite.Core.Abstractions;

/// <summary>
/// Base class for every business-rule violation. RuleId is the spec ID (e.g. "BR8", "FR30", "A-10")
/// so controllers can show it and tests can assert on it.
/// </summary>
public class BusinessRuleException : Exception
{
    public string RuleId { get; }
    public BusinessRuleException(string ruleId, string message) : base(message) => RuleId = ruleId;
}

/// <summary>Raised by the OrderStateMachine for any transition not listed in section C (BR15).</summary>
public class InvalidTransitionException : BusinessRuleException
{
    public InvalidTransitionException(string message) : base("BR15", message) { }
}

public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

/// <summary>Raised when a user tries to read or change data that is not theirs (NFR4).</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}
