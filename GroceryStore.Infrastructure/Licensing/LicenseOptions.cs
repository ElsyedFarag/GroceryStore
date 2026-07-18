namespace GroceryStore.Infrastructure.Licensing;

public sealed class LicenseOptions
{
    /// <summary>Base URL of your GroceryStore.LicenseServer instance, e.g. "https://license.yourdomain.com".</summary>
    public string ServerUrl { get; set; } = "";

    /// <summary>Contents of the server's keys/public.pem file. Same value for every customer
    /// install — it only lets this app VERIFY tokens, never create them.</summary>
    public string ServerPublicKey { get; set; } = "";

    /// <summary>How often a background check-in is attempted while the app is running.</summary>
    public int RefreshIntervalHours { get; set; } = 12;
}
