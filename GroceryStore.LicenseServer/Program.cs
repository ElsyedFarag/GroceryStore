using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.Sqlite;

// ============================================================================================
// GroceryStore.LicenseServer
//
// A small, standalone activation server for GroceryStore.Web. It is NOT part of the store
// app itself — you deploy this once on your own server (or a cheap VPS) and every copy of
// GroceryStore.Web you sell talks to it to activate / periodically re-validate its license.
//
// It owns an RSA key pair used to sign license tokens:
//   - keys/private.pem  -> stays ONLY on this server. Never ships to a customer.
//   - keys/public.pem   -> copy its contents into each customer's appsettings.json
//                          (Licensing:ServerPublicKey) so the client can verify tokens offline
//                          without ever being able to forge one (it never sees the private key).
//
// See README.md in this folder for deployment + how to issue a key to a new customer.
// ============================================================================================

// CLI helper mode — doesn't start the web server at all. Useful on hosting where you can't see
// this app's console output (most shared/IIS hosting), so the auto-generated first-run password
// further below is never actually visible to you. Run this ONCE on your own machine instead:
//   dotnet GroceryStore.LicenseServer.dll hash-password "ChooseYourOwnStrongPassword"
// then put the printed hash (with your chosen username) into appsettings.json or the
// AdminUsername / AdminPasswordHash environment variables on the actual host.
if (args.Length >= 2 && args[0] == "hash-password")
{
    Console.WriteLine(HashPassword(args[1]));
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "gs_license_admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        // This is an API + a couple of static HTML pages, not an MVC app — on an unauthenticated
        // request just say so with a 401 rather than doing a server-side redirect. The static
        // pages (login.html/admin.html) redirect themselves via JS based on that status code.
        options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/admin.html") && !(ctx.User.Identity?.IsAuthenticated ?? false))
    {
        ctx.Response.Redirect("/login.html");
        return;
    }
    await next(ctx);
});

app.UseStaticFiles();

var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
Directory.CreateDirectory(dataDir);
var dbPath = Path.Combine(dataDir, "licenses.db");
var connectionString = $"Data Source={dbPath}";

var keysDir = Path.Combine(AppContext.BaseDirectory, "keys");
Directory.CreateDirectory(keysDir);
var rsa = LoadOrCreateSigningKey(keysDir);

var adminKey = builder.Configuration["AdminKey"]
    ?? Environment.GetEnvironmentVariable("LICENSE_ADMIN_KEY")
    ?? throw new InvalidOperationException(
        "Set an AdminKey in appsettings.json or the LICENSE_ADMIN_KEY env var before running — " +
        "this protects the key-generation/revocation endpoints.");

var adminCredentialsPath = Path.Combine(dataDir, "admin-credentials.json");
var adminCredentials = LoadOrProvisionAdminCredentials(adminCredentialsPath, builder.Configuration);

InitializeDatabase(connectionString);

// How long a locally-cached, signed token stays valid before the client MUST reach this
// server again to refresh it. This is the practical "how long can someone stay offline"
// window. Keep it short enough to make a leaked/shared install painful, long enough that a
// store with patchy internet isn't locked out mid-shift.
var tokenRollingValidityDays = builder.Configuration.GetValue<double?>("TokenRollingValidityDays") ?? 7.0;

// How long a brand-new, self-service free trial lasts before the store needs a real license key.
var trialDurationDays = builder.Configuration.GetValue<double?>("TrialDurationDays") ?? 30.0;

