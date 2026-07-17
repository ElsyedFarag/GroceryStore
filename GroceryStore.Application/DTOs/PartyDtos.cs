namespace GroceryStore.Application.DTOs;

public record SupplierDto(int Id, string Name, string? Phone, string? Address, string? Email, decimal CurrentBalance);

public class CreateSupplierDto
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Email { get; set; }
}

public class UpdateSupplierDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Email { get; set; }
}

public record CustomerDto(int Id, string Name, string? Phone, string? Address, decimal CurrentBalance);

public class CreateCustomerDto
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
}

public class UpdateCustomerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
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
