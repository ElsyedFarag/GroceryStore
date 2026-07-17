namespace GroceryStore.Application.DTOs;

public record CategoryDto(int Id, string Name, string? Description, int ProductCount);

public class CreateCategoryDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class UpdateCategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public record UnitDto(int Id, string Name, string? Symbol);

public class CreateUnitDto
{
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }
}

public class UpdateUnitDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }
}
