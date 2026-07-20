using GroceryStore.Domain.Enums;

namespace GroceryStore.Application.DTOs;

public record ProductDiscountDto(
    int Id,
    int ProductId,
    string ProductName,
    DiscountType Type,
    decimal Value,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    bool IsCurrentlyRunning,
    string? Notes,
    decimal OriginalPrice,
    decimal DiscountedPrice);

public class CreateProductDiscountDto
{
    public int ProductId { get; set; }
    public DiscountType Type { get; set; }
    public decimal Value { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Notes { get; set; }
}

public class UpdateProductDiscountDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public DiscountType Type { get; set; }
    public decimal Value { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }
}
