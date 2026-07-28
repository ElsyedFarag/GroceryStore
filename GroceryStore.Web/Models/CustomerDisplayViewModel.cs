using GroceryStore.Application.DTOs;

namespace GroceryStore.Web.Models;

public class CustomerDisplayViewModel
{
    public string CashierId { get; set; } = string.Empty;
    public StoreSettingsDto Store { get; set; } = null!;
}