// ---------------------------------------------------------------------------------------
// Admin endpoints — protected by X-Admin-Key header. Use these yourself (e.g. via curl or
// Postman) when you sell a new copy, never expose the admin key to a customer.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/admin/licenses", (CreateLicenseRequest req, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.CustomerName)) return Results.BadRequest("CustomerName is required.");

    var key = GenerateLicenseKey();
    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        INSERT INTO Licenses (LicenseKey, CustomerName, Notes, CreatedAtUtc, ExpiresAtUtc, HardwareId, IsRevoked)
        VALUES ($key, $customer, $notes, $created, $expires, NULL, 0)
        """;
    cmd.Parameters.AddWithValue("$key", key);
    cmd.Parameters.AddWithValue("$customer", req.CustomerName);
    cmd.Parameters.AddWithValue("$notes", (object?)req.Notes ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
    cmd.Parameters.AddWithValue("$expires", (object?)req.ExpiresAtUtc?.ToString("O") ?? DBNull.Value);
    cmd.ExecuteNonQuery();

    return Results.Ok(new { licenseKey = key });
});

app.MapGet("/api/admin/licenses", (HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT LicenseKey, CustomerName, Notes, CreatedAtUtc, ExpiresAtUtc, HardwareId, IsRevoked, IsTrial FROM Licenses ORDER BY CreatedAtUtc DESC";
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            licenseKey = reader.GetString(0),
            customerName = reader.GetString(1),
            notes = reader.IsDBNull(2) ? null : reader.GetString(2),
            createdAtUtc = reader.GetString(3),
            expiresAtUtc = reader.IsDBNull(4) ? null : reader.GetString(4),
            hardwareId = reader.IsDBNull(5) ? null : reader.GetString(5),
            isRevoked = reader.GetInt32(6) == 1,
            isTrial = reader.GetInt32(7) == 1
        });
    }
    return Results.Ok(results);
});

app.MapPost("/api/admin/licenses/{licenseKey}/revoke", (string licenseKey, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "UPDATE Licenses SET IsRevoked = 1 WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { revoked = true });
});

// Lets a customer move their own install to a new PC (e.g. after a hardware upgrade)
// without you having to touch the database by hand.
app.MapPost("/api/admin/licenses/{licenseKey}/reset-device", (string licenseKey, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "UPDATE Licenses SET HardwareId = NULL WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { reset = true });
});

// Called after the customer actually pays you (bank transfer, cash, whatever — this project
// deliberately has no payment gateway integration, renewal is a manual admin action). Extends
// (or sets) the expiry date, clears any revocation, and — since a renewal only makes sense for
// a real paying customer — turns a trial license into a normal paid one.
app.MapPost("/api/admin/licenses/{licenseKey}/renew", (string licenseKey, RenewLicenseRequest req, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        UPDATE Licenses
        SET ExpiresAtUtc = $expires, IsRevoked = 0, IsTrial = 0
        WHERE LicenseKey = $key
        """;
    // NULL ExpiresAtUtc means "permanent license, never expires" — same convention as creation.
    cmd.Parameters.AddWithValue("$expires", (object?)req.NewExpiresAtUtc?.ToString("O") ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$key", licenseKey);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { renewed = true });
});

// ---------------------------------------------------------------------------------------
// Client-facing endpoints — called by GroceryStore.Web itself. No admin key needed, but a
// license key + the requesting machine's hardware id are always required.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/activate", (ActivateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.LicenseKey) || string.IsNullOrWhiteSpace(req.HardwareId))
        return Results.BadRequest("licenseKey and hardwareId are required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();

    var license = ReadLicense(conn, req.LicenseKey);
    if (license is null) return Results.NotFound(new { error = "invalid_key" });
    if (license.IsRevoked) return Results.Json(new { error = "revoked" }, statusCode: 403);
    if (license.ExpiresAtUtc is { } exp && exp < DateTime.UtcNow)
        return Results.Json(new { error = "expired" }, statusCode: 403);

    if (license.HardwareId is null)
    {
        // First activation — bind this key to this machine for good.
        var bind = conn.CreateCommand();
        bind.CommandText = "UPDATE Licenses SET HardwareId = $hw WHERE LicenseKey = $key";
        bind.Parameters.AddWithValue("$hw", req.HardwareId);
        bind.Parameters.AddWithValue("$key", req.LicenseKey);
        bind.ExecuteNonQuery();
    }
    else if (!string.Equals(license.HardwareId, req.HardwareId, StringComparison.Ordinal))
    {
        // Someone is trying to activate the same key on a second machine — this is exactly
        // the "customer redistributed it" case. Refuse.
        return Results.Json(new { error = "already_activated_elsewhere" }, statusCode: 409);
    }

    var token = IssueToken(rsa, req.LicenseKey, req.HardwareId, license.CustomerName, license.ExpiresAtUtc, tokenRollingValidityDays, license.IsTrial);
    return Results.Ok(token);
});

app.MapPost("/api/validate", (ActivateRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.LicenseKey) || string.IsNullOrWhiteSpace(req.HardwareId))
        return Results.BadRequest("licenseKey and hardwareId are required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();

    var license = ReadLicense(conn, req.LicenseKey);
    if (license is null) return Results.NotFound(new { error = "invalid_key" });
    if (license.IsRevoked) return Results.Json(new { error = "revoked" }, statusCode: 403);
    if (license.ExpiresAtUtc is { } exp && exp < DateTime.UtcNow)
        return Results.Json(new { error = "expired" }, statusCode: 403);
    if (license.HardwareId is null || !string.Equals(license.HardwareId, req.HardwareId, StringComparison.Ordinal))
        return Results.Json(new { error = "hardware_mismatch" }, statusCode: 409);

    var token = IssueToken(rsa, req.LicenseKey, req.HardwareId, license.CustomerName, license.ExpiresAtUtc, tokenRollingValidityDays, license.IsTrial);
    return Results.Ok(token);
});

