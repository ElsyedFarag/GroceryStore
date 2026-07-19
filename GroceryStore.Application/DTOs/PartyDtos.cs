using System.ComponentModel.DataAnnotations;

namespace GroceryStore.Application.DTOs;

public record SupplierDto(int Id, string Name, string? Phone, string? Address, string? Email, decimal CurrentBalance);


public class CreateSupplierDto
{
    [Display(Name = "اسم المورد")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "رقم الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "العنوان")]
    public string? Address { get; set; }

    [Display(Name = "البريد الإلكتروني")]
    public string? Email { get; set; }
}

public class UpdateSupplierDto
{
    [Display(Name = "رقم المورد")]
    public int Id { get; set; }

    [Display(Name = "اسم المورد")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "رقم الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "العنوان")]
    public string? Address { get; set; }

    [Display(Name = "البريد الإلكتروني")]
    public string? Email { get; set; }
}

public record CustomerDto(int Id, string Name, string? Phone, string? Address, decimal CurrentBalance);


public class CreateCustomerDto
{
    [Display(Name = "اسم العميل")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "رقم الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "العنوان")]
    public string? Address { get; set; }
}

public class UpdateCustomerDto
{
    [Display(Name = "رقم العميل")]
    public int Id { get; set; }

    [Display(Name = "اسم العميل")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "رقم الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "العنوان")]
    public string? Address { get; set; }
}
/// <summary>A single line in a Supplier/Customer running-balance statement.</summary>
public record StatementLineDto(DateTime Date, string TransactionType, string? Reference, decimal Debit, decimal Credit, decimal RunningBalance);

public class RecordSupplierPaymentDto
{
    public int SupplierId { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}

public class RecordCustomerPaymentDto
{
    public int CustomerId { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}
