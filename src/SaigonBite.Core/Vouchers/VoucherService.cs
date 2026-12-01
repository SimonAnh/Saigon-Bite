using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Domain;

namespace SaigonBite.Core.Vouchers;

/// <summary>Admin voucher management needed by BR9 (create, view, deactivate — never deleted).</summary>
public sealed class VoucherService
{
    private readonly IVoucherRepository _vouchers;
    private readonly IUnitOfWork _uow;

    public VoucherService(IVoucherRepository vouchers, IUnitOfWork uow) { _vouchers = vouchers; _uow = uow; }

    public List<Voucher> List() => _vouchers.List().OrderByDescending(v => v.IsActive).ThenBy(v => v.Code).ToList();

    public Voucher Create(string code, VoucherType type, decimal value, decimal? maxDiscount, decimal minSubtotal, DateTime validFrom, DateTime validTo)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 20) throw new BusinessRuleException("BR9", "Code must be 3 to 20 characters.");
        if (_vouchers.GetByCode(code) is not null) throw new BusinessRuleException("BR9", $"Voucher {code} already exists.");
        if (value <= 0) throw new BusinessRuleException("BR9", "Value must be greater than 0.");
        if (type == VoucherType.Percent && value > 100) throw new BusinessRuleException("BR9", "A percent voucher cannot exceed 100%.");
        if (maxDiscount is <= 0) throw new BusinessRuleException("BR9", "Maximum discount must be greater than 0.");
        if (minSubtotal < 0) throw new BusinessRuleException("BR9", "Minimum subtotal cannot be negative.");
        if (validTo.Date < validFrom.Date) throw new BusinessRuleException("BR9", "Valid-to must be on or after valid-from.");
        var v = new Voucher
        {
            Code = code, Type = type, Value = value,
            MaxDiscount = type == VoucherType.Percent ? maxDiscount : null,
            MinSubtotal = minSubtotal, ValidFrom = validFrom.Date, ValidTo = validTo.Date, IsActive = true
        };
        _vouchers.Add(v);
        _uow.SaveChanges();
        return v;
    }

    public void SetActive(int id, bool active)
    {
        var v = _vouchers.GetById(id) ?? throw new NotFoundException($"Voucher {id} not found.");
        v.IsActive = active;
        _uow.SaveChanges();
    }
}

/// <summary>BR5: the Admin's heavy-rain flag.</summary>
public sealed class SettingsService
{
    private readonly ISettingsRepository _settings;
    private readonly IUnitOfWork _uow;
    public SettingsService(ISettingsRepository settings, IUnitOfWork uow) { _settings = settings; _uow = uow; }

    public bool HeavyRain => _settings.Get().HeavyRain;

    public void SetHeavyRain(bool on)
    {
        _settings.Get().HeavyRain = on;
        _uow.SaveChanges();
    }
}