// Client-facing, no admin key and no license key needed — just proves it's a real machine
// asking. One trial ever per hardware id (enforced both here and by the DB's unique partial
// index), so reinstalling the app / deleting the local license.dat file doesn't grant a new one.
app.MapPost("/api/trial/start", (TrialRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.HardwareId))
        return Results.BadRequest("hardwareId is required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();

    var check = conn.CreateCommand();
    check.CommandText = "SELECT COUNT(*) FROM Licenses WHERE HardwareId = $hw AND IsTrial = 1";
    check.Parameters.AddWithValue("$hw", req.HardwareId);
    var alreadyUsed = (long)check.ExecuteScalar()! > 0;
    if (alreadyUsed) return Results.Json(new { error = "trial_already_used" }, statusCode: 409);

    var key = GenerateLicenseKey();
    var expiresAtUtc = DateTime.UtcNow.AddDays(trialDurationDays);
    try
    {
        var insert = conn.CreateCommand();
        insert.CommandText = """
            INSERT INTO Licenses (LicenseKey, CustomerName, Notes, CreatedAtUtc, ExpiresAtUtc, HardwareId, IsRevoked, IsTrial)
            VALUES ($key, $customer, $notes, $created, $expires, $hw, 0, 1)
            """;
        insert.Parameters.AddWithValue("$key", key);
        insert.Parameters.AddWithValue("$customer", "نسخة تجريبية");
        insert.Parameters.AddWithValue("$notes", "بدأت تلقائيًا من الجهاز مباشرة (بدون بيع)");
        insert.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
        insert.Parameters.AddWithValue("$expires", expiresAtUtc.ToString("O"));
        insert.Parameters.AddWithValue("$hw", req.HardwareId);
        insert.ExecuteNonQuery();
    }
    catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // SQLITE_CONSTRAINT — the unique index caught a race
    {
        return Results.Json(new { error = "trial_already_used" }, statusCode: 409);
    }

    var token = IssueToken(rsa, key, req.HardwareId, "نسخة تجريبية", expiresAtUtc, tokenRollingValidityDays, isTrial: true);
    return Results.Ok(token);
});
// targetLicenseKey out (or null) to broadcast to every install; set it to reach one customer
// only. Delivered the next time each install's OwnerAnnouncementPollingJob checks in (see
// GroceryStore.Infrastructure/BackgroundJobs), and shown there as a normal bell notification.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/admin/announcements", (CreateAnnouncementRequest req, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.Message)) return Results.BadRequest("Message is required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        INSERT INTO Announcements (Message, TargetLicenseKey, CreatedAtUtc, ExpiresAtUtc)
        VALUES ($message, $target, $created, $expires);
        SELECT last_insert_rowid();
        """;
    cmd.Parameters.AddWithValue("$message", req.Message.Trim());
    cmd.Parameters.AddWithValue("$target", (object?)req.TargetLicenseKey ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));
    cmd.Parameters.AddWithValue("$expires", (object?)req.ExpiresAtUtc?.ToString("O") ?? DBNull.Value);
    var id = (long)cmd.ExecuteScalar()!;

    return Results.Ok(new { id });
});

app.MapGet("/api/admin/announcements", (HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        SELECT a.Id, a.Message, a.TargetLicenseKey, a.CreatedAtUtc, a.ExpiresAtUtc, l.CustomerName
        FROM Announcements a
        LEFT JOIN Licenses l ON l.LicenseKey = a.TargetLicenseKey
        ORDER BY a.Id DESC
        """;
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            id = reader.GetInt64(0),
            message = reader.GetString(1),
            targetLicenseKey = reader.IsDBNull(2) ? null : reader.GetString(2),
            targetCustomerName = reader.IsDBNull(5) ? null : reader.GetString(5),
            createdAtUtc = reader.GetString(3),
            expiresAtUtc = reader.IsDBNull(4) ? null : reader.GetString(4)
        });
    }
    return Results.Ok(results);
});

app.MapDelete("/api/admin/announcements/{id:long}", (long id, HttpRequest http) =>
{
    if (!IsAdmin(http, adminKey)) return Results.Unauthorized();

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "DELETE FROM Announcements WHERE Id = $id";
    cmd.Parameters.AddWithValue("$id", id);
    var affected = cmd.ExecuteNonQuery();
    return affected == 0 ? Results.NotFound() : Results.Ok(new { deleted = true });
});

// Client-facing: no admin key needed, just a license key. Returns only announcements aimed at
// this install (broadcasts with no TargetLicenseKey, or ones targeted at this exact key) that
// haven't expired yet.
app.MapGet("/api/announcements", (string licenseKey, HttpRequest http) =>
{
    if (string.IsNullOrWhiteSpace(licenseKey)) return Results.BadRequest("licenseKey is required.");

    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        SELECT Id, Message, CreatedAtUtc, ExpiresAtUtc
        FROM Announcements
        WHERE (TargetLicenseKey IS NULL OR TargetLicenseKey = $key)
          AND (ExpiresAtUtc IS NULL OR ExpiresAtUtc > $now)
        ORDER BY Id ASC
        """;
    cmd.Parameters.AddWithValue("$key", licenseKey);
    cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
    using var reader = cmd.ExecuteReader();
    var results = new List<object>();
    while (reader.Read())
    {
        results.Add(new
        {
            id = reader.GetInt32(0),
            message = reader.GetString(1),
            createdAtUtc = reader.GetString(2),
            expiresAtUtc = reader.IsDBNull(3) ? null : reader.GetString(3)
        });
    }
    return Results.Ok(results);
});

// ---------------------------------------------------------------------------------------
// Admin session (username/password) — what /admin.html actually uses now. The X-Admin-Key
// header above still works too (kept for scripts/automation), but the dashboard itself signs
// in with a real username/password instead of pasting a long key into the browser every time.
// ---------------------------------------------------------------------------------------

app.MapPost("/api/auth/login", async (LoginRequest req, HttpContext ctx) =>
{
    if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { error = "username_and_password_required" });

    var usernameOk = CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(req.Username.Trim()), Encoding.UTF8.GetBytes(adminCredentials.Username));
    if (!usernameOk || !VerifyPassword(req.Password, adminCredentials.PasswordHash))
        return Results.Json(new { error = "invalid_credentials" }, statusCode: 401);

    var claims = new List<System.Security.Claims.Claim> { new(System.Security.Claims.ClaimTypes.Name, adminCredentials.Username) };
    var identity = new System.Security.Claims.ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new System.Security.Claims.ClaimsPrincipal(identity));

    return Results.Ok(new { username = adminCredentials.Username });
});

app.MapPost("/api/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Ok(new { loggedOut = true });
});

app.MapGet("/api/auth/me", (HttpContext ctx) =>
{
    if (!(ctx.User.Identity?.IsAuthenticated ?? false)) return Results.Json(new { error = "not_authenticated" }, statusCode: 401);
    return Results.Ok(new { username = ctx.User.Identity!.Name });
});

app.MapPost("/api/auth/change-password", (ChangePasswordRequest req, HttpContext ctx) =>
{
    if (!(ctx.User.Identity?.IsAuthenticated ?? false)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Length < 8)
        return Results.BadRequest(new { error = "new_password_too_short" });
    if (!VerifyPassword(req.CurrentPassword, adminCredentials.PasswordHash))
        return Results.Json(new { error = "current_password_incorrect" }, statusCode: 401);

    adminCredentials.PasswordHash = HashPassword(req.NewPassword);
    SaveAdminCredentials(adminCredentialsPath, adminCredentials);
    return Results.Ok(new { changed = true });
});

app.MapGet("/", () => Results.Ok(new { service = "GroceryStore.LicenseServer", status = "running" }));

app.Run();

// ============================================================================================
// Helpers
// ============================================================================================

static bool IsAdmin(HttpRequest http, string adminKey) =>
    (http.HttpContext.User.Identity?.IsAuthenticated ?? false) ||
    (http.Headers.TryGetValue("X-Admin-Key", out var provided) &&
     CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided.ToString()), Encoding.UTF8.GetBytes(adminKey)));

static string GenerateLicenseKey()
{
    // 4 groups of 5 base32-ish uppercase alphanumeric chars, easy to type/read over the phone.
    const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I ambiguity
    Span<byte> bytes = stackalloc byte[20];
    RandomNumberGenerator.Fill(bytes);
    var sb = new StringBuilder();
    for (var i = 0; i < 20; i++)
    {
        if (i > 0 && i % 5 == 0) sb.Append('-');
        sb.Append(alphabet[bytes[i] % alphabet.Length]);
    }
    return sb.ToString();
}

static LicenseRow? ReadLicense(SqliteConnection conn, string licenseKey)
{
    var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT CustomerName, ExpiresAtUtc, HardwareId, IsRevoked, IsTrial FROM Licenses WHERE LicenseKey = $key";
    cmd.Parameters.AddWithValue("$key", licenseKey);
    using var reader = cmd.ExecuteReader();
    if (!reader.Read()) return null;

    return new LicenseRow(
        CustomerName: reader.GetString(0),
        ExpiresAtUtc: reader.IsDBNull(1) ? null : DateTime.Parse(reader.GetString(1)).ToUniversalTime(),
        HardwareId: reader.IsDBNull(2) ? null : reader.GetString(2),
        IsRevoked: reader.GetInt32(3) == 1,
        IsTrial: reader.GetInt32(4) == 1);
}

static object IssueToken(RSA rsa, string licenseKey, string hardwareId, string customerName,
    DateTime? licenseExpiresAtUtc, double tokenRollingValidityDays, bool isTrial = false)
{
    var payload = new
    {
        licenseKey,
        hardwareId,
        customerName,
        issuedAtUtc = DateTime.UtcNow,
        licenseExpiresAtUtc,
        tokenValidUntilUtc = DateTime.UtcNow.AddDays(tokenRollingValidityDays),
        isTrial
    };
    var payloadJson = JsonSerializer.Serialize(payload);
    var payloadBytes = Encoding.UTF8.GetBytes(payloadJson);
    var signature = rsa.SignData(payloadBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    return new
    {
        payload = Convert.ToBase64String(payloadBytes),
        signature = Convert.ToBase64String(signature)
    };
}

static AdminCredentials LoadOrProvisionAdminCredentials(string path, IConfiguration configuration)
{
    // Advanced/scripted deployments can pin these explicitly instead of relying on the
    // auto-generated file below.
    var configuredUsername = configuration["AdminUsername"] ?? Environment.GetEnvironmentVariable("LICENSE_ADMIN_USERNAME");
    var configuredPasswordHash = configuration["AdminPasswordHash"] ?? Environment.GetEnvironmentVariable("LICENSE_ADMIN_PASSWORD_HASH");
    if (!string.IsNullOrWhiteSpace(configuredUsername) && !string.IsNullOrWhiteSpace(configuredPasswordHash))
        return new AdminCredentials { Username = configuredUsername, PasswordHash = configuredPasswordHash };

    if (File.Exists(path))
    {
        var existing = JsonSerializer.Deserialize<AdminCredentials>(File.ReadAllText(path));
        if (existing is not null && !string.IsNullOrWhiteSpace(existing.PasswordHash))
            return existing;
    }

    // First run: mint a random password so there's no shared/default credential shipped in
    // source control. Printed to the console exactly once — write it down, there's no "forgot
    // password" flow other than editing/deleting data/admin-credentials.json on the server.
    const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
    Span<byte> randomBytes = stackalloc byte[16];
    RandomNumberGenerator.Fill(randomBytes);
    var passwordChars = new char[16];
    for (var i = 0; i < passwordChars.Length; i++) passwordChars[i] = alphabet[randomBytes[i] % alphabet.Length];
    var generatedPassword = new string(passwordChars);

    var credentials = new AdminCredentials { Username = "admin", PasswordHash = HashPassword(generatedPassword) };
    SaveAdminCredentials(path, credentials);

    Console.WriteLine("========================================================================");
    Console.WriteLine("[GroceryStore.LicenseServer] Generated a new admin dashboard login:");
    Console.WriteLine($"[GroceryStore.LicenseServer]   Username: {credentials.Username}");
    Console.WriteLine($"[GroceryStore.LicenseServer]   Password: {generatedPassword}");
    Console.WriteLine("[GroceryStore.LicenseServer] Save this now — it will not be shown again. Change it any");
    Console.WriteLine("[GroceryStore.LicenseServer] time from the dashboard itself after logging in.");
    Console.WriteLine("========================================================================");

    return credentials;
}

static void SaveAdminCredentials(string path, AdminCredentials credentials) =>
    File.WriteAllText(path, JsonSerializer.Serialize(credentials));

static string HashPassword(string password)
{
    var salt = RandomNumberGenerator.GetBytes(16);
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
    return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
}

static bool VerifyPassword(string password, string stored)
{
    var parts = stored.Split('.');
    if (parts.Length != 2) return false;
    try
    {
        var salt = Convert.FromBase64String(parts[0]);
        var expected = Convert.FromBase64String(parts[1]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
    catch
    {
        return false;
    }
}

static RSA LoadOrCreateSigningKey(string keysDir)
{
    var privatePath = Path.Combine(keysDir, "private.pem");
    var publicPath = Path.Combine(keysDir, "public.pem");
    var rsa = RSA.Create(3072);

    if (File.Exists(privatePath))
    {
        rsa.ImportFromPem(File.ReadAllText(privatePath));
        return rsa;
    }

    // First run on this server: mint a fresh key pair. Back up private.pem somewhere safe —
    // if you lose it you'll have to reissue new public keys to every customer install.
    File.WriteAllText(privatePath, rsa.ExportRSAPrivateKeyPem());
    File.WriteAllText(publicPath, rsa.ExportRSAPublicKeyPem());
    Console.WriteLine($"[GroceryStore.LicenseServer] Generated a new signing key pair in {keysDir}.");
    Console.WriteLine("[GroceryStore.LicenseServer] Copy keys/public.pem into every customer's appsettings.json (Licensing:ServerPublicKey).");
    Console.WriteLine("[GroceryStore.LicenseServer] Back up keys/private.pem somewhere safe — it never leaves this server.");
    return rsa;
}

static void InitializeDatabase(string connectionString)
{
    using var conn = new SqliteConnection(connectionString);
    conn.Open();
    var cmd = conn.CreateCommand();
    cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS Licenses (
            LicenseKey    TEXT PRIMARY KEY,
            CustomerName  TEXT NOT NULL,
            Notes         TEXT NULL,
            CreatedAtUtc  TEXT NOT NULL,
            ExpiresAtUtc  TEXT NULL,
            HardwareId    TEXT NULL,
            IsRevoked     INTEGER NOT NULL DEFAULT 0,
            IsTrial       INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS Announcements (
            Id               INTEGER PRIMARY KEY AUTOINCREMENT,
            Message          TEXT NOT NULL,
            TargetLicenseKey TEXT NULL,
            CreatedAtUtc     TEXT NOT NULL,
            ExpiresAtUtc     TEXT NULL
        );
        """;
    cmd.ExecuteNonQuery();

    // Existing installs from before the subscription/trial feature: the CREATE TABLE IF NOT
    // EXISTS above is a no-op for them, so add the column by hand if it isn't there yet.
    var pragma = conn.CreateCommand();
    pragma.CommandText = "PRAGMA table_info(Licenses)";
    using var reader = pragma.ExecuteReader();
    var hasIsTrial = false;
    while (reader.Read())
    {
        if (string.Equals(reader.GetString(1), "IsTrial", StringComparison.OrdinalIgnoreCase))
        {
            hasIsTrial = true;
            break;
        }
    }
    reader.Close();

    if (!hasIsTrial)
    {
        var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE Licenses ADD COLUMN IsTrial INTEGER NOT NULL DEFAULT 0";
        alter.ExecuteNonQuery();
    }

    // One trial per physical machine: without this index, someone could ask for a new trial
    // license row per hardware id since IsTrial + HardwareId together aren't unique on their
    // own — the /api/trial/start handler already checks for a prior trial before inserting, but
    // this index makes that guarantee hold even under concurrent requests.
    var index = conn.CreateCommand();
    index.CommandText = """
        CREATE UNIQUE INDEX IF NOT EXISTS IX_Licenses_TrialHardwareId
        ON Licenses(HardwareId) WHERE IsTrial = 1;
        """;
    index.ExecuteNonQuery();
}

record CreateLicenseRequest(string CustomerName, string? Notes, DateTime? ExpiresAtUtc);
record ActivateRequest(string LicenseKey, string HardwareId);
record TrialRequest(string HardwareId);
record RenewLicenseRequest(DateTime? NewExpiresAtUtc);
record LicenseRow(string CustomerName, DateTime? ExpiresAtUtc, string? HardwareId, bool IsRevoked, bool IsTrial = false);
record CreateAnnouncementRequest(string Message, string? TargetLicenseKey, DateTime? ExpiresAtUtc);
record LoginRequest(string Username, string Password);
record ChangePasswordRequest(string CurrentPassword, string NewPassword);
class AdminCredentials
{
    public string Username { get; set; } = "admin";
    public string PasswordHash { get; set; } = "";
}
